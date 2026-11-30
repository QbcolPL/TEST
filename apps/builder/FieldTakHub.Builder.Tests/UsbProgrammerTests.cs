using System;
using System.IO;
using System.Linq;
using System.Text;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using FieldTakHub.Builder.Services.Usb;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Programator płytek USB: ramki i wiadomości Meshtastic, odczyt ustawień płytki, kanał strony taki sam jak w linku
/// paczki, porównanie po restarcie, nazwy, numeracja z listy płytek, porty, skrypt Meshtastic CLI i teksty z projektu.
/// </summary>
public class UsbProgrammerTests
{
    private static readonly byte[] Key32 = Enumerable.Repeat((byte)1, 32).ToArray();

    [Fact]
    public void FramesAreFoundBetweenLogTextAndAcrossReads()
    {
        byte[] payload = { 0x18, 0x2A };
        byte[] framed = MeshtasticToRadio.Frame(payload);
        Assert.Equal(new byte[] { 0x94, 0xC3, 0x00, 0x02, 0x18, 0x2A }, framed);

        byte[] log = Encoding.ASCII.GetBytes("INFO | boot\r\n");
        byte[] stream = log.Concat(framed).Concat(log).Concat(framed).ToArray();
        var reader = new FrameReader();
        reader.Append(stream, 15);
        Assert.Null(reader.Next());
        byte[] rest = stream.Skip(15).ToArray();
        reader.Append(rest, rest.Length);
        Assert.Equal(payload, reader.Next());
        Assert.Equal(payload, reader.Next());
        Assert.Null(reader.Next());
        Assert.Equal(32, MeshtasticToRadio.Wake().Count(b => b == 0xC3));
    }

    [Fact]
    public void AdminMessagesUseMeshtasticFieldNumbers()
    {
        Assert.Equal(new byte[] { 0x80, 0x04, 0x01 }, MeshtasticToRadio.BeginEdit());
        Assert.Equal(new byte[] { 0x88, 0x04, 0x01 }, MeshtasticToRadio.CommitEdit());
        Assert.Equal(new byte[] { 0x82, 0x02, 0x06, 0x12, 0x01, (byte)'A', 0x1A, 0x01, (byte)'B' }, MeshtasticToRadio.SetOwner("A", "B"));
        Assert.Equal(new byte[] { 0x92, 0x02, 0x04, 0x0A, 0x02, 0x08, 0x07 }, MeshtasticToRadio.SetRole(Array.Empty<byte>(), 7));
        Assert.Equal(new byte[] { 0x8A, 0x02, 0x04, 0x08, 0x02, 0x18, 0x00 }, MeshtasticToRadio.DisableChannel(2));

        // Rola dopisana do ustawień urządzenia z płytki: reszta zostaje, liczy się ostatnia wartość pola.
        byte[] device = { 0x08, 0x00, 0x30, 0x01 };
        byte[] admin = MeshtasticToRadio.SetRole(device, 10);
        Assert.Equal(new byte[] { 0x92, 0x02, 0x08, 0x0A, 0x06, 0x08, 0x00, 0x30, 0x01, 0x08, 0x0A }, admin);
        var board = new BoardSnapshot();
        byte[] config = new ProtoWriter().Message(5, new ProtoWriter().Message(1, new ProtoWriter().Raw(device).Varint(1, 10))).ToArray();
        MeshtasticFromRadio.Apply(config, board, 1);
        Assert.Equal(10, board.Role);

        // Pakiet do własnego węzła płytki: ToRadio.packet, port ADMIN_APP (6).
        byte[] frame = MeshtasticToRadio.Admin(0xA1B2C3D4, MeshtasticToRadio.BeginEdit(), 7);
        Assert.Equal(new byte[] { 0x94, 0xC3 }, frame.Take(2).ToArray());
        Assert.Equal(frame.Length - 4, (frame[2] << 8) | frame[3]);
        Assert.Equal(0x0A, frame[4]);
        Assert.Equal(new byte[] { 0x15, 0xD4, 0xC3, 0xB2, 0xA1 }, frame.Skip(6).Take(5).ToArray());
    }

    [Fact]
    public void BoardAnswerIsReadIntoASnapshot()
    {
        const uint nonce = 4242;
        const uint node = 0xA1B2C3D4;
        var frames = new[]
        {
            new ProtoWriter().Message(3, new ProtoWriter().Varint(1, node).Varint(8, 12)),
            new ProtoWriter().Message(4, new ProtoWriter().Varint(1, node).Message(2, new ProtoWriter().Text(2, "BLUFOR-07").Text(3, "BL07").Varint(5, 43))),
            new ProtoWriter().Message(4, new ProtoWriter().Varint(1, 0x11111111).Message(2, new ProtoWriter().Text(2, "INNA").Text(3, "IN01").Varint(5, 9))),
            new ProtoWriter().Message(13, new ProtoWriter().Text(1, "2.5.6.a1b2c3d").Varint(9, 43)),
            new ProtoWriter().Message(5, new ProtoWriter().Bytes(6, UsbBoardSpec.LoraConfig(3, 6, 3))),
            new ProtoWriter().Message(5, new ProtoWriter().Message(1, new ProtoWriter().Varint(1, 7))),
            new ProtoWriter().Message(10, new ProtoWriter().Varint(1, 0).Bytes(2, UsbBoardSpec.ChannelSettings("BLUFOR-MESH", Key32)).Varint(3, 1)),
            new ProtoWriter().Message(10, new ProtoWriter().Varint(1, 1).Bytes(2, UsbBoardSpec.ChannelSettings("STARA", new byte[16])).Varint(3, 2)),
            new ProtoWriter().Varint(7, nonce)
        };
        var board = new BoardSnapshot();
        foreach (var frame in frames) MeshtasticFromRadio.Apply(frame.ToArray(), board, nonce);

        Assert.True(board.Complete);
        Assert.Equal("!a1b2c3d4", board.NodeHex);
        Assert.Equal(12u, board.RebootCount);
        Assert.Equal("BLUFOR-07", board.LongName);
        Assert.Equal("BL07", board.ShortName);
        Assert.Equal("Heltec V3", UsbBoardSpec.HardwareName(board.Hardware));
        Assert.Equal("2.5", UsbBoardSpec.FirmwareShort(board.FirmwareVersion));
        Assert.True(board.HasLora);
        Assert.True(board.UsePreset);
        Assert.Equal((3, 6, 3), (board.Region, board.Preset, board.HopLimit));
        Assert.Equal(7, board.Role);
        Assert.Equal(new[] { "BLUFOR-MESH", "STARA" }, board.Channels.Select(c => c.Name).ToArray());
        Assert.Equal(Key32, board.Channels[0].Psk);
        Assert.Equal("Gotowa — Meshtastic 2.5, nazwa „BLUFOR-07”, węzeł !a1b2c3d4", UsbBoardSpec.ReadyText(board));

        // Koniec odpowiedzi na inne (stare) zapytanie nie kończy odczytu.
        var other = new BoardSnapshot();
        MeshtasticFromRadio.Apply(new ProtoWriter().Varint(7, 1).ToArray(), other, nonce);
        Assert.False(other.Complete);
    }

    [Fact]
    public void ProgrammerSendsTheSameChannelAndRadioAsThePackageLink()
    {
        var side = new CleanFactionProfileModel
        {
            Name = "BLUFOR",
            ChannelName = "Łączność-ABC",
            Psk = Convert.ToBase64String(Key32),
            LoraRegion = "EU_868",
            LoraModemPreset = "LONG_FAST",
            HopLimit = 4
        };
        string link = CleanFactionPackageEngine.BuildMeshtasticChannelSetUrl(side);
        var fromLink = UsbBoardSpec.DecodeChannelLink(link);
        Assert.NotNull(fromLink);

        var radio = UsbBoardSpec.SideRadioOf(side.ChannelName, side.Psk, "", side.LoraRegion, side.LoraModemPreset, side.HopLimit);
        Assert.True(radio.Ok);
        Assert.Equal(fromLink!.Channels[0].Settings, radio.Channels[0].Settings);
        Assert.Equal(fromLink.Lora, radio.Lora);
        Assert.Equal(ChannelNameSpec.Effective(side.ChannelName), radio.ChannelName);

        // Ten sam link wpisany w kartę strony daje płytce te same bajty.
        var viaLink = UsbBoardSpec.SideRadioOf("inna nazwa", "", link, "US", "SHORT_FAST", 7);
        Assert.True(viaLink.Ok);
        Assert.Equal(radio.Channels[0].Settings, viaLink.Channels[0].Settings);
        Assert.Equal(radio.Lora, viaLink.Lora);
        Assert.Equal((3, 0, 4), (viaLink.Region, viaLink.Preset ?? -1, viaLink.HopLimit));
        Assert.Equal(link, viaLink.ChannelLink);
    }

    [Fact]
    public void LinkWithoutRegionTakesItFromTheSideCard()
    {
        byte[] alfa = new ProtoWriter().Bytes(2, Key32).Text(3, "ALFA").ToArray();
        byte[] beta = new ProtoWriter().Bytes(2, new byte[16]).Text(3, "BETA").ToArray();
        byte[] lora = new ProtoWriter().Varint(1, 1).Varint(2, 4).ToArray();
        byte[] set = new ProtoWriter().Bytes(1, alfa).Bytes(1, beta).Bytes(2, lora).ToArray();
        string link = "https://meshtastic.org/e/#" + Convert.ToBase64String(set).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var radio = UsbBoardSpec.SideRadioOf("ignorowana", "", link, "UA_868", "SHORT_FAST", 5);
        Assert.True(radio.Ok);
        Assert.Equal(new[] { "ALFA", "BETA" }, radio.Channels.Select(c => c.Name).ToArray());
        Assert.Equal(LoraRegionSpec.Code("UA_868"), radio.Region);
        Assert.Equal(4, radio.Preset);
        Assert.Equal(5, radio.HopLimit);
        Assert.Equal(lora.Concat(new ProtoWriter().Varint(7, 15).Varint(8, 5).ToArray()).ToArray(), radio.Lora);
        Assert.Equal(alfa, radio.Channels[0].Settings);
    }

    [Fact]
    public void SideWithoutPrivateKeyCannotBeProgrammed()
    {
        var missing = UsbBoardSpec.SideRadioOf("ORGA-MESH", "", "", "EU_868", "LONG_FAST", 4);
        Assert.False(missing.Ok);
        Assert.True(missing.KeyMissing);
        Assert.Contains("„Nowy klucz”", missing.Problem);

        var shortKey = UsbBoardSpec.SideRadioOf("ORGA-MESH", Convert.ToBase64String(new byte[5]), "", "EU_868", "LONG_FAST", 4);
        Assert.False(shortKey.Ok);
        Assert.False(shortKey.KeyMissing);

        byte[] settings = new ProtoWriter().Bytes(2, new byte[] { 1 }).Text(3, "LongFast").ToArray();
        string publicLink = "https://meshtastic.org/e/#" + Convert.ToBase64String(new ProtoWriter().Bytes(1, settings).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var publicChannel = UsbBoardSpec.SideRadioOf("ORGA-MESH", Convert.ToBase64String(Key32), publicLink, "EU_868", "LONG_FAST", 4);
        Assert.False(publicChannel.Ok);
        Assert.Contains("klucza prywatnego", publicChannel.Problem);

        var broken = UsbBoardSpec.SideRadioOf("ORGA-MESH", Convert.ToBase64String(Key32), "https://meshtastic.org/e/#%%%", "EU_868", "LONG_FAST", 4);
        Assert.False(broken.Ok);
    }

    [Fact]
    public void BoardIsComparedWithTheSideAfterRestart()
    {
        var radio = UsbBoardSpec.SideRadioOf("BLUFOR-MESH", Convert.ToBase64String(Key32), "", "EU_868", "SHORT_FAST", 3);
        var target = UsbBoardSpec.Target("BLUFOR", "BLUFOR-07", "BL07", radio, UsbBoardSpec.RoleFor("Auto"), true);
        var board = BoardLike(target);
        Assert.Empty(UsbBoardSpec.Differences(target, board));
        Assert.Equal("✓ BLUFOR-07 — odczytana po restarcie: kanał BLUFOR-MESH, klucz 72CD-6E84, EU 868 / Short fast, 3 skoki, rola z telefonem",
                     UsbBoardSpec.VerifiedText(target, UsbBoardSpec.AfterRestart));

        board.Region = 1;
        var diffs = UsbBoardSpec.Differences(target, board);
        Assert.Single(diffs);
        Assert.Equal("! BLUFOR-04: płytka ma region US, a strona EU 868. Reszta się zgadza.",
                     UsbBoardSpec.DifferentText("BLUFOR-04", diffs, UsbBoardSpec.CheckedFields(target)));
        Assert.Equal("! region US zamiast EU 868 — zaprogramuj ponownie", UsbBoardSpec.DifferentTable(diffs));

        // Kanał z poprzedniej gry zostaje włączony, choć strona chce tylko swojego, i rola się nie zgadza.
        board.Region = 3;
        board.Role = 0;
        board.SetChannel(new BoardChannel(1, 2, "STARA", new byte[16]));
        var more = UsbBoardSpec.Differences(target, board);
        Assert.Equal(new[] { "dodatkowy kanał „STARA”", "rola klienta zamiast z telefonem" }, more.Select(d => d.Table).ToArray());
        Assert.Equal("płytka ma rolę klienta, a strona rolę z telefonem", more[1].Row);
    }

    [Fact]
    public void NamesFollowTheDesign()
    {
        Assert.Equal("BLUFOR-07", UsbBoardSpec.LongName("blufor", 7));
        Assert.Equal("BL07", UsbBoardSpec.ShortName("BLUFOR", 7));
        Assert.Equal("B123", UsbBoardSpec.ShortName("BLUFOR", 123));
        Assert.Equal("AP01", UsbBoardSpec.ShortName("A", 1));
        Assert.Equal("PLYTKA-01", UsbBoardSpec.LongName("", 1));
        Assert.Equal("PL05", UsbBoardSpec.ShortName("", 5));
        Assert.Equal("LODZ-1AE", UsbBoardSpec.CleanPrefix("Łódź-1 ąę"));
        Assert.Equal("ALFA-", UsbBoardSpec.PrefixInput("alfa-"));
        Assert.Equal("ALFA", UsbBoardSpec.CleanPrefix("alfa-"));
        Assert.Equal(12, UsbBoardSpec.PrefixInput("ABCDEFGHIJKLMNOP").Length);
        Assert.Equal(7, UsbBoardSpec.ParseNumber("07"));
        Assert.Null(UsbBoardSpec.ParseNumber("0"));
        Assert.Null(UsbBoardSpec.ParseNumber("1234"));
        Assert.Null(UsbBoardSpec.ParseNumber(""));
    }

    [Fact]
    public void RoleComesFromTheSideCard()
    {
        Assert.Equal(new[] { "Z telefonem (ATAK)", "Lokalizator bez telefonu", "Zwykły klient", "Przekaźnik stały" },
                     UsbBoardSpec.Roles.Select(r => r.Label).ToArray());
        Assert.Equal(7, UsbBoardSpec.RoleFor("Auto").Firmware);
        Assert.Equal(7, UsbBoardSpec.RoleFor(null).Firmware);
        Assert.Equal(10, UsbBoardSpec.RoleFor("TAK_Tracker").Firmware);
        Assert.Equal(0, UsbBoardSpec.RoleFor("client").Firmware);
        Assert.Equal(2, UsbBoardSpec.RoleFor("Router").Firmware);
        Assert.True(UsbBoardSpec.RoleFor("Router").Warn);
        Assert.Equal("nr 5", UsbBoardSpec.RoleOf(5));
    }

    [Fact]
    public void NumberingContinuesFromTheSideList()
    {
        var radio = UsbBoardSpec.SideRadioOf("BLUFOR-MESH", Convert.ToBase64String(Key32), "", "EU_868", "SHORT_FAST", 3);
        var target = UsbBoardSpec.Target("BLUFOR", "BLUFOR-12", "BL12", radio, UsbBoardSpec.RoleFor("TAK"), true);
        string line = UsbBoardSpec.CsvLine(new DateTime(2026, 11, 30, 14, 25, 0), target, "!5e0c7a32", "COM7", "Heltec V3 · CP210x", UsbBoardSpec.VerifiedTable);
        Assert.Equal("2026-11-30;14:25:00;BLUFOR;BLUFOR-12;BL12;!5e0c7a32;COM7;Heltec V3 · CP210x;BLUFOR-MESH;72CD-6E84;EU 868 / Short fast / 3 skoki;Z telefonem (ATAK);✓ sprawdzona", line);

        string csv = UsbBoardSpec.CsvHeader + "\r\n" + line + "\r\n";
        Assert.Equal(13, UsbBoardSpec.NextNumberFromCsv(csv, "BLUFOR"));
        Assert.Equal(1, UsbBoardSpec.NextNumberFromCsv(csv, "OPFOR"));
        Assert.Equal(1, UsbBoardSpec.NextNumberFromCsv("", "BLUFOR"));
        Assert.EndsWith(";\"a;b\"", UsbBoardSpec.CsvLine(DateTime.Now, target, "", "COM7", "USB", "a;b"));
    }

    [Fact]
    public void BluetoothAndBuiltInPortsAreSkipped()
    {
        Assert.True(UsbBoardSpec.ClassifyPort(@"\Device\BthModem0").Skip);
        Assert.True(UsbBoardSpec.ClassifyPort(@"\Device\Serial0").Skip);
        Assert.Equal(("CP210x", false), UsbBoardSpec.ClassifyPort(@"\Device\Silabser0"));
        Assert.Equal(("CH340/CH9102", false), UsbBoardSpec.ClassifyPort(@"\Device\CH343USB0"));
        Assert.Equal(("USB", false), UsbBoardSpec.ClassifyPort(@"\Device\USBSER000"));
        Assert.Equal("RAK4631 · nRF52840", UsbBoardSpec.BoardText(9, "USB"));
        Assert.Equal("Heltec V3 · CP210x", UsbBoardSpec.BoardText(43, "CP210x"));
        Assert.Equal("USB · CP210x", UsbBoardSpec.BoardText(0, "CP210x"));
        Assert.Equal("Porty Bluetooth i wbudowane (COM1, COM3) są pominięte.", UsbBoardSpec.SkippedText(new[] { "COM1", "COM3" }));
        Assert.Equal("● 3 płytki podłączone", UsbBoardSpec.BoardsBadge(3));
        Assert.Equal("● 5 płytek podłączonych", UsbBoardSpec.BoardsBadge(5));
        Assert.Equal(7, UsbSerialLink.PortNumber("COM7"));
    }

    [Fact]
    public void RegionNamesComeFromTheSameTableAsCodes()
    {
        Assert.Equal("EU_868", LoraRegionSpec.NameOf(3));
        Assert.Equal("UNSET", LoraRegionSpec.NameOf(0));
        Assert.Equal("UNSET", LoraRegionSpec.NameOf(99));
        foreach (var name in LoraRegionSpec.Options) Assert.Equal(name, LoraRegionSpec.NameOf(LoraRegionSpec.Code(name)));
        Assert.Equal("nieustawiony", UsbBoardSpec.RegionText(0));
    }

    [Fact]
    public void CliScriptUsesTheKeyOrTheLink()
    {
        var radio = UsbBoardSpec.SideRadioOf("BLUFOR-MESH", Convert.ToBase64String(Key32), "", "EU_868", "SHORT_FAST", 3);
        var target = UsbBoardSpec.Target("BLUFOR", "BLUFOR-07", "BL07", radio, UsbBoardSpec.RoleFor("TAK_Tracker"), true);
        string script = UsbBoardSpec.CliScript(target);
        Assert.Contains("--set-owner \"%NAME%\" --set-owner-short \"%SHORT%\"", script);
        Assert.Contains("--ch-set psk \"base64:" + Convert.ToBase64String(Key32) + "\"", script);
        Assert.Contains("--set lora.region EU_868 --set lora.modem_preset SHORT_FAST", script);
        Assert.Contains("--set device.role TAK_TRACKER", script);
        Assert.DoesNotContain("\n", script.Replace("\r\n", ""));

        var side = new CleanFactionProfileModel { Name = "OPFOR", ChannelName = "OPFOR-MESH", Psk = Convert.ToBase64String(Key32) };
        string link = CleanFactionPackageEngine.BuildMeshtasticChannelSetUrl(side);
        var viaLink = UsbBoardSpec.Target("OPFOR", "OPFOR-01", "OP01", UsbBoardSpec.SideRadioOf("", "", link, "EU_868", "SHORT_FAST", 3), UsbBoardSpec.RoleFor("TAK"), true);
        string linkScript = UsbBoardSpec.CliScript(viaLink);
        Assert.Contains("--seturl \"" + link + "\"", linkScript);
        Assert.DoesNotContain("base64:", linkScript);
    }

    [Fact]
    public void ScreenFollowsTheDesign()
    {
        string view = File.ReadAllText(BuilderPath(Path.Combine("Services", "MeshtasticUsbProvisionerView.cs")));
        foreach (var text in new[]
        {
            "public static void AttachUsbTab(", "public static void ShowUsbProvisionerForFaction(", "public static void ShowUsbProvisionerTab(",
            "public static void HideUsbTabOnly(", "\"Programator płytek USB\"", "\"1. STRONA\"", "\"2. NAZWY PŁYTEK\"", "\"3. ROLA PŁYTKI\"",
            "\"PODŁĄCZONE PŁYTKI\"", "\"Tryb taśmowy\"", "\"ZAPROGRAMOWANE W TEJ SESJI · ", "Szczegóły połączenia (log portu)",
            "\"zmień w karcie strony ›\"", "\"Zapisz listę (.csv)\"", "\"Skrypt Meshtastic CLI\"", "FthIcons.Usb"
        })
            Assert.Contains(text, view);
        // Ukryty przycisk dawnego górnego paska: pasek boczny chowa go po napisie „Programator USB”.
        Assert.Contains("Masowy Programator USB", view);

        string engine = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderCoreSidebarAndProjectEngine.cs")));
        Assert.DoesNotContain("V34CleanUsbProgrammerBridge", engine);
        Assert.Contains("MeshtasticUsbProvisionerView.ShowUsbProvisionerTab(win);", engine);
    }

    private static BoardSnapshot BoardLike(BoardTarget target)
    {
        var board = new BoardSnapshot
        {
            NodeNum = 0x0F3E9A21,
            HasLora = true,
            UsePreset = true,
            Preset = target.Preset ?? 0,
            Region = target.Region,
            HopLimit = target.HopLimit,
            HasDevice = true,
            Role = target.Role.Firmware,
            Complete = true
        };
        board.SetUser(board.NodeNum, target.LongName, target.ShortName, 9);
        for (int i = 0; i < target.Channels.Count; i++)
            board.SetChannel(new BoardChannel(i, i == 0 ? 1 : 2, target.Channels[i].Name, target.Channels[i].Psk));
        return board;
    }

    private static string BuilderPath(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string builder = Path.Combine(dir.FullName, "FieldTakHub.Builder");
            if (File.Exists(Path.Combine(builder, "MainWindow.xaml")))
                return Path.Combine(builder, relative);
        }
        throw new InvalidOperationException("Nie znaleziono folderu FieldTakHub.Builder nad " + AppContext.BaseDirectory);
    }
}
