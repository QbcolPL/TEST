using System;
using System.IO;
using System.Linq;
using System.Text;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Moduł OPORD, etap 2: rozkaz strony przez Wi-Fi na serwerze paczek (:8766), pod adresem z tokenem strony — bez
/// osobnego serwera :8769, który wydawał rozkaz każdej strony po jej nazwie każdemu w tej samej sieci.
/// </summary>
[Collection("OPORD")]
public class OpordStage2Tests
{
    private const string Token = "0123456789abcdef0123456789abcdef";
    private const string OtherToken = "fedcba9876543210fedcba9876543210";

    // ── Adres rozkazu ──

    [Fact]
    public void OrderAddressUsesTheSideTokenOnThePackageServer()
    {
        Assert.Equal("http://192.168.137.1:8766/opord/" + Token + ".html", WifiServerSpec.OpordUrl("192.168.137.1", 8766, Token));
        Assert.Equal("http://10.0.0.5:8767/opord/" + Token + ".json", WifiServerSpec.OpordUrl("10.0.0.5", 8767, Token, json: true));
        // Ten sam token co adres paczki strony.
        Assert.Equal(WifiServerSpec.PackageUrl("10.0.0.5", 8766, Token).Replace("/deploy/", "/opord/").Replace(".ftak", ".html"),
            WifiServerSpec.OpordUrl("10.0.0.5", 8766, Token));
    }

    [Theory]
    [InlineData("/opord/0123456789abcdef0123456789abcdef.html", false)]
    [InlineData("/opord/0123456789abcdef0123456789abcdef.json", true)]
    [InlineData("/OPORD/0123456789abcdef0123456789abcdef.JSON", true)]
    public void OrderRequestsWithTheSideTokenAreRecognised(string path, bool json)
    {
        var request = WifiServerSpec.OpordRequest(path);
        Assert.NotNull(request);
        Assert.Equal(Token, request!.Value.Token);
        Assert.Equal(json, request.Value.Json);
    }

    [Theory]
    [InlineData("/opord/BLUFOR.html")]
    [InlineData("/opord/blufor.json")]
    [InlineData("/opord/0123456789ABCDEF0123456789ABCDEF.html")]
    [InlineData("/opord/0123456789abcdef0123456789abcde.html")]
    [InlineData("/opord/0123456789abcdef0123456789abcdef.ftak")]
    [InlineData("/opord/0123456789abcdef0123456789abcdef")]
    [InlineData("/opord/../0123456789abcdef0123456789abcdef.html")]
    [InlineData("/opord/x/0123456789abcdef0123456789abcdef.html")]
    [InlineData("/deploy/0123456789abcdef0123456789abcdef.ftak")]
    [InlineData("/opord/.html")]
    [InlineData("")]
    [InlineData(null)]
    public void OldNameAddressesAndOtherPathsAreNotOrders(string? path)
    {
        Assert.Null(WifiServerSpec.OpordRequest(path));
    }

    // ── Kod QR ──

    [Fact]
    public void WithTheHandOutNetworkTheCodeJoinsThePhoneToTheNetwork()
    {
        var network = WifiNetworkSpec.From("FTH-HOTSPOT", "tajnehaslo", WifiNetworkSpec.Wpa2);
        string code = WifiServerSpec.OpordCode("192.168.137.1", 8766, Token, "Manewry — Rozkaz BLUFOR", network);
        Assert.StartsWith("fieldtak://provision?packageUrl=" + Uri.EscapeDataString("http://192.168.137.1:8766/opord/" + Token + ".json"), code);
        Assert.Contains("&label=" + Uri.EscapeDataString("Manewry — Rozkaz BLUFOR"), code);
        Assert.Contains("&wifiSsid=FTH-HOTSPOT", code);
        Assert.Contains("&wifiPass=tajnehaslo", code);
        Assert.Contains("&wifiSec=wpa2", code);
    }

    [Fact]
    public void WithoutANetworkTheCodeIsThePlainOrderPage()
    {
        Assert.Equal("http://192.168.1.20:8766/opord/" + Token + ".html",
            WifiServerSpec.OpordCode("192.168.1.20", 8766, Token, "Rozkaz BLUFOR", null));
        Assert.Equal("http://192.168.1.20:8766/opord/" + Token + ".html",
            WifiServerSpec.OpordCode("192.168.1.20", 8766, Token, "Rozkaz BLUFOR", WifiNetworkSpec.From("", "haslo", WifiNetworkSpec.Wpa2)));
    }

    // ── Strona z tokenu ──

    [Fact]
    public void TheOrderGoesOnlyToTheSideWithThisToken()
    {
        var sides = TacticalConfigPanel.GetInternalFactionsList();
        Assert.True(sides.Count >= 2);
        var blue = sides[0];
        var red = sides[1];
        string blueToken = blue.LanToken, redToken = red.LanToken, blueName = blue.Name;
        try
        {
            blue.LanToken = Token;
            red.LanToken = OtherToken;
            Assert.Same(blue, OpordWifi.SideForToken(Token));
            Assert.Same(red, OpordWifi.SideForToken(OtherToken));

            // Nazwa strony nie jest adresem rozkazu; nieznany albo źle zapisany token — żadna strona.
            Assert.Null(OpordWifi.SideForToken(blue.Name));
            Assert.Null(OpordWifi.SideForToken(Token.ToUpperInvariant()));
            Assert.Null(OpordWifi.SideForToken("ffffffffffffffffffffffffffffffff"));
            Assert.Null(OpordWifi.SideForToken(""));
            Assert.Null(OpordWifi.SideForToken(null));

            // Po zmianie nazwy strony kod dalej działa — szukanie jest po tokenie.
            blue.Name = blueName + "-NOWA";
            Assert.Same(blue, OpordWifi.SideForToken(Token));
            blue.Name = blueName;

            // Ten sam token u dwóch stron (np. po ręcznej edycji projektu) nie daje rozkazu żadnej z nich.
            red.LanToken = Token;
            Assert.Null(OpordWifi.SideForToken(Token));
        }
        finally
        {
            blue.LanToken = blueToken;
            red.LanToken = redToken;
            blue.Name = blueName;
        }
    }

    [Fact]
    public void UnknownTokenGivesNoOrder()
    {
        Assert.Null(OpordWifi.Payload(null, "ffffffffffffffffffffffffffffffff", asJson: true));
        Assert.Equal(0, OpordWifi.DownloadCount("TEST-NIKT"));
    }

    // ── Odpowiedź serwera ──

    [Fact]
    public void OrderResponsesAreNotCachedAndLoadNothingFromOtherServers()
    {
        using var stream = new MemoryStream();
        byte[] body = Encoding.UTF8.GetBytes("{\"Days\":[]}");
        LanHttp.WriteOrderResponse(stream, "application/json; charset=utf-8", body);
        string text = Encoding.UTF8.GetString(stream.ToArray());
        int split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        Assert.True(split > 0);
        string head = text.Substring(0, split);
        Assert.StartsWith("HTTP/1.1 200 OK\r\n", head);
        Assert.Contains("Content-Type: application/json; charset=utf-8", head);
        Assert.Contains("Content-Length: " + body.Length, head);
        Assert.Contains("Cache-Control: no-store", head);
        Assert.Contains("Referrer-Policy: no-referrer", head);
        Assert.Contains("X-Content-Type-Options: nosniff", head);
        Assert.Contains("Content-Security-Policy: " + LanHttp.OrderContentSecurityPolicy, head);
        Assert.Equal("{\"Days\":[]}", text.Substring(split + 4));
    }

    [Fact]
    public void TheOrderPageWorksUnderItsContentPolicy()
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-WIFI" };
        var day = new OpordDayPlanModel { MissionWho = "Drużyna TEST-WIFI", DateIso = "2026-11-30" };
        OpordBuilderManager.ApplyNewDayDefaults(day);
        model.Days.Add(day);
        string html = OpordExport.Html("TEST-WIFI", model).ToLowerInvariant();

        // Nic z innych serwerów: bez skryptów i arkuszy z adresu, obrazy tylko z treści (data:).
        Assert.DoesNotContain("<script src", html);
        Assert.DoesNotContain("<link", html);
        Assert.DoesNotContain("@import", html);
        Assert.DoesNotContain("src='http", html);
        Assert.DoesNotContain("src=\"http", html);
        // Jedyny skrypt — przycisk „Drukuj” — mieści się w script-src 'unsafe-inline'.
        Assert.Contains("onclick='window.print()'", html);
        Assert.Contains("script-src 'unsafe-inline'", LanHttp.OrderContentSecurityPolicy);
        Assert.Contains("img-src data:", LanHttp.OrderContentSecurityPolicy);
    }

    // ── Kod: jeden serwer, rozkaz z tokenem ──

    [Fact]
    public void TheSeparateOrderServerIsGone()
    {
        foreach (string file in Directory.EnumerateFiles(BuilderPath("Services"), "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);
            foreach (string gone in new[] { "EnsureOpordLanServerStarted", "BuildOpordLanPayloadOnUiThread", "HandleOpordLanHttpClient", "ResolveOpordLanFaction", "8769, 8770" })
                Assert.False(code.Contains(gone, StringComparison.Ordinal), gone + " w " + Path.GetFileName(file));
        }
        // Rozkazy w pamięci (od etapu 3 osobny plik) nie mają własnego serwera.
        string manager = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordBuilderManager.cs")));
        Assert.DoesNotContain("TcpListener", manager);
    }

    [Fact]
    public void ThePackageServerGivesTheOrderOnlyForTheSideToken()
    {
        string server = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderUiSimplifier.cs")));
        int start = server.IndexOf("if (path.StartsWith(\"/opord/\"", StringComparison.Ordinal);
        Assert.True(start > 0);
        int end = server.IndexOf("string? targetFile = null;", start, StringComparison.Ordinal);
        Assert.True(end > start);
        string block = server.Substring(start, end - start);
        Assert.Contains("WifiServerSpec.OpordRequest(path)", block);
        Assert.Contains("OpordWifi.Payload(", block);
        Assert.Contains("LanHttp.WriteOrderResponse(", block);
        // Rozkaz idzie także do strony bez zbudowanej paczki — ekran rozkazu udostępnia go przed budowaniem paczek.
        Assert.DoesNotContain("ServedFtakPathsByFaction", block);

        string share = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordView.Share.cs")));
        Assert.Contains("TacticalConfigPanel.EnsureLanToken(", share);
        Assert.Contains("CleanFactionPackageEngine.EnsurePcFtakHttpServerStarted()", share);
        Assert.Contains("WifiServerSpec.OpordCode(", share);
        Assert.DoesNotContain("Uri.EscapeDataString(", share);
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
