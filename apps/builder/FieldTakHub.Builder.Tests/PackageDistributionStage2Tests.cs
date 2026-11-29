using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>Generator paczek .ftak, etap 2: okno „Rozdaj paczkę”, plakat z kodem z chmury, kodem Wi-Fi albo bez kodu.</summary>
public class PackageDistributionStage2Tests
{
    private const string FixedToken = "0123456789abcdef0123456789abcdef";

    // ── Plakat: trzy wybory organizatora ──

    [Fact]
    public void PosterModesUseTheOrganizersWording()
    {
        Assert.Equal("Plakat bez kodu paczki: tabela łączności, SOS i instrukcja", PosterQrModeSpec.Label(PosterQrModeSpec.None, english: false));
        Assert.Equal("Kod z linkiem z chmury", PosterQrModeSpec.Label(PosterQrModeSpec.Cloud, english: false));
        Assert.Equal("Kod Wi-Fi do Buildera — działa tylko wtedy, gdy laptop organizatora jest w tej samej sieci",
            PosterQrModeSpec.Label(PosterQrModeSpec.Wifi, english: false));
        Assert.All(PosterQrModeSpec.All, mode => Assert.False(string.IsNullOrWhiteSpace(PosterQrModeSpec.Label(mode, english: true))));
    }

    [Theory]
    [InlineData("Cloud", "Cloud")]
    [InlineData("cloud", "Cloud")]
    [InlineData("Wifi", "Wifi")]
    [InlineData("WI-FI", "Wifi")]
    [InlineData("None", "None")]
    [InlineData("", "None")]
    [InlineData(null, "None")]
    [InlineData("bzdura", "None")]
    public void PosterModeFromProjectFallsBackToNoCode(string? stored, string expected)
    {
        Assert.Equal(expected, PosterQrModeSpec.Normalize(stored));
    }

    // ── Link z chmury ──

    [Theory]
    [InlineData("https://drive.google.com/file/d/1AbC-dEf_123/view?usp=sharing", "https://drive.usercontent.google.com/download?id=1AbC-dEf_123&export=download&confirm=t")]
    [InlineData("https://drive.google.com/open?id=1AbC", "https://drive.usercontent.google.com/download?id=1AbC&export=download&confirm=t")]
    [InlineData("https://drive.google.com/uc?export=download&id=1AbC", "https://drive.usercontent.google.com/download?id=1AbC&export=download&confirm=t")]
    [InlineData("https://drive.google.com/file/d/1AbC/view?usp=sharing&resourcekey=0-XyZ", "https://drive.usercontent.google.com/download?id=1AbC&export=download&confirm=t&resourcekey=0-XyZ")]
    [InlineData("  https://drive.google.com/file/d/1AbC/view  ", "https://drive.usercontent.google.com/download?id=1AbC&export=download&confirm=t")]
    public void GoogleDriveShareLinksBecomeDirectDownloads(string pasted, string direct)
    {
        var link = CloudLinkSpec.Analyze(pasted, english: false);
        Assert.NotNull(link);
        Assert.False(link!.Blocking);
        Assert.Null(link.Problem);
        Assert.Equal(CloudProvider.GoogleDrive, link.Provider);
        Assert.Equal(direct, link.DirectUrl);
    }

    [Theory]
    [InlineData("https://www.dropbox.com/scl/fi/abc123/Gra_BLUFOR.ftak?rlkey=xyz&dl=0", "https://www.dropbox.com/scl/fi/abc123/Gra_BLUFOR.ftak?rlkey=xyz&dl=1")]
    [InlineData("https://www.dropbox.com/s/abc/x.ftak", "https://www.dropbox.com/s/abc/x.ftak?dl=1")]
    [InlineData("https://www.dropbox.com/s/abc/x.ftak?DL=0&e=2", "https://www.dropbox.com/s/abc/x.ftak?dl=1&e=2")]
    [InlineData("https://dl.dropboxusercontent.com/s/abc/x.ftak", "https://dl.dropboxusercontent.com/s/abc/x.ftak")]
    public void DropboxPreviewLinksDownloadTheFile(string pasted, string direct)
    {
        var link = CloudLinkSpec.Analyze(pasted, english: false);
        Assert.NotNull(link);
        Assert.False(link!.Blocking);
        Assert.Equal(CloudProvider.Dropbox, link.Provider);
        Assert.Equal(direct, link.DirectUrl);
    }

    [Theory]
    [InlineData("https://drive.google.com/drive/folders/1Xyz?usp=sharing", "folderu")]
    [InlineData("https://drive.google.com/drive/my-drive", "nie wskazuje pliku")]
    [InlineData("https://docs.google.com/document/d/abc/edit", "dokumentu Google")]
    [InlineData("https://www.dropbox.com/scl/fo/abc/xyz?rlkey=1", "folderu")]
    [InlineData("https://www.dropbox.com/sh/abc/xyz", "folderu")]
    [InlineData("https://www.dropbox.com/home/Gry", "udostępniania")]
    [InlineData("dropbox.com/s/abc/x.ftak", "https://")]
    [InlineData("ftp://example.org/x.ftak", "https://")]
    [InlineData("https://exa mple.org/x.ftak", "https://")]
    public void LinksThatCannotGiveTheFileBlockTheCode(string pasted, string hint)
    {
        var link = CloudLinkSpec.Analyze(pasted, english: false);
        Assert.NotNull(link);
        Assert.True(link!.Blocking);
        Assert.Contains(hint, link.Problem);
        Assert.NotNull(CloudLinkSpec.Analyze(pasted, english: true)!.Problem);
    }

    [Fact]
    public void RiskyLinksWarnButStillMakeACode()
    {
        var oneDrive = CloudLinkSpec.Analyze("https://1drv.ms/u/s!AbCdEf", english: false)!;
        Assert.False(oneDrive.Blocking);
        Assert.Equal(CloudProvider.OneDrive, oneDrive.Provider);
        Assert.Contains("Sprawdź link", oneDrive.Problem);
        Assert.Equal("https://1drv.ms/u/s!AbCdEf", oneDrive.DirectUrl);

        var sharePoint = CloudLinkSpec.Analyze("https://contoso.sharepoint.com/:u:/g/personal/jan/EAbc?e=123", english: false)!;
        Assert.False(sharePoint.Blocking);
        Assert.EndsWith("?e=123&download=1", sharePoint.DirectUrl);

        var plainHttp = CloudLinkSpec.Analyze("http://example.org/paczki/x.ftak", english: false)!;
        Assert.False(plainHttp.Blocking);
        Assert.Contains("http://", plainHttp.Problem);
        Assert.Equal("http://example.org/paczki/x.ftak", plainHttp.DirectUrl);

        var lan = CloudLinkSpec.Analyze("http://192.168.1.10:8000/x.ftak", english: false)!;
        Assert.False(lan.Blocking);
        Assert.Contains("sieci lokalnej", lan.Problem);
    }

    [Fact]
    public void OwnServerLinkIsUsedAsItIs()
    {
        var link = CloudLinkSpec.Analyze("https://example.org/paczki/Gra_BLUFOR.ftak", english: false)!;
        Assert.False(link.Blocking);
        Assert.Null(link.Problem);
        Assert.Equal(CloudProvider.Other, link.Provider);
        Assert.Equal("https://example.org/paczki/Gra_BLUFOR.ftak", link.DirectUrl);
        Assert.Null(CloudLinkSpec.Analyze("   ", english: false));
        Assert.Null(CloudLinkSpec.Analyze(null, english: false));
    }

    // ── „Sprawdź link” ──

    private static readonly byte[] ZipStart = { 0x50, 0x4B, 0x03, 0x04 };

    [Fact]
    public void LinkCheckExplainsWhatThePhoneWouldGet()
    {
        var notFound = CloudLinkCheckSpec.Describe(404, "text/html", null, null, null, english: false);
        Assert.Equal(LinkCheckLevel.Error, notFound.Level);
        Assert.Contains("404", notFound.Message);

        var page = CloudLinkCheckSpec.Describe(200, "text/html; charset=utf-8", Encoding.ASCII.GetBytes("<!DO"), null, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Error, page.Level);
        Assert.Contains("stronę WWW", page.Message);

        var disguisedPage = CloudLinkCheckSpec.Describe(200, "application/octet-stream", Encoding.ASCII.GetBytes("  <h"), null, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Error, disguisedPage.Level);

        var notPackage = CloudLinkCheckSpec.Describe(200, "application/octet-stream", Encoding.ASCII.GetBytes("{\"a\""), null, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Error, notPackage.Level);
        Assert.Contains("nie paczka", notPackage.Message);

        var same = CloudLinkCheckSpec.Describe(206, "application/octet-stream", ZipStart, 2048, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Ok, same.Level);
        Assert.Contains("2 KB", same.Message);

        var older = CloudLinkCheckSpec.Describe(200, "application/zip", ZipStart, 4096, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Warning, older.Level);
        Assert.Contains("4 KB", older.Message);
        Assert.Contains("Wgraj nową wersję", older.Message);

        var unknownSize = CloudLinkCheckSpec.Describe(200, null, ZipStart, null, 2048, english: false);
        Assert.Equal(LinkCheckLevel.Ok, unknownSize.Level);
        Assert.Equal(LinkCheckLevel.Ok, CloudLinkCheckSpec.Describe(200, null, ZipStart, 0, 2048, english: true).Level);
    }

    [Theory]
    [InlineData(512L, false, "512 B")]
    [InlineData(2048L, false, "2 KB")]
    [InlineData(12_897_485L, false, "12,3 MB")]
    [InlineData(12_897_485L, true, "12.3 MB")]
    [InlineData(3_221_225_472L, false, "3,00 GB")]
    public void SizesAreReadable(long bytes, bool english, string expected)
    {
        Assert.Equal(expected, CloudLinkCheckSpec.HumanBytes(bytes, english));
    }

    // ── Sieć Wi-Fi w kodzie ──

    [Fact]
    public void WifiNetworkFollowsThePhoneJoiner()
    {
        Assert.Null(WifiNetworkSpec.From("", "haslo1234", null));
        Assert.Null(WifiNetworkSpec.From(null, null, null));

        var open = WifiNetworkSpec.From(" FTH-Hotspot ", "", "wpa2")!;
        Assert.Equal("FTH-Hotspot", open.Ssid);
        Assert.Null(open.Password);
        Assert.Equal(WifiNetworkSpec.Open, open.Security);

        Assert.Equal(WifiNetworkSpec.Wpa3, WifiNetworkSpec.From("FTH", "tajnehaslo", "WPA3")!.Security);
        Assert.Equal(WifiNetworkSpec.Wpa2, WifiNetworkSpec.From("FTH", "tajnehaslo", "open")!.Security);
        Assert.Equal(WifiNetworkSpec.Wpa2, WifiNetworkSpec.From("FTH", "tajnehaslo", null)!.Security);
    }

    [Fact]
    public void WifiFieldsExplainMistakes()
    {
        Assert.Null(WifiNetworkSpec.Describe("", "", english: false));
        Assert.Null(WifiNetworkSpec.Describe("FTH-Hotspot", "dobrehaslo", english: false));
        Assert.Null(WifiNetworkSpec.Describe("FTH-Hotspot", "", english: false));
        Assert.Contains("nazwę sieci", WifiNetworkSpec.Describe("", "haslo1234", english: false));
        Assert.Contains("32 bajty", WifiNetworkSpec.Describe(new string('ż', 17), "", english: false));
        Assert.Contains("od 8 do 63", WifiNetworkSpec.Describe("FTH", "krotkie", english: false));
        Assert.Contains("od 8 do 63", WifiNetworkSpec.Describe("FTH", new string('a', 64), english: false));
    }

    // ── Treść kodu: format, który czyta telefon (QrParser) ──

    /// <summary>Tak jak telefon: Codec.parseQuery — klucze małymi literami, „+” jako spacja, potem %XX.</summary>
    private static Dictionary<string, string> PhoneQuery(string link)
    {
        var map = new Dictionary<string, string>();
        foreach (string part in link.Substring(link.IndexOf('?') + 1).Split('&'))
        {
            int eq = part.IndexOf('=');
            map[Uri.UnescapeDataString(part.Substring(0, eq).Replace('+', ' ')).ToLowerInvariant()] =
                Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
        }
        return map;
    }

    [Fact]
    public void ProvisionLinkCarriesAddressLabelAndNetwork()
    {
        const string url = "http://192.168.137.1:8766/deploy/" + FixedToken + ".ftak";
        string label = ProvisionLinkSpec.Label("Jesienna Gra", "NIEBIESCY");
        Assert.Equal("Jesienna Gra — NIEBIESCY", label);

        string link = ProvisionLinkSpec.Build(url, label, new WifiNetwork("FTH Hotspot", "tajne+haslo", "wpa2"));
        Assert.StartsWith("fieldtak://provision?packageUrl=http%3A%2F%2F192.168.137.1%3A8766%2Fdeploy%2F", link);
        Assert.DoesNotContain(" ", link);

        var q = PhoneQuery(link);
        Assert.Equal(url, q["packageurl"]);
        Assert.Equal("Jesienna Gra — NIEBIESCY", q["label"]);
        Assert.Equal("FTH Hotspot", q["wifissid"]);
        Assert.Equal("tajne+haslo", q["wifipass"]);
        Assert.Equal("wpa2", q["wifisec"]);
        Assert.False(q.ContainsKey("sha256"));
        Assert.False(q.ContainsKey("packagebytes"));
    }

    [Fact]
    public void CloudCodeHasNoWifiAndOpenNetworkHasNoPassword()
    {
        var cloud = PhoneQuery(ProvisionLinkSpec.Build("https://example.org/x.ftak", null, null));
        Assert.Equal("https://example.org/x.ftak", cloud["packageurl"]);
        Assert.Single(cloud);

        var open = PhoneQuery(ProvisionLinkSpec.Build("http://10.0.0.2:8766/deploy/a.ftak", "GRA", WifiNetworkSpec.From("Pole", "", null)));
        Assert.Equal("Pole", open["wifissid"]);
        Assert.Equal("open", open["wifisec"]);
        Assert.False(open.ContainsKey("wifipass"));

        Assert.Equal("NIEBIESCY", ProvisionLinkSpec.Label("", "NIEBIESCY"));
        Assert.Equal("Gra", ProvisionLinkSpec.Label("Gra", " "));
    }

    // ── Serwer Wi-Fi i plakat z kodem Wi-Fi ──

    [Fact]
    public void WifiAddressUsesTheProjectToken()
    {
        Assert.Equal("http://192.168.137.1:8766/deploy/" + FixedToken + ".ftak", WifiServerSpec.PackageUrl("192.168.137.1", 8766, FixedToken));
        Assert.Equal(8766, WifiServerSpec.PreferredPort);
    }

    [Fact]
    public void PosterAddressFallsBackToTheWindowsHotspot()
    {
        Assert.Equal("192.168.1.20", WifiServerSpec.PosterHost("192.168.1.20", hasNetworkName: false));
        Assert.Equal("192.168.137.1", WifiServerSpec.PosterHost(null, hasNetworkName: true));
        Assert.Equal("192.168.137.1", WifiServerSpec.PosterHost("  ", hasNetworkName: true));
        Assert.Null(WifiServerSpec.PosterHost(null, hasNetworkName: false));
    }

    [Fact]
    public void PosterNotesWarnAboutChangingAddressesAndPorts()
    {
        Assert.Empty(WifiServerSpec.PosterNotes("192.168.137.1", 8766, hasNetworkName: false, english: false));
        Assert.Empty(WifiServerSpec.PosterNotes("192.168.1.20", 8766, hasNetworkName: true, english: false));

        var address = WifiServerSpec.PosterNotes("192.168.1.20", 8766, hasNetworkName: false, english: false);
        Assert.Single(address);
        Assert.Contains("192.168.1.20", address[0]);

        var port = WifiServerSpec.PosterNotes("192.168.137.1", 8767, hasNetworkName: true, english: false);
        Assert.Single(port);
        Assert.Contains("8767", port[0]);
        Assert.Contains("8766", port[0]);
    }

    // ── Teksty plakatu ──

    [Fact]
    public void PosterStepsMatchWhereThePackageComesFrom()
    {
        var none = PosterTextSpec.Steps(PosterQrModeSpec.None, radioTableShown: true, wifiName: null, english: false);
        Assert.Equal(3, none.Count);
        Assert.Contains("od organizatora", none[0]);
        Assert.DoesNotContain("powyżej", none[0]);
        Assert.Contains("tabeli", none[2]);

        var cloud = PosterTextSpec.Steps(PosterQrModeSpec.Cloud, radioTableShown: false, wifiName: null, english: false);
        Assert.Contains("internet", cloud[0]);
        Assert.DoesNotContain("tabeli", cloud[2]);
        Assert.Contains("SOS", cloud[2]);

        Assert.Contains("„FTH-Hotspot”", PosterTextSpec.Steps(PosterQrModeSpec.Wifi, true, "FTH-Hotspot", english: false)[0]);
        Assert.Contains("Połącz telefon", PosterTextSpec.Steps(PosterQrModeSpec.Wifi, true, null, english: false)[0]);
        Assert.All(PosterTextSpec.Steps(PosterQrModeSpec.Wifi, true, "FTH", english: true), line => Assert.DoesNotContain("ą", line));
    }

    [Fact]
    public void QrCaptionSaysHowTheCodeWorks()
    {
        Assert.Null(PosterTextSpec.QrCaption(PosterQrModeSpec.None, CloudProvider.Other, null, english: false));
        Assert.Contains("(Dysk Google)", PosterTextSpec.QrCaption(PosterQrModeSpec.Cloud, CloudProvider.GoogleDrive, null, english: false));
        Assert.DoesNotContain("(", PosterTextSpec.QrCaption(PosterQrModeSpec.Cloud, CloudProvider.Other, null, english: false));

        string wifi = PosterTextSpec.QrCaption(PosterQrModeSpec.Wifi, CloudProvider.Other, new WifiNetwork("FTH", "haslo1234", "wpa2"), english: false)!;
        Assert.Contains("Wi-Fi: FTH", wifi);
        Assert.Contains("hasło: haslo1234", wifi);
        Assert.Contains("sieć Wi-Fi organizatora", PosterTextSpec.QrCaption(PosterQrModeSpec.Wifi, CloudProvider.Other, null, english: false));
    }

    // ── Serwer: nazwa pliku w nagłówku, paczki sprzed ponownego uruchomienia, tokeny z projektu ──

    [Theory]
    [InlineData("Jesienna_Gra_ŻÓŁTA.ftak", "Jesienna_Gra_ZOLTA.ftak")]
    [InlineData("zażółć gęślą jaźń.ftak", "zazolc gesla jazn.ftak")]
    [InlineData("Gra \"X\".ftak", "Gra _X_.ftak")]
    [InlineData("", "paczka.ftak")]
    [InlineData(null, "paczka.ftak")]
    public void DownloadFileNameIsPlainAscii(string? name, string expected)
    {
        Assert.Equal(expected, AsciiText.FileName(name));
    }

    [Fact]
    public void LatestBuiltPackageIsFoundAfterRestart()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fth-stage2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string older = Path.Combine(dir, "Gra_BLUFOR_stara.ftak");
            string newer = Path.Combine(dir, "Gra_BLUFOR.ftak");
            File.WriteAllText(older, "a");
            File.WriteAllText(newer, "b");
            File.WriteAllText(Path.Combine(dir, "Plakat_A4_Gra_BLUFOR.png"), "c");
            File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(newer, DateTime.UtcNow.AddMinutes(-1));

            Assert.Equal(newer, PackageFiles.FindLatest(dir));
            Assert.Null(PackageFiles.FindLatest(Path.Combine(dir, "brak")));
            Assert.Null(PackageFiles.FindLatest(null));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ProjectTokensReplaceEarlierOnes()
    {
        var tokens = new LanShareTokens();
        string other = LanShareTokens.NewToken();
        tokens.ReplaceAll(new[]
        {
            ("BLUFOR", FixedToken),
            ("OPFOR", other),
            ("ZIELONI", "zly-token"),
            ("", LanShareTokens.NewToken()),
            ("blufor", LanShareTokens.NewToken()),
            ("CZERWONI", FixedToken)
        });

        Assert.True(tokens.TryResolve(FixedToken, out string blue));
        Assert.Equal("BLUFOR", blue);
        Assert.True(tokens.TryResolve(other, out string red));
        Assert.Equal("OPFOR", red);
        Assert.Equal(FixedToken, tokens.TokenFor("blufor"));
        Assert.NotEqual(FixedToken, tokens.TokenFor("CZERWONI"));

        tokens.ReplaceAll(new[] { ("OPFOR", other) });
        Assert.False(tokens.TryResolve(FixedToken, out _));
        Assert.True(tokens.TryResolve(other, out _));

        tokens.ReplaceAll(null);
        Assert.False(tokens.TryResolve(other, out _));
    }

    [Fact]
    public void TokenShapeIsChecked()
    {
        Assert.True(LanShareTokens.IsWellFormed(FixedToken));
        Assert.True(LanShareTokens.IsWellFormed(LanShareTokens.NewToken()));
        Assert.False(LanShareTokens.IsWellFormed(FixedToken.ToUpperInvariant()));
        Assert.False(LanShareTokens.IsWellFormed(FixedToken.Substring(1)));
        Assert.False(LanShareTokens.IsWellFormed("BLUFOR"));
        Assert.False(LanShareTokens.IsWellFormed(null));
    }
}
