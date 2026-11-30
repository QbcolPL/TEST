using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services.Usb
{
    /// <summary>Rola płytki: klucz w karcie strony (DeviceRole), napis przycisku, numer w Meshtastic, podpowiedź.</summary>
    internal sealed record BoardRole(string Key, string Label, int Firmware, string Hint, bool Warn, string Of)
    {
        /// <summary>„rola z telefonem”, „rola lokalizatora”…</summary>
        public string Text => "rola " + Of;
    }

    /// <summary>Kanał dla płytki: nazwa i klucz do pokazania oraz ustawienia kanału (ChannelSettings) do wysłania.</summary>
    internal sealed record TargetChannel(string Name, byte[] Psk, byte[] Settings);

    /// <summary>
    /// Kanał, klucz i radio strony — takie, jakie dostają telefony z jej paczki — albo powód, dla którego programowanie
    /// jest wyłączone. Preset null: radio z linku kanału ma własne ustawienia zamiast presetu.
    /// </summary>
    internal sealed record SideRadio(
        IReadOnlyList<TargetChannel> Channels, int Region, int? Preset, int HopLimit, byte[] Lora, string ChannelLink,
        string? Problem, bool KeyMissing)
    {
        public bool Ok => Problem == null && Channels.Count > 0;
        public string ChannelName => Channels.Count > 0 ? Channels[0].Name : "";
        public string KeyFingerprint => UsbBoardSpec.Fingerprint(Channels.Count > 0 ? Channels[0].Psk : null);
    }

    /// <summary>Wszystko, co programator zapisuje na płytce i z czym porównuje ją po restarcie.</summary>
    internal sealed record BoardTarget(
        string Side, string LongName, string ShortName, IReadOnlyList<TargetChannel> Channels,
        int Region, int? Preset, int HopLimit, byte[] Lora, BoardRole Role, bool OnlySideChannels, string ChannelLink)
    {
        public string ChannelName => Channels.Count > 0 ? Channels[0].Name : "";
        public string KeyFingerprint => UsbBoardSpec.Fingerprint(Channels.Count > 0 ? Channels[0].Psk : null);
    }

    /// <summary>Jedna różnica po restarcie: krótko do tabeli i pełnym zdaniem do wiersza płytki.</summary>
    internal sealed record BoardDiff(string Table, string Row);

    /// <summary>
    /// Reguły i teksty programatora płytek USB: role, nazwy, kanał strony (także z linku), porównanie po restarcie,
    /// porty, modele płytek, lista płytek (.csv) i skrypt Meshtastic CLI. Bez WPF — testy w UsbProgrammerTests.
    /// </summary>
    internal static class UsbBoardSpec
    {
        public const int Steps = 6;
        public const int BootSeconds = 10;
        public const int RestartSeconds = 30;
        public const int MaxPrefix = 12;

        public static readonly IReadOnlyList<BoardRole> Roles = new[]
        {
            new BoardRole("TAK", "Z telefonem (ATAK)", 7,
                "Płytka połączona z telefonem z ATAK. Pozycję i wiadomości wysyła telefon.", false, "z telefonem"),
            new BoardRole("TAK_Tracker", "Lokalizator bez telefonu", 10,
                "Płytka z GPS noszona bez telefonu — sama wysyła pozycję, którą widać w ATAK.", false, "lokalizatora"),
            new BoardRole("Client", "Zwykły klient", 0,
                "Węzeł dla aplikacji Meshtastic, bez ATAK.", false, "klienta"),
            new BoardRole("Router", "Przekaźnik stały", 2,
                "Tylko dla płytki zamontowanej na stałe w dobrym miejscu (maszt, wzgórze). Noszona przez gracza zapycha sieć całej strony.", true, "przekaźnika"),
        };

        /// <summary>Rola z karty strony; „Auto” i nieznane — z telefonem (ATAK), jak domyślnie w dotychczasowym programatorze.</summary>
        public static BoardRole RoleFor(string? deviceRole) =>
            Roles.FirstOrDefault(r => string.Equals(r.Key, (deviceRole ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ?? Roles[0];

        /// <summary>„z telefonem”, „klienta”… dla numeru roli odczytanego z płytki.</summary>
        public static string RoleOf(int firmwareRole) =>
            Roles.FirstOrDefault(r => r.Firmware == firmwareRole)?.Of ?? "nr " + firmwareRole.ToString(CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ nazwy

        /// <summary>Pole „Prefiks” w trakcie pisania: wielkie litery, cyfry, „-” i „_”, bez polskich znaków, najwyżej 12 znaków.</summary>
        public static string PrefixInput(string? text)
        {
            var sb = new StringBuilder();
            foreach (char c in Ascii(text).ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_') sb.Append(c);
                if (sb.Length == MaxPrefix) break;
            }
            return sb.ToString();
        }

        /// <summary>Prefiks nazw płytek: jak w polu, bez „-” i „_” na brzegach.</summary>
        public static string CleanPrefix(string? text) => PrefixInput(text).Trim('-', '_');

        public static string LongName(string? prefix, int number)
        {
            string p = CleanPrefix(prefix);
            return (p.Length == 0 ? "PLYTKA" : p) + "-" + NumberText(number);
        }

        /// <summary>Krótka nazwa ma 4 znaki: 2 litery i 2 cyfry, od numeru 100 — 1 litera i 3 cyfry.</summary>
        public static string ShortName(string? prefix, int number)
        {
            string letters = new string(CleanPrefix(prefix).Where(char.IsLetterOrDigit).ToArray());
            int n = Math.Clamp(number, 1, 999);
            if (n < 100) return (letters.Length >= 2 ? letters.Substring(0, 2) : (letters + "PL").Substring(0, 2)) + n.ToString("00", CultureInfo.InvariantCulture);
            return (letters.Length >= 1 ? letters.Substring(0, 1) : "P") + n.ToString(CultureInfo.InvariantCulture);
        }

        public static string NumberText(int number) => Math.Clamp(number, 1, 999).ToString("00", CultureInfo.InvariantCulture);

        /// <summary>„07”, „7”, „ 12 ” → numer; puste, zero albo ponad trzy cyfry → null.</summary>
        public static int? ParseNumber(string? text)
        {
            string digits = new string((text ?? "").Where(c => c >= '0' && c <= '9').ToArray());
            if (digits.Length == 0 || digits.Length > 3) return null;
            int n = int.Parse(digits, CultureInfo.InvariantCulture);
            return n >= 1 ? n : (int?)null;
        }

        // ------------------------------------------------------------------ radio

        private static readonly string[] Presets =
        {
            "LONG_FAST", "LONG_SLOW", "VERY_LONG_SLOW", "MEDIUM_SLOW", "MEDIUM_FAST", "SHORT_SLOW", "SHORT_FAST", "LONG_MODERATE", "SHORT_TURBO"
        };

        /// <summary>Numer presetu — ta sama tabela co w linku kanału paczki; nieznany — SHORT_FAST.</summary>
        public static int PresetCode(string? preset)
        {
            int i = Array.IndexOf(Presets, (preset ?? "").Trim().ToUpperInvariant());
            return i >= 0 ? i : 6;
        }

        public static string PresetName(int code) => code >= 0 && code < Presets.Length ? Presets[code] : "SHORT_FAST";

        public static string PresetText(int? code) =>
            code == null ? "własne radio z linku" : FactionCardSpec.PresetText(PresetName(code.Value));

        /// <summary>„EU 868”; 0 — „nieustawiony”.</summary>
        public static string RegionText(int code) => code == 0 ? "nieustawiony" : LoraRegionSpec.NameOf(code).Replace('_', ' ');

        /// <summary>„EU 868 / Short fast”.</summary>
        public static string RadioText(int region, int? preset) => RegionText(region) + " / " + PresetText(preset);

        public static string HopsText(int hops) => PackageStatusSpec.CountText(hops, "skok", "skoki", "skoków", "hop", "hops", false);

        /// <summary>Ustawienia kanału bajt w bajt jak w linku kanału paczki: klucz, nazwa, uplink i downlink włączone.</summary>
        public static byte[] ChannelSettings(string name, byte[] psk)
        {
            var w = new ProtoWriter().Bytes(2, psk);
            if (Encoding.UTF8.GetByteCount(name) > 0) w.Text(3, name);
            return w.Varint(5, 1).Varint(6, 1).ToArray();
        }

        /// <summary>Radio LoRa bajt w bajt jak w linku kanału paczki: preset, region, skoki, nadawanie włączone.</summary>
        public static byte[] LoraConfig(int region, int preset, int hopLimit)
        {
            var w = new ProtoWriter().Varint(1, 1);
            if (preset != 0) w.Varint(2, (ulong)preset);
            return w.Varint(7, (ulong)region).Varint(8, (ulong)Math.Clamp(hopLimit, 1, 7)).Varint(9, 1).ToArray();
        }

        /// <summary>
        /// Kanał strony tak, jak dostają go telefony z paczki: z linku kanału z karty strony (wszystkie kanały i radio
        /// linku), a bez linku — z nazwy (najwyżej 11 bajtów), klucza i radia z karty.
        /// </summary>
        public static SideRadio SideRadioOf(string? channelName, string? pskBase64, string? channelLink, string? region, string? preset, int hopLimit)
        {
            int hops = Math.Clamp(hopLimit, 1, 7);
            if (MeshChannelLinkSpec.IsChannelLink(channelLink))
            {
                string link = (channelLink ?? "").Trim();
                var decoded = DecodeChannelLink(link);
                if (decoded == null || decoded.Channels.Count == 0)
                    return new SideRadio(Array.Empty<TargetChannel>(), 0, 0, hops, Array.Empty<byte>(), link,
                        "Link kanału w karcie strony nie daje się odczytać — popraw go albo usuń, żeby płytki dostały kanał z nazwy i klucza.", false);

                int r = decoded.Region > 0 ? decoded.Region : LoraRegionSpec.Code(region);
                int h = decoded.HopLimit > 0 ? Math.Clamp(decoded.HopLimit, 1, 7) : hops;
                int? p;
                byte[] lora;
                if (decoded.Lora == null)
                {
                    p = PresetCode(preset);
                    lora = LoraConfig(r, p.Value, h);
                }
                else
                {
                    p = decoded.Preset;
                    // Link bez regionu albo skoków dostaje je z karty — inaczej płytka nie nadawałaby (region nieustawiony).
                    var w = new ProtoWriter().Raw(decoded.Lora);
                    if (decoded.Region == 0) w.Varint(7, (ulong)r);
                    if (decoded.HopLimit == 0) w.Varint(8, (ulong)h);
                    lora = w.ToArray();
                }
                string? linkProblem = IsPrivate(decoded.Channels[0].Psk) ? null
                    : "Kanał z linku w karcie strony nie ma klucza prywatnego — płytki dostałyby kanał, który słyszy każdy. Wygeneruj kanał z kluczem w aplikacji Meshtastic albo usuń link i kliknij „Nowy klucz”.";
                return new SideRadio(decoded.Channels, r, p, h, lora, link, linkProblem, false);
            }

            string name = ChannelNameSpec.Effective(channelName);
            int regionCode = LoraRegionSpec.Code(region);
            int presetCode = PresetCode(preset);
            byte[] noLora = LoraConfig(regionCode, presetCode, hops);
            if (string.IsNullOrWhiteSpace(pskBase64))
                return new SideRadio(new[] { new TargetChannel(name, Array.Empty<byte>(), Array.Empty<byte>()) }, regionCode, presetCode, hops, noLora, "",
                    "Strona nie ma klucza kanału — płytki dostałyby kanał bez szyfrowania. Kliknij „Nowy klucz” w karcie strony; do tego czasu programowanie jest wyłączone.", true);
            string? keyProblem = NativeMeshtasticSerialEngine.DescribePskProblem(pskBase64);
            if (keyProblem != null)
                return new SideRadio(new[] { new TargetChannel(name, Array.Empty<byte>(), Array.Empty<byte>()) }, regionCode, presetCode, hops, noLora, "",
                    keyProblem + " Do tego czasu programowanie jest wyłączone.", false);
            byte[] psk = Convert.FromBase64String(pskBase64!.Trim());
            return new SideRadio(new[] { new TargetChannel(name, psk, ChannelSettings(name, psk)) }, regionCode, presetCode, hops, noLora, "", null, false);
        }

        /// <summary>Link „https://meshtastic.org/e/#…” rozłożony na kanały i radio LoRa (ChannelSet).</summary>
        internal sealed record ChannelLinkContent(List<TargetChannel> Channels, byte[]? Lora, int Region, int? Preset, int HopLimit);

        /// <summary>
        /// Kanały (z ustawieniami w postaci z linku) i radio LoRa. Lora null — link nie ma radia; Preset null — radio linku
        /// ma własne ustawienia zamiast presetu; region i skoki 0 — link ich nie podaje. Zły link — null.
        /// </summary>
        public static ChannelLinkContent? DecodeChannelLink(string? url)
        {
            string text = (url ?? "").Trim();
            int hash = text.IndexOf('#');
            if (hash < 0) return null;
            string b64 = text.Substring(hash + 1);
            int query = b64.IndexOf('?');
            if (query >= 0) b64 = b64.Substring(0, query);
            b64 = b64.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            try
            {
                var channels = new List<TargetChannel>();
                byte[]? lora = null;
                int region = 0, hops = 0;
                int? preset = null;
                var r = new ProtoReader(Convert.FromBase64String(b64));
                while (r.More)
                {
                    var (field, wire) = r.Tag();
                    if (field == 1 && wire == 2)
                    {
                        byte[] settings = r.Bytes();
                        string name = "";
                        byte[] psk = Array.Empty<byte>();
                        var s = new ProtoReader(settings);
                        while (s.More)
                        {
                            var (sf, sw) = s.Tag();
                            if (sf == 2 && sw == 2) psk = s.Bytes();
                            else if (sf == 3 && sw == 2) name = s.Text();
                            else s.Skip(sw);
                        }
                        if (channels.Count < 8) channels.Add(new TargetChannel(name, psk, settings));
                    }
                    else if (field == 2 && wire == 2)
                    {
                        lora = r.Bytes();
                        bool usePreset = false;
                        int presetValue = 0;
                        region = 0;
                        hops = 0;
                        var l = new ProtoReader(lora);
                        while (l.More)
                        {
                            var (lf, lw) = l.Tag();
                            if (lf == 1 && lw == 0) usePreset = l.Varint() != 0;
                            else if (lf == 2 && lw == 0) presetValue = (int)l.Varint();
                            else if (lf == 7 && lw == 0) region = (int)l.Varint();
                            else if (lf == 8 && lw == 0) hops = (int)l.Varint();
                            else l.Skip(lw);
                        }
                        preset = usePreset ? presetValue : (int?)null;
                    }
                    else r.Skip(wire);
                }
                return new ChannelLinkContent(channels, lora, region, preset, hops);
            }
            catch (FormatException)
            {
                return null;
            }
        }

        public static bool IsPrivate(byte[]? psk) => psk != null && (psk.Length == 16 || psk.Length == 32);

        /// <summary>Odcisk klucza jak w karcie strony („6668-7AAD”); klucz publiczny albo pusty — „bez klucza”.</summary>
        public static string Fingerprint(byte[]? psk) =>
            IsPrivate(psk) ? ChannelKeySpec.Fingerprint(Convert.ToBase64String(psk!)) ?? "?" : "bez klucza";

        public static BoardTarget Target(string side, string longName, string shortName, SideRadio radio, BoardRole role, bool onlySideChannels) =>
            new BoardTarget(side, longName, shortName, radio.Channels, radio.Region, radio.Preset, radio.HopLimit, radio.Lora, role, onlySideChannels, radio.ChannelLink);

        // ------------------------------------------------------------------ porównanie po restarcie

        /// <summary>Liczba porównywanych rzeczy — do „Reszta się zgadza”.</summary>
        public static int CheckedFields(BoardTarget t) => 2 + 2 * t.Channels.Count + (t.OnlySideChannels ? 1 : 0) + 3 + 1;

        /// <summary>Różnice między płytką a stroną; pusta lista — płytka ma to, co strona.</summary>
        public static List<BoardDiff> Differences(BoardTarget t, BoardSnapshot s)
        {
            var diffs = new List<BoardDiff>();
            if (!string.Equals(s.LongName, t.LongName, StringComparison.Ordinal))
                diffs.Add(new BoardDiff("nazwa „" + Show(s.LongName) + "” zamiast „" + t.LongName + "”",
                                        "płytka ma nazwę „" + Show(s.LongName) + "”, a strona daje „" + t.LongName + "”"));
            if (!string.Equals(s.ShortName, t.ShortName, StringComparison.Ordinal))
                diffs.Add(new BoardDiff("krótka nazwa „" + Show(s.ShortName) + "” zamiast „" + t.ShortName + "”",
                                        "płytka ma krótką nazwę „" + Show(s.ShortName) + "”, a strona daje „" + t.ShortName + "”"));
            for (int i = 0; i < t.Channels.Count; i++)
            {
                var want = t.Channels[i];
                var have = s.Channels.FirstOrDefault(c => c.Index == i);
                if (have == null || have.Role == 0)
                {
                    diffs.Add(new BoardDiff("kanał „" + Show(want.Name) + "” wyłączony", "płytka nie ma włączonego kanału „" + Show(want.Name) + "”"));
                    continue;
                }
                if (!string.Equals(have.Name, want.Name, StringComparison.Ordinal))
                    diffs.Add(new BoardDiff("kanał „" + Show(have.Name) + "” zamiast „" + Show(want.Name) + "”",
                                            "płytka ma kanał „" + Show(have.Name) + "”, a strona „" + Show(want.Name) + "”"));
                if (!SameBytes(have.Psk, want.Psk))
                    diffs.Add(new BoardDiff("klucz " + Fingerprint(have.Psk) + " zamiast " + Fingerprint(want.Psk),
                                            "płytka ma klucz " + Fingerprint(have.Psk) + ", a strona " + Fingerprint(want.Psk)));
            }
            if (t.OnlySideChannels)
            {
                var extra = s.Channels.Where(c => c.Index >= t.Channels.Count && c.Role != 0).Select(c => "„" + Show(c.Name) + "”").ToList();
                if (extra.Count > 0)
                    diffs.Add(new BoardDiff("dodatkowy kanał " + string.Join(", ", extra), "płytka ma jeszcze kanał " + string.Join(", ", extra)));
            }
            if (!s.HasLora)
            {
                diffs.Add(new BoardDiff("brak ustawień radia", "płytka nie przysłała ustawień radia"));
            }
            else
            {
                if (s.Region != t.Region)
                    diffs.Add(new BoardDiff("region " + RegionText(s.Region) + " zamiast " + RegionText(t.Region),
                                            "płytka ma region " + RegionText(s.Region) + ", a strona " + RegionText(t.Region)));
                if (t.Preset != null && (!s.UsePreset || s.Preset != t.Preset.Value))
                {
                    string board = s.UsePreset ? PresetText(s.Preset) : "własne ustawienia radia";
                    diffs.Add(new BoardDiff(board + " zamiast " + PresetText(t.Preset), "płytka ma " + board + ", a strona " + PresetText(t.Preset)));
                }
                if (s.HopLimit != t.HopLimit)
                    diffs.Add(new BoardDiff("skoki " + s.HopLimit.ToString(CultureInfo.InvariantCulture) + " zamiast " + t.HopLimit.ToString(CultureInfo.InvariantCulture),
                                            "płytka ma " + HopsText(s.HopLimit) + ", a strona " + HopsText(t.HopLimit)));
            }
            if (s.HasDevice && s.Role != t.Role.Firmware)
                diffs.Add(new BoardDiff("rola " + RoleOf(s.Role) + " zamiast " + t.Role.Of,
                                        "płytka ma rolę " + RoleOf(s.Role) + ", a strona rolę " + t.Role.Of));
            return diffs;
        }

        private static string Show(string text) => string.IsNullOrEmpty(text) ? "—" : text;

        public static bool SameBytes(byte[]? a, byte[]? b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // ------------------------------------------------------------------ porty i płytki

        /// <summary>
        /// Port z rejestru (HARDWARE\DEVICEMAP\SERIALCOMM, nazwa sterownika): układ USB. Bluetooth i port wbudowany
        /// programator pomija — płytki Meshtastic na kablu USB tam nie ma.
        /// </summary>
        public static (string Chip, bool Skip) ClassifyPort(string? deviceName)
        {
            string d = (deviceName ?? "").ToLowerInvariant();
            if (d.Contains("bth") || d.Contains("bluetooth")) return ("Bluetooth", true);
            if (Regex.IsMatch(d, @"\\serial\d+$")) return ("port wbudowany", true);
            if (d.Contains("silab") || d.Contains("cp210")) return ("CP210x", false);
            if (d.Contains("ch34") || d.Contains("wch") || d.Contains("ch91")) return ("CH340/CH9102", false);
            if (d.Contains("vcp") || d.Contains("ftdi")) return ("FTDI", false);
            return ("USB", false);
        }

        private static readonly Dictionary<int, string> Hardware = new Dictionary<int, string>
        {
            [4] = "T-Beam", [5] = "Heltec V2", [7] = "T-Echo", [9] = "RAK4631", [10] = "Heltec V2.1", [12] = "T-Beam S3",
            [16] = "T3-S3", [18] = "Nano G2 Ultra", [25] = "Station G1", [31] = "Station G2", [43] = "Heltec V3",
            [44] = "Heltec WSL V3", [48] = "Heltec Wireless Tracker", [50] = "T-Deck", [69] = "Heltec T114", [71] = "SenseCAP T1000-E"
        };

        private static readonly HashSet<int> NrfBoards = new HashSet<int> { 7, 9, 18, 69, 71 };

        /// <summary>Nazwa płytki z numeru modelu Meshtastic; nieznany — pusty tekst.</summary>
        public static string HardwareName(int code) => Hardware.TryGetValue(code, out var name) ? name : "";

        /// <summary>Druga linia portu: „Heltec V3 · CP210x”, „RAK4631 · nRF52840”, „USB · CP210x”.</summary>
        public static string BoardText(int hardware, string chip)
        {
            string model = HardwareName(hardware);
            if (chip == "USB" && NrfBoards.Contains(hardware)) chip = "nRF52840";
            if (model.Length == 0) return chip == "USB" ? "USB" : "USB · " + chip;
            return model + " · " + chip;
        }

        /// <summary>„2.5.6.a1b2c3d” → „2.5”.</summary>
        public static string FirmwareShort(string? version)
        {
            var parts = (version ?? "").Trim().Split('.');
            return parts.Length >= 2 ? parts[0] + "." + parts[1] : (version ?? "").Trim();
        }

        // ------------------------------------------------------------------ teksty wiersza płytki

        public static string TapeText(bool on) => on
            ? "Każda nowo podłączona płytka dostaje profil strony. Płytkę już zaprogramowaną w tej sesji rozpoznaję po numerze węzła i nie programuję jej drugi raz po restarcie."
            : "Tryb ręczny: programujesz płytkę przyciskiem w jej wierszu.";

        public static string ReadyText(BoardSnapshot s)
        {
            string fw = FirmwareShort(s.FirmwareVersion);
            var parts = new List<string> { "Gotowa — Meshtastic" + (fw.Length > 0 ? " " + fw : "") };
            if (s.LongName.Length > 0) parts.Add("nazwa „" + s.LongName + "”");
            if (s.NodeNum != 0) parts.Add("węzeł " + s.NodeHex);
            return string.Join(", ", parts);
        }

        public static string BootingText(int second, string? afterPort) =>
            "Płytka dopiero dostała zasilanie — pytam o nią co sekundę (" +
            Math.Clamp(second, 1, BootSeconds).ToString(CultureInfo.InvariantCulture) + " z " + BootSeconds.ToString(CultureInfo.InvariantCulture) + " s). " +
            (string.IsNullOrEmpty(afterPort) ? "Nie trzeba nic klikać." : "Zaprogramuję ją po " + afterPort + ".");

        public static string WaitingText(string busyPort) => "Gotowa — zaprogramuję ją po " + busyPort + ".";

        public const string BlockedText = "Gotowa — programowanie czeka na klucz strony (karta strony w generatorze paczek).";

        private static readonly string[] StepTexts =
        {
            "Łączę się z płytką", "Zapisuję nazwę", "Zapisuję kanał i klucz", "Ustawiam radio", "Ustawiam rolę", "Zapisuję w pamięci płytki"
        };

        public static string StepText(int step) => StepTexts[Math.Clamp(step, 1, Steps) - 1];

        public static string StepDetail(int step) =>
            " · krok " + Math.Clamp(step, 1, Steps).ToString(CultureInfo.InvariantCulture) + " z " + Steps.ToString(CultureInfo.InvariantCulture) +
            ": połączenie, nazwa, kanał i klucz, radio, rola, zapis";

        public const string RestartText =
            "Płytka zapisała ustawienia i restartuje się — sprawdzę je, gdy wróci (do 30 s). Nie odłączaj kabla.";

        public const string AfterRestart = "odczytana po restarcie";
        public const string AfterSave = "odczytana po zapisie";
        public const string ReadAgain = "odczytana ponownie";

        public static string VerifiedText(BoardTarget t, string how)
        {
            string channel = Show(t.ChannelName) + (t.Channels.Count > 1 ? " (+" + (t.Channels.Count - 1).ToString(CultureInfo.InvariantCulture) + ")" : "");
            return "✓ " + t.LongName + " — " + how + ": kanał " + channel +
                   ", klucz " + t.KeyFingerprint + ", " + RadioText(t.Region, t.Preset) + ", " + HopsText(t.HopLimit) + ", " + t.Role.Text;
        }

        public static string DifferentText(string name, IReadOnlyList<BoardDiff> diffs, int checkedFields) =>
            "! " + name + ": " + string.Join("; ", diffs.Select(d => d.Row)) + "." + (diffs.Count < checkedFields ? " Reszta się zgadza." : "");

        public static string DifferentTable(IReadOnlyList<BoardDiff> diffs) =>
            "! " + (diffs.Count > 0 ? diffs[0].Table : "inne ustawienia") +
            (diffs.Count > 1 ? " (+" + (diffs.Count - 1).ToString(CultureInfo.InvariantCulture) + ")" : "") + " — zaprogramuj ponownie";

        public static string SameBoardText(string name, string time, bool tape) =>
            "To " + name + ", zaprogramowana o " + time + (tape
                ? " — po restarcie wróciła na port, więc w trybie taśmowym nie programuję jej drugi raz."
                : ".");

        public const string NoResponseText =
            "✗ Nie odpowiada przez 10 s. Sprawdź, czy kabel przesyła dane (nie tylko ładuje) i czy na płytce jest Meshtastic. Nic nie zapisano.";

        public const string BusyText =
            "✗ Port używa inny program (np. Meshtastic Web, monitor portu w Arduino). Zamknij go — spróbuję sam co kilka sekund.";

        public static string NotBackText(string name) =>
            "? " + name + ": ustawienia wysłane, ale płytka nie wróciła po restarcie w 30 s. Gdy się uruchomi, kliknij „Sprawdź ponownie”.";

        public static string FailedText(int step, string error) =>
            "✗ Przerwane przy kroku " + Math.Clamp(step, 1, Steps).ToString(CultureInfo.InvariantCulture) + " z " + Steps.ToString(CultureInfo.InvariantCulture) +
            " (" + StepText(step).ToLowerInvariant() + "): " + error.TrimEnd('.') + ". Płytka mogła zapisać część ustawień — zaprogramuj ją ponownie.";

        public static string OpenErrorText(int error) =>
            "✗ Nie mogę otworzyć portu (kod Windows " + error.ToString(CultureInfo.InvariantCulture) + "). Odłącz płytkę i podłącz ją jeszcze raz.";

        public const string VerifiedTable = "✓ sprawdzona";
        public const string NotBackTable = "? nie wróciła po restarcie";

        public static string FailedTable(int step) =>
            "✗ przerwane (krok " + Math.Clamp(step, 1, Steps).ToString(CultureInfo.InvariantCulture) + " z " + Steps.ToString(CultureInfo.InvariantCulture) + ")";

        public static string BoardsBadge(int count) =>
            count == 0 ? "○ brak podłączonych płytek" : "● " + PackageStatusSpec.CountText(count, "płytka podłączona", "płytki podłączone", "płytek podłączonych", "board", "boards", false);

        public static string SkippedText(IReadOnlyCollection<string> ports) =>
            ports.Count == 0 ? "Porty Bluetooth i wbudowane są pomijane."
                             : "Porty Bluetooth i wbudowane (" + string.Join(", ", ports) + ") są pominięte.";

        // ------------------------------------------------------------------ lista płytek (.csv)

        public const string CsvFileName = "plytki-usb.csv";
        public const string CsvHeader = "Data;Godzina;Strona;Nazwa;Krótka;Węzeł;Port;Płytka;Kanał;Klucz;Radio;Rola;Wynik";

        public static string CsvLine(DateTime when, BoardTarget t, string nodeHex, string port, string board, string result) =>
            string.Join(";", new[]
            {
                when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), when.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                t.Side, t.LongName, t.ShortName, nodeHex, port, board, t.ChannelName, t.KeyFingerprint,
                RadioText(t.Region, t.Preset) + " / " + HopsText(t.HopLimit), t.Role.Label, result
            }.Select(Csv));

        private static string Csv(string? value)
        {
            string v = (value ?? "").Replace("\r", " ").Replace("\n", " ");
            return v.IndexOfAny(new[] { ';', '"' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        }

        /// <summary>Następny numer z listy w folderze strony: najwyższy numer płytek „PREFIKS-NN” + 1; brak — 1.</summary>
        public static int NextNumberFromCsv(string? csv, string? prefix)
        {
            string p = CleanPrefix(prefix);
            if (p.Length == 0 || string.IsNullOrEmpty(csv)) return 1;
            var pattern = new Regex("(?:^|;)" + Regex.Escape(p) + @"-(\d{1,3})(?:;|$)");
            int max = 0;
            foreach (var line in csv.Split('\n'))
            {
                var m = pattern.Match(line.TrimEnd('\r'));
                if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) max = Math.Max(max, n);
            }
            return Math.Min(max + 1, 999);
        }

        // ------------------------------------------------------------------ skrypt Meshtastic CLI

        /// <summary>
        /// Skrypt .bat dla Meshtastic CLI (pip install meshtastic) do jednej płytki: port, nazwa i krótka nazwa z wiersza
        /// poleceń albo z pytania. Kanał z linku idzie przez --seturl, tak jak w telefonie. Zawiera klucz kanału.
        /// </summary>
        public static string CliScript(BoardTarget t)
        {
            var sb = new StringBuilder();
            void Line(string text) => sb.Append(text).Append("\r\n");
            Line("@echo off");
            Line("chcp 65001 >nul");
            Line("REM Field TAK Hub - plytka Meshtastic strony " + Regex.Replace(Ascii(t.Side), "[^A-Za-z0-9 _-]", "") + " przez Meshtastic CLI (pip install meshtastic).");
            Line("REM Uzycie: " + "plik.bat COM7 " + t.LongName + " " + t.ShortName + "   (bez parametrow skrypt zapyta o port)");
            Line("REM Plik zawiera klucz kanalu strony - nie udostepniaj go poza organizatorami.");
            Line("set PORT=%~1");
            Line("set NAME=%~2");
            Line("set SHORT=%~3");
            Line("if \"%PORT%\"==\"\" set /p PORT=Port plytki (np. COM7): ");
            Line("if \"%NAME%\"==\"\" set NAME=" + t.LongName);
            Line("if \"%SHORT%\"==\"\" set SHORT=" + t.ShortName);
            Line("meshtastic --port %PORT% --set-owner \"%NAME%\" --set-owner-short \"%SHORT%\"");
            if (t.ChannelLink.Length > 0)
                Line("meshtastic --port %PORT% --seturl \"" + t.ChannelLink + "\"");
            else if (t.Channels.Count > 0)
                Line("meshtastic --port %PORT% --ch-index 0 --ch-set name \"" + t.ChannelName.Replace("\"", "").Replace("%", "%%") + "\" --ch-set psk \"base64:" +
                     Convert.ToBase64String(t.Channels[0].Psk) + "\" --ch-set uplink_enabled true --ch-set downlink_enabled true");
            string preset = t.Preset == null ? "" : " --set lora.modem_preset " + PresetName(t.Preset.Value) + " --set lora.use_preset true";
            Line("meshtastic --port %PORT% --set lora.region " + LoraRegionSpec.NameOf(t.Region) + preset +
                 " --set lora.hop_limit " + t.HopLimit.ToString(CultureInfo.InvariantCulture) + " --set device.role " + RoleName(t.Role.Firmware));
            Line("pause");
            return sb.ToString();
        }

        private static string RoleName(int firmware) => firmware switch
        {
            7 => "TAK",
            10 => "TAK_TRACKER",
            2 => "ROUTER",
            _ => "CLIENT"
        };

        private static string Ascii(string? text)
        {
            string normalized = (text ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'ł' ? 'l' : c == 'Ł' ? 'L' : c);
            }
            return sb.ToString();
        }
    }
}
