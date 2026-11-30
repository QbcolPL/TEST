using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FieldTakHub.Builder.Services.Usb
{
    /// <summary>Kanał na płytce tak, jak go odczytano: indeks 0–7, rola (0 wyłączony, 1 główny, 2 dodatkowy), nazwa, klucz.</summary>
    internal sealed record BoardChannel(int Index, int Role, string Name, byte[] Psk);

    /// <summary>Ustawienia płytki odczytane przez USB — odpowiedź Meshtastic na zapytanie o konfigurację (want_config).</summary>
    internal sealed class BoardSnapshot
    {
        private readonly Dictionary<uint, (string Long, string Short, int Hardware)> _users = new Dictionary<uint, (string, string, int)>();

        public uint NodeNum { get; set; }
        /// <summary>Licznik uruchomień płytki (MyNodeInfo.reboot_count) — po restarcie jest większy.</summary>
        public uint RebootCount { get; set; }
        public string FirmwareVersion { get; set; } = "";
        public int MetadataHardware { get; set; }
        public bool HasLora { get; set; }
        public bool UsePreset { get; set; }
        public int Preset { get; set; }
        public int Region { get; set; }
        public int HopLimit { get; set; }
        public bool HasDevice { get; set; }
        public int Role { get; set; }
        /// <summary>Ustawienia urządzenia (Config.device) w postaci z płytki — programator zmienia w nich tylko rolę.</summary>
        public byte[] DeviceConfig { get; set; } = Array.Empty<byte>();
        public List<BoardChannel> Channels { get; } = new List<BoardChannel>();
        /// <summary>Płytka przysłała config_complete_id z numerem tego zapytania — odpowiedź jest pełna.</summary>
        public bool Complete { get; set; }
        public int Frames { get; set; }

        public string NodeHex => NodeNum == 0 ? "" : "!" + NodeNum.ToString("x8", CultureInfo.InvariantCulture);
        public string LongName => _users.TryGetValue(NodeNum, out var u) ? u.Long : "";
        public string ShortName => _users.TryGetValue(NodeNum, out var u) ? u.Short : "";
        public int Hardware => MetadataHardware != 0 ? MetadataHardware : _users.TryGetValue(NodeNum, out var u) ? u.Hardware : 0;

        internal void SetUser(uint num, string longName, string shortName, int hardware) => _users[num] = (longName, shortName, hardware);

        internal void SetChannel(BoardChannel channel)
        {
            Channels.RemoveAll(c => c.Index == channel.Index);
            Channels.Add(channel);
            Channels.Sort((a, b) => a.Index.CompareTo(b.Index));
        }
    }

    /// <summary>Strumień z portu: ramki 0x94 0xC3, długość (2 B, big-endian), FromRadio. Reszta to tekst logu płytki.</summary>
    internal sealed class FrameReader
    {
        public const int MaxPayload = 512;
        private readonly List<byte> _buffer = new List<byte>();

        public void Append(byte[] data, int count)
        {
            for (int i = 0; i < count && i < data.Length; i++) _buffer.Add(data[i]);
        }

        /// <summary>Następna pełna ramka (sam FromRadio) albo null, gdy trzeba poczekać na dalsze bajty.</summary>
        public byte[]? Next()
        {
            while (true)
            {
                int start = -1;
                for (int i = 0; i + 1 < _buffer.Count; i++)
                {
                    if (_buffer[i] == 0x94 && _buffer[i + 1] == 0xC3) { start = i; break; }
                }
                if (start < 0)
                {
                    // Ostatni bajt może być początkiem nagłówka, który dojdzie z następnym odczytem.
                    if (_buffer.Count > 1) _buffer.RemoveRange(0, _buffer.Count - 1);
                    return null;
                }
                if (start > 0) _buffer.RemoveRange(0, start);
                if (_buffer.Count < 4) return null;
                int length = (_buffer[2] << 8) | _buffer[3];
                if (length == 0 || length > MaxPayload)
                {
                    _buffer.RemoveRange(0, 2);
                    continue;
                }
                if (_buffer.Count < 4 + length) return null;
                byte[] payload = _buffer.GetRange(4, length).ToArray();
                _buffer.RemoveRange(0, 4 + length);
                return payload;
            }
        }
    }

    /// <summary>Odczyt protobuf: tylko to, czego potrzebuje programator (varint, długość, fixed32, pomijanie reszty).</summary>
    internal sealed class ProtoReader
    {
        private readonly byte[] _bytes;
        private int _position;
        private readonly int _end;

        public ProtoReader(byte[] bytes)
        {
            _bytes = bytes;
            _position = 0;
            _end = bytes.Length;
        }

        public bool More => _position < _end;

        public ulong Varint()
        {
            ulong value = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                if (_position >= _end) throw new FormatException("varint poza ramką");
                byte b = _bytes[_position++];
                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
            }
            throw new FormatException("varint za długi");
        }

        public (int Field, int Wire) Tag()
        {
            ulong tag = Varint();
            return ((int)(tag >> 3), (int)(tag & 7));
        }

        public byte[] Bytes()
        {
            ulong length = Varint();
            if (length > (ulong)(_end - _position)) throw new FormatException("pole dłuższe niż ramka");
            var result = new byte[(int)length];
            Buffer.BlockCopy(_bytes, _position, result, 0, (int)length);
            _position += (int)length;
            return result;
        }

        public string Text() => Encoding.UTF8.GetString(Bytes());

        public void Skip(int wire)
        {
            switch (wire)
            {
                case 0: Varint(); break;
                case 1: Advance(8); break;
                case 2: Bytes(); break;
                case 5: Advance(4); break;
                default: throw new FormatException("nieznany typ pola " + wire.ToString(CultureInfo.InvariantCulture));
            }
        }

        private void Advance(int count)
        {
            if (_end - _position < count) throw new FormatException("pole poza ramką");
            _position += count;
        }
    }

    /// <summary>Zapis protobuf dla wiadomości ToRadio i AdminMessage.</summary>
    internal sealed class ProtoWriter
    {
        private readonly MemoryStream _stream = new MemoryStream();

        public ProtoWriter Varint(int field, ulong value)
        {
            WriteVarint((ulong)((field << 3) | 0));
            WriteVarint(value);
            return this;
        }

        public ProtoWriter Fixed32(int field, uint value)
        {
            WriteVarint((ulong)((field << 3) | 5));
            _stream.WriteByte((byte)value);
            _stream.WriteByte((byte)(value >> 8));
            _stream.WriteByte((byte)(value >> 16));
            _stream.WriteByte((byte)(value >> 24));
            return this;
        }

        public ProtoWriter Bytes(int field, byte[] data)
        {
            WriteVarint((ulong)((field << 3) | 2));
            WriteVarint((ulong)data.Length);
            _stream.Write(data, 0, data.Length);
            return this;
        }

        public ProtoWriter Text(int field, string text) => Bytes(field, Encoding.UTF8.GetBytes(text ?? ""));

        public ProtoWriter Message(int field, ProtoWriter inner) => Bytes(field, inner.ToArray());

        /// <summary>Gotowe bajty wiadomości bez nagłówka pola — do dopisania pól na końcu.</summary>
        public ProtoWriter Raw(byte[] bytes)
        {
            _stream.Write(bytes, 0, bytes.Length);
            return this;
        }

        public byte[] ToArray() => _stream.ToArray();

        private void WriteVarint(ulong value)
        {
            while (value >= 0x80)
            {
                _stream.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }
            _stream.WriteByte((byte)value);
        }
    }

    /// <summary>Wiadomości do płytki (ToRadio w ramce 0x94 0xC3) i polecenia administracyjne (AdminMessage).</summary>
    internal static class MeshtasticToRadio
    {
        public const int PortAdmin = 6;

        public static byte[] Frame(byte[] toRadio)
        {
            var framed = new byte[4 + toRadio.Length];
            framed[0] = 0x94;
            framed[1] = 0xC3;
            framed[2] = (byte)((toRadio.Length >> 8) & 0xFF);
            framed[3] = (byte)(toRadio.Length & 0xFF);
            Buffer.BlockCopy(toRadio, 0, framed, 4, toRadio.Length);
            return framed;
        }

        /// <summary>32 bajty 0xC3 budzą interfejs protobuf płytki.</summary>
        public static byte[] Wake()
        {
            var bytes = new byte[32];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = 0xC3;
            return bytes;
        }

        public static byte[] WantConfig(uint nonce) => Frame(new ProtoWriter().Varint(3, nonce).ToArray());

        /// <summary>Polecenie administracyjne do własnego węzła płytki (MeshPacket.to = numer węzła).</summary>
        public static byte[] Admin(uint nodeNum, byte[] admin, uint packetId)
        {
            var data = new ProtoWriter().Varint(1, PortAdmin).Bytes(2, admin).Varint(3, 1);
            var packet = new ProtoWriter().Fixed32(2, nodeNum).Message(4, data).Fixed32(6, packetId).Varint(10, 1);
            return Frame(new ProtoWriter().Message(1, packet).ToArray());
        }

        public static byte[] BeginEdit() => new ProtoWriter().Varint(64, 1).ToArray();

        public static byte[] CommitEdit() => new ProtoWriter().Varint(65, 1).ToArray();

        public static byte[] SetOwner(string longName, string shortName) =>
            new ProtoWriter().Message(32, new ProtoWriter().Text(2, longName).Text(3, shortName)).ToArray();

        /// <summary>Kanał o indeksie 0–7 z gotowymi ustawieniami (ChannelSettings): rola 1 główny, 2 dodatkowy.</summary>
        public static byte[] SetChannel(int index, int role, byte[] settings) =>
            new ProtoWriter().Message(33, new ProtoWriter().Varint(1, (ulong)index).Bytes(2, settings).Varint(3, (ulong)role)).ToArray();

        /// <summary>Kanał wyłączony (rola 0, bez nazwy i klucza) — kanał z poprzedniej gry znika z płytki.</summary>
        public static byte[] DisableChannel(int index) =>
            new ProtoWriter().Message(33, new ProtoWriter().Varint(1, (ulong)index).Varint(3, 0)).ToArray();

        /// <summary>Radio LoRa (Config.lora) — te same bajty, które dostaje telefon w linku kanału strony.</summary>
        public static byte[] SetLora(byte[] lora) =>
            new ProtoWriter().Message(34, new ProtoWriter().Bytes(6, lora)).ToArray();

        /// <summary>
        /// Rola płytki: ustawienia urządzenia z płytki z dopisaną rolą. W protobuf liczy się ostatnia wartość pola,
        /// więc reszta (strefa czasowa, przycisk, brzęczyk) zostaje taka, jaka była.
        /// </summary>
        public static byte[] SetRole(byte[] deviceConfig, int role)
        {
            var device = new ProtoWriter().Raw(deviceConfig ?? Array.Empty<byte>()).Varint(1, (ulong)role);
            return new ProtoWriter().Message(34, new ProtoWriter().Message(1, device)).ToArray();
        }
    }

    /// <summary>Odpowiedzi płytki (FromRadio): numer węzła, firmware, właściciel, radio, rola, kanały, koniec konfiguracji.</summary>
    internal static class MeshtasticFromRadio
    {
        public static void Apply(byte[] payload, BoardSnapshot snapshot, uint nonce)
        {
            var r = new ProtoReader(payload);
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 3 && wire == 2) MyInfo(r.Bytes(), snapshot);
                else if (field == 4 && wire == 2) NodeInfo(r.Bytes(), snapshot);
                else if (field == 5 && wire == 2) Config(r.Bytes(), snapshot);
                else if (field == 7 && wire == 0) { if ((uint)r.Varint() == nonce) snapshot.Complete = true; }
                else if (field == 10 && wire == 2) Channel(r.Bytes(), snapshot);
                else if (field == 13 && wire == 2) Metadata(r.Bytes(), snapshot);
                else r.Skip(wire);
            }
            snapshot.Frames++;
        }

        private static void MyInfo(byte[] bytes, BoardSnapshot s)
        {
            var r = new ProtoReader(bytes);
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 1 && wire == 0) s.NodeNum = (uint)r.Varint();
                else if (field == 8 && wire == 0) s.RebootCount = (uint)r.Varint();
                else r.Skip(wire);
            }
        }

        private static void NodeInfo(byte[] bytes, BoardSnapshot s)
        {
            var r = new ProtoReader(bytes);
            uint num = 0;
            string longName = "", shortName = "";
            int hardware = 0;
            bool hasUser = false;
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 1 && wire == 0) num = (uint)r.Varint();
                else if (field == 2 && wire == 2)
                {
                    hasUser = true;
                    var u = new ProtoReader(r.Bytes());
                    while (u.More)
                    {
                        var (uf, uw) = u.Tag();
                        if (uf == 2 && uw == 2) longName = u.Text();
                        else if (uf == 3 && uw == 2) shortName = u.Text();
                        else if (uf == 5 && uw == 0) hardware = (int)u.Varint();
                        else u.Skip(uw);
                    }
                }
                else r.Skip(wire);
            }
            if (hasUser && num != 0) s.SetUser(num, longName, shortName, hardware);
        }

        private static void Config(byte[] bytes, BoardSnapshot s)
        {
            var r = new ProtoReader(bytes);
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 1 && wire == 2)
                {
                    s.HasDevice = true;
                    s.Role = 0;
                    s.DeviceConfig = r.Bytes();
                    var d = new ProtoReader(s.DeviceConfig);
                    while (d.More)
                    {
                        var (df, dw) = d.Tag();
                        if (df == 1 && dw == 0) s.Role = (int)d.Varint();
                        else d.Skip(dw);
                    }
                }
                else if (field == 6 && wire == 2)
                {
                    s.HasLora = true;
                    s.UsePreset = false;
                    s.Preset = 0;
                    s.Region = 0;
                    s.HopLimit = 0;
                    var l = new ProtoReader(r.Bytes());
                    while (l.More)
                    {
                        var (lf, lw) = l.Tag();
                        if (lf == 1 && lw == 0) s.UsePreset = l.Varint() != 0;
                        else if (lf == 2 && lw == 0) s.Preset = (int)l.Varint();
                        else if (lf == 7 && lw == 0) s.Region = (int)l.Varint();
                        else if (lf == 8 && lw == 0) s.HopLimit = (int)l.Varint();
                        else l.Skip(lw);
                    }
                }
                else r.Skip(wire);
            }
        }

        private static void Channel(byte[] bytes, BoardSnapshot s)
        {
            var r = new ProtoReader(bytes);
            int index = 0, role = 0;
            string name = "";
            byte[] psk = Array.Empty<byte>();
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 1 && wire == 0) index = (int)r.Varint();
                else if (field == 2 && wire == 2)
                {
                    var c = new ProtoReader(r.Bytes());
                    while (c.More)
                    {
                        var (cf, cw) = c.Tag();
                        if (cf == 2 && cw == 2) psk = c.Bytes();
                        else if (cf == 3 && cw == 2) name = c.Text();
                        else c.Skip(cw);
                    }
                }
                else if (field == 3 && wire == 0) role = (int)r.Varint();
                else r.Skip(wire);
            }
            if (index >= 0 && index <= 7) s.SetChannel(new BoardChannel(index, role, name, psk));
        }

        private static void Metadata(byte[] bytes, BoardSnapshot s)
        {
            var r = new ProtoReader(bytes);
            while (r.More)
            {
                var (field, wire) = r.Tag();
                if (field == 1 && wire == 2) s.FirmwareVersion = r.Text();
                else if (field == 9 && wire == 0) s.MetadataHardware = (int)r.Varint();
                else r.Skip(wire);
            }
        }
    }
}
