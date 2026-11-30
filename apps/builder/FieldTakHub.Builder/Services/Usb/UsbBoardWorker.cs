using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace FieldTakHub.Builder.Services.Usb
{
    internal enum WorkOutcome { Ready, Verified, Different, NotBack, NoResponse, Busy, Gone, OpenFailed, Failed }

    /// <summary>Wynik pracy na jednym porcie — wraca do widoku programatora.</summary>
    internal sealed class WorkResult
    {
        public WorkOutcome Outcome { get; init; }
        /// <summary>Płytka przed programowaniem albo przy odczycie.</summary>
        public BoardSnapshot? Before { get; init; }
        /// <summary>Płytka po zapisie (po restarcie, jeśli było go widać).</summary>
        public BoardSnapshot? After { get; init; }
        public IReadOnlyList<BoardDiff> Diffs { get; init; } = Array.Empty<BoardDiff>();
        /// <summary>„odczytana po restarcie”, „… po zapisie”, „… ponownie”.</summary>
        public string How { get; init; } = UsbBoardSpec.AfterRestart;
        /// <summary>Krok (1–6), na którym programowanie się przerwało.</summary>
        public int Step { get; init; }
        /// <summary>Kod Windows przy otwieraniu portu.</summary>
        public int Error { get; init; }
        public string Message { get; init; } = "";
    }

    /// <summary>
    /// Rozmowa z płytką Meshtastic na jednym porcie, w wątku w tle: odczyt ustawień (want_config), programowanie
    /// w sześciu krokach w jednej transakcji (begin/commit_edit_settings) i odczyt po restarcie. Restart rozpoznaje
    /// po liczniku uruchomień płytki; płytki z USB w procesorze (nRF52, ESP32-S3) znikają wtedy z listy portów.
    /// </summary>
    internal static class UsbBoardWorker
    {
        private static int _nonce = 1000 + (Environment.TickCount & 0x7FFF);

        private static uint NextNonce()
        {
            // 69420 i 69421 mają w nowszym firmware specjalne znaczenie — numery zapytań są od nich dużo mniejsze.
            int n = Interlocked.Increment(ref _nonce);
            if (n > 60000) Interlocked.Exchange(ref _nonce, 1000);
            return (uint)n;
        }

        private static uint NextPacketId() => (uint)RandomNumberGenerator.GetInt32(1, int.MaxValue);

        /// <summary>Płytka na nowo podłączonym porcie: odpowiada w 10 s (pytanie co sekundę) albo nie.</summary>
        public static WorkResult Probe(string port, IProgress<int>? second, Action<string> log, CancellationToken ct)
        {
            using var session = new Session(port);
            var failed = session.Open(log);
            if (failed != null) return failed;
            try
            {
                var board = session.WaitForBoard(second, ct);
                if (board == null)
                {
                    log("brak odpowiedzi przez " + UsbBoardSpec.BootSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                    return new WorkResult { Outcome = WorkOutcome.NoResponse };
                }
                LogBoard(board, log);
                return new WorkResult { Outcome = WorkOutcome.Ready, Before = board };
            }
            catch (IOException e)
            {
                log(e.Message);
                return new WorkResult { Outcome = WorkOutcome.Gone, Message = e.Message };
            }
        }

        /// <summary>„Sprawdź ponownie”: odczyt ustawień płytki i porównanie ze stroną.</summary>
        public static WorkResult Check(string port, BoardTarget target, Action<string> log, CancellationToken ct)
        {
            using var session = new Session(port);
            var failed = session.Open(log);
            if (failed != null) return failed;
            try
            {
                var board = session.WaitForBoard(null, ct);
                if (board == null)
                {
                    log("brak odpowiedzi przez " + UsbBoardSpec.BootSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                    return new WorkResult { Outcome = WorkOutcome.NoResponse };
                }
                LogBoard(board, log);
                return Compare(target, board, board, UsbBoardSpec.ReadAgain, log);
            }
            catch (IOException e)
            {
                log(e.Message);
                return new WorkResult { Outcome = WorkOutcome.Gone, Message = e.Message };
            }
        }

        /// <summary>
        /// Programowanie: krok 1 połączenie, 2 nazwa, 3 kanał i klucz, 4 radio, 5 rola, 6 zapis; potem (7) restart
        /// i odczyt ustawień. Krok zgłaszany przed jego początkiem.
        /// </summary>
        public static WorkResult Program(string port, BoardTarget target, IProgress<int> step, Action<string> log, CancellationToken ct)
        {
            int current = 1;
            step.Report(1);
            using var session = new Session(port);
            var failed = session.Open(log);
            if (failed != null) return failed;

            BoardSnapshot? before = null;
            try
            {
                before = session.WaitForBoard(null, ct);
                if (before == null)
                {
                    log("brak odpowiedzi przez " + UsbBoardSpec.BootSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                    return new WorkResult { Outcome = WorkOutcome.NoResponse, Step = 1 };
                }
                LogBoard(before, log);
                uint node = before.NodeNum;

                current = 2;
                step.Report(2);
                session.Admin(node, MeshtasticToRadio.BeginEdit(), 200, ct);
                session.Admin(node, MeshtasticToRadio.SetOwner(target.LongName, target.ShortName), 300, ct);
                log("nazwa " + target.LongName + " / " + target.ShortName + " — wysłana");

                current = 3;
                step.Report(3);
                for (int i = 0; i < target.Channels.Count; i++)
                {
                    var channel = target.Channels[i];
                    session.Admin(node, MeshtasticToRadio.SetChannel(i, i == 0 ? 1 : 2, channel.Settings), 300, ct);
                    log("kanał " + (i == 0 ? "" : (i + 1).ToString(CultureInfo.InvariantCulture) + " ") + "„" + channel.Name + "”, klucz " +
                        UsbBoardSpec.Fingerprint(channel.Psk) + " — wysłany");
                }
                if (target.OnlySideChannels)
                {
                    foreach (var old in before.Channels.Where(c => c.Index >= target.Channels.Count && c.Role != 0).ToList())
                    {
                        session.Admin(node, MeshtasticToRadio.DisableChannel(old.Index), 300, ct);
                        log("kanał " + (old.Index + 1).ToString(CultureInfo.InvariantCulture) + " „" + old.Name + "” z poprzedniej gry — wyłączony");
                    }
                }

                current = 4;
                step.Report(4);
                session.Admin(node, MeshtasticToRadio.SetLora(target.Lora), 300, ct);
                log("radio " + UsbBoardSpec.RadioText(target.Region, target.Preset) + ", " + UsbBoardSpec.HopsText(target.HopLimit) + " — wysłane");

                current = 5;
                step.Report(5);
                session.Admin(node, MeshtasticToRadio.SetRole(before.DeviceConfig, target.Role.Firmware), 300, ct);
                log(target.Role.Text + " — wysłana");

                current = 6;
                step.Report(6);
                session.Admin(node, MeshtasticToRadio.CommitEdit(), 500, ct);
                log("zapis w pamięci płytki — płytka się restartuje");
            }
            catch (IOException e)
            {
                log(e.Message);
                // W kroku 1 nic jeszcze nie zapisano — port po prostu zniknął.
                return new WorkResult
                {
                    Outcome = current == 1 ? WorkOutcome.Gone : WorkOutcome.Failed, Step = current, Before = before,
                    Message = "płytka przestała odpowiadać (" + e.Message + ")"
                };
            }
            if (ct.IsCancellationRequested)
                return new WorkResult { Outcome = WorkOutcome.Failed, Step = current, Before = before, Message = "Builder się zamyka" };

            step.Report(7);
            return AfterRestart(session, target, before, log, ct);
        }

        private static WorkResult AfterRestart(Session session, BoardTarget target, BoardSnapshot before, Action<string> log, CancellationToken ct)
        {
            var clock = Stopwatch.StartNew();
            BoardSnapshot? seen = null;
            try
            {
                session.Drain(3000, ct);
            }
            catch (IOException)
            {
                session.Close();
                log("port zniknął — płytka się restartuje");
            }
            while (clock.Elapsed.TotalSeconds < UsbBoardSpec.RestartSeconds && !ct.IsCancellationRequested)
            {
                if (!session.IsOpen)
                {
                    if (!session.Reopen())
                    {
                        ct.WaitHandle.WaitOne(1000);
                        continue;
                    }
                    log("port wrócił");
                }
                try
                {
                    var board = session.Ask(1500, 8000, ct);
                    if (board != null && board.NodeNum != 0 && board.Complete)
                    {
                        bool rebooted = board.RebootCount != before.RebootCount;
                        // Bez widocznego restartu (stary firmware, zmiana bez restartu) po 12 s liczy się odczyt po zapisie.
                        if (rebooted || clock.Elapsed.TotalSeconds >= 12)
                        {
                            log(rebooted ? "płytka wróciła po restarcie" : "płytka odpowiada — restartu nie widać, sprawdzam to, co zapisała");
                            return Compare(target, before, board, rebooted ? UsbBoardSpec.AfterRestart : UsbBoardSpec.AfterSave, log);
                        }
                        seen = board;
                    }
                }
                catch (IOException)
                {
                    session.Close();
                    log("port zniknął — płytka się restartuje");
                }
                ct.WaitHandle.WaitOne(300);
            }
            log("płytka nie wróciła w " + UsbBoardSpec.RestartSeconds.ToString(CultureInfo.InvariantCulture) + " s");
            return new WorkResult { Outcome = WorkOutcome.NotBack, Before = before, After = seen };
        }

        private static WorkResult Compare(BoardTarget target, BoardSnapshot before, BoardSnapshot after, string how, Action<string> log)
        {
            var diffs = UsbBoardSpec.Differences(target, after);
            log(diffs.Count == 0 ? "ustawienia zgodne ze stroną " + target.Side : "inne ustawienia: " + string.Join("; ", diffs.Select(d => d.Table)));
            return new WorkResult
            {
                Outcome = diffs.Count == 0 ? WorkOutcome.Verified : WorkOutcome.Different,
                Before = before, After = after, Diffs = diffs, How = how
            };
        }

        private static void LogBoard(BoardSnapshot board, Action<string> log)
        {
            string firmware = board.FirmwareVersion.Length > 0 ? board.FirmwareVersion : "?";
            string name = board.LongName.Length > 0 ? ", nazwa „" + board.LongName + "”" : "";
            log("płytka odpowiada: węzeł " + board.NodeHex + ", firmware " + firmware + name);
        }

        /// <summary>Otwarty port z czytnikiem ramek.</summary>
        private sealed class Session : IDisposable
        {
            private readonly byte[] _buffer = new byte[4096];
            private readonly FrameReader _frames = new FrameReader();
            private UsbSerialLink? _link;

            public Session(string port) => Port = port;

            public string Port { get; }

            public bool IsOpen => _link != null;

            /// <summary>Null — port otwarty; inaczej wynik do pokazania (zajęty, zniknął, inny błąd).</summary>
            public WorkResult? Open(Action<string> log)
            {
                _link = UsbSerialLink.Open(Port, out int error);
                if (_link != null)
                {
                    log("port otwarty (115200)");
                    return null;
                }
                // Port zajęty sprawdzam co kilka sekund — wpis do logu robi widok raz, przy zmianie stanu wiersza.
                if (error == UsbSerialLink.ErrorAccessDenied || error == UsbSerialLink.ErrorSharingViolation)
                    return new WorkResult { Outcome = WorkOutcome.Busy, Error = error, Step = 1 };
                if (error == UsbSerialLink.ErrorFileNotFound || error == UsbSerialLink.ErrorPathNotFound)
                    return new WorkResult { Outcome = WorkOutcome.Gone, Error = error, Step = 1 };
                return new WorkResult { Outcome = WorkOutcome.OpenFailed, Error = error, Step = 1 };
            }

            /// <summary>Ponowne otwarcie po restarcie płytki; false — portu jeszcze nie ma albo jest zajęty.</summary>
            public bool Reopen()
            {
                _link = UsbSerialLink.Open(Port, out _);
                return _link != null;
            }

            public void Close()
            {
                _link?.Dispose();
                _link = null;
            }

            /// <summary>Do 10 s, co sekundę pytanie o ustawienia — płytka zaraz po podłączeniu jeszcze się uruchamia.</summary>
            public BoardSnapshot? WaitForBoard(IProgress<int>? second, CancellationToken ct)
            {
                for (int s = 1; s <= UsbBoardSpec.BootSeconds && !ct.IsCancellationRequested; s++)
                {
                    second?.Report(s);
                    var board = Ask(1000, 8000, ct);
                    if (board != null && board.NodeNum != 0) return board;
                }
                return null;
            }

            /// <summary>
            /// Pytanie o ustawienia (want_config). Bez odpowiedzi przez quietMs — null; gdy płytka odpowiada, czytanie
            /// do końca konfiguracji (config_complete_id), najwyżej fullMs.
            /// </summary>
            public BoardSnapshot? Ask(int quietMs, int fullMs, CancellationToken ct)
            {
                var link = _link ?? throw new IOException("port " + Port + " jest zamknięty");
                uint nonce = NextNonce();
                var board = new BoardSnapshot();
                link.Write(MeshtasticToRadio.Wake());
                link.Write(MeshtasticToRadio.WantConfig(nonce));
                var clock = Stopwatch.StartNew();
                while (!ct.IsCancellationRequested && !board.Complete)
                {
                    if (clock.ElapsedMilliseconds >= (board.Frames > 0 ? fullMs : quietMs)) break;
                    Pump(board, nonce);
                }
                return board.Frames > 0 ? board : null;
            }

            /// <summary>Polecenie administracyjne do własnego węzła płytki, potem chwila na jego przetworzenie.</summary>
            public void Admin(uint node, byte[] admin, int pauseMs, CancellationToken ct)
            {
                var link = _link ?? throw new IOException("port " + Port + " jest zamknięty");
                link.Write(MeshtasticToRadio.Admin(node, admin, NextPacketId()));
                Drain(pauseMs, ct);
            }

            /// <summary>Czytanie (i odrzucanie) tego, co przysyła płytka, przez ms.</summary>
            public void Drain(int ms, CancellationToken ct)
            {
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < ms && !ct.IsCancellationRequested) Pump(null, 0);
            }

            private void Pump(BoardSnapshot? board, uint nonce)
            {
                var link = _link ?? throw new IOException("port " + Port + " jest zamknięty");
                int count = link.Read(_buffer);
                if (count <= 0) return;
                _frames.Append(_buffer, count);
                byte[]? frame;
                while ((frame = _frames.Next()) != null)
                {
                    if (board == null) continue;
                    try { MeshtasticFromRadio.Apply(frame, board, nonce); }
                    catch (FormatException) { }
                    catch (OverflowException) { }
                }
            }

            public void Dispose() => Close();
        }
    }
}
