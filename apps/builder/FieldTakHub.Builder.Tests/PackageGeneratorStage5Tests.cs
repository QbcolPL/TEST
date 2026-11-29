using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Generator paczek .ftak, etap 5: ekran w kolorach i kształtach pozostałych modułów (1. Wydarzenie, 2. Strony konfliktu,
/// 3. Pliki wspólne, „Gotowość”, „Paczki stron”) i rozpoznawanie nieaktualnych paczek po skrócie wejścia w config.json.
/// </summary>
public class PackageGeneratorStage5Tests
{
    private static readonly DateTime Now = new DateTime(2026, 11, 29, 12, 0, 0);
    private static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL");

    // ── Skrót wejścia paczki (buildInputSha256) ──

    private static JsonObject Side(string name = "BLUFOR") => new JsonObject
    {
        ["Name"] = name,
        ["ColorHex"] = "#2684FF",
        ["ChannelName"] = "BLUE",
        ["Psk"] = "klucz",
        ["HopLimit"] = 3,
        ["LanToken"] = "abc",
        ["PosterShowTable"] = true
    };

    [Fact]
    public void SettingsTextHasEventValidityAndOnlyWhatGoesIntoThePackage()
    {
        string text = PackageInputSpec.SettingsText(Side(), " Gra ", 24);

        Assert.StartsWith("event=Gra\nvalidity=24\n", text);
        Assert.Contains("Name=\"BLUFOR\"\n", text);
        Assert.Contains("HopLimit=3\n", text);
        Assert.Contains("OtsHost=null\n", text);
        foreach (string key in PackageInputSpec.SideKeys) Assert.Contains(key + "=", text);
        // Token adresu Wi-Fi i ustawienia plakatu nie zmieniają paczki.
        Assert.DoesNotContain("LanToken", text);
        Assert.DoesNotContain("Poster", text);
    }

    [Fact]
    public void OnlySettingsThatReachThePhoneChangeTheSettingsText()
    {
        var a = Side();
        var b = Side();
        b["LanToken"] = "inny";
        b["PosterShowTable"] = false;
        Assert.Equal(PackageInputSpec.SettingsText(a, "Gra", 0), PackageInputSpec.SettingsText(b, "Gra", 0));

        b["Psk"] = "inny klucz";
        Assert.NotEqual(PackageInputSpec.SettingsText(a, "Gra", 0), PackageInputSpec.SettingsText(b, "Gra", 0));
        Assert.NotEqual(PackageInputSpec.SettingsText(a, "Gra", 0), PackageInputSpec.SettingsText(a, "Gra 2", 0));
        Assert.NotEqual(PackageInputSpec.SettingsText(a, "Gra", 0), PackageInputSpec.SettingsText(a, "Gra", 24));
    }

    [Fact]
    public void FingerprintIgnoresFileOrderAndSlashesButNotContent()
    {
        var files = new[]
        {
            new SourceFileEntry("maps/teren.mbtiles", 100, "sha256:aa"),
            new SourceFileEntry("ATAK\\atak-civ.apk", 200, "size:200|time:1"),
        };
        string settings = PackageInputSpec.SettingsText(Side(), "Gra", 0);
        string one = PackageInputSpec.Fingerprint(settings, "-", files);

        Assert.Matches("^[0-9a-f]{64}$", one);
        Assert.Equal(one, PackageInputSpec.Fingerprint(settings, "-", Enumerable.Reverse(files)));
        Assert.Equal(one, PackageInputSpec.Fingerprint(settings, "-", new[] { files[0], new SourceFileEntry("ATAK/atak-civ.apk", 200, "size:200|time:1") }));

        Assert.NotEqual(one, PackageInputSpec.Fingerprint(settings, "-", new[] { files[0] with { Stamp = "sha256:bb" }, files[1] }));
        Assert.NotEqual(one, PackageInputSpec.Fingerprint(settings, "sha256:rozkaz", files));
        Assert.NotEqual(one, PackageInputSpec.Fingerprint(settings + "x", "-", files));
        Assert.NotEqual(one, PackageInputSpec.Fingerprint(settings, "-", files.Take(1)));
    }

    [Theory]
    [InlineData("maps/teren.mbtiles", true)]
    [InlineData("ATAK/atak-civ.apk", true)]
    [InlineData("datapackage/wspolne.kmz", true)]
    [InlineData("factions/blufor/strefa.kml", true)]
    [InlineData("factions\\BLUFOR\\plan.gpx", true)]
    [InlineData("factions/opfor/strefa.kml", false)]
    [InlineData("notatki.pdf", false)]
    [InlineData("opord_blufor.json", false)]
    public void PackageTakesTheSameFilesAsThePackageWriter(string path, bool expected)
    {
        Assert.Equal(expected, PackageInputSpec.Includes(path, "blufor", sideHasOwnVectors: false));
    }

    [Fact]
    public void FactionWithOwnVectorsSkipsSharedKmzAndGpxOutsideMapsAndDatapackage()
    {
        var files = new[]
        {
            new SourceFileEntry("factions/blufor/plan.gpx", 1),
            new SourceFileEntry("wspolne.kmz", 1),
            new SourceFileEntry("maps/teren.kmz", 1),
            new SourceFileEntry("datapackage/punkty.gpx", 1),
            new SourceFileEntry("strefa.kml", 1),
            new SourceFileEntry("factions/opfor/plan.gpx", 1),
        };

        Assert.Equal(new[] { "factions/blufor/plan.gpx", "maps/teren.kmz", "datapackage/punkty.gpx", "strefa.kml" },
            PackageInputSpec.FilesForSide(files, "BLUFOR").Select(f => f.RelativePath).ToArray());
        Assert.Equal(new[] { "wspolne.kmz", "maps/teren.kmz", "datapackage/punkty.gpx", "strefa.kml" },
            PackageInputSpec.FilesForSide(files, "orga").Select(f => f.RelativePath).ToArray());
    }

    // ── Karta „Paczki stron” ──

    private static SideInput Input(string name, string? fingerprint) => new SideInput(name, "#2684FF", name.ToUpperInvariant(), fingerprint);

    private static BuiltPackageEntry Package(string folder, string? input, DateTime? written = null, DateTime? expires = null, bool signed = true) =>
        new BuiltPackageEntry(@"C:\gra\out\" + folder + @"\Gra_" + folder + ".ftak", 2 * 1024 * 1024, written ?? Now.AddMinutes(-30), input, signed, expires);

    [Fact]
    public void EveryFactionShowsTheStateOfItsPackage()
    {
        var sides = new[] { Input("BLUFOR", "aaa"), Input("OPFOR", "bbb"), Input("ORGA", "ccc"), Input("ZIELONI", "ddd"), Input("ŻÓŁCI", "eee") };
        var packages = new[]
        {
            Package("BLUFOR", "AAA"),
            Package("OPFOR", "stary"),
            Package("ORGA", null),
            Package("ZIELONI", "ddd", expires: Now.AddHours(-1)),
        };

        var rows = SidePackagesSpec.Describe(sides, packages, Now, english: false, Pl);

        Assert.Equal(new[] { "Current", "Changed", "Unknown", "Expired", "NotBuilt" }, rows.Select(r => r.State.ToString()).ToArray());
        Assert.Equal("aktualna", rows[0].StateText);
        Assert.Equal(StatusLevel.Ok, rows[0].Level);
        Assert.Equal("dziś 11:30", rows[0].When);
        Assert.Equal("2 MB", rows[0].Size);
        Assert.True(rows[0].Signed);
        Assert.Equal("nieaktualna — zmiany po budowaniu", rows[1].StateText);
        Assert.Equal(StatusLevel.Warning, rows[1].Level);
        Assert.Equal("zbuduj ponownie — ze starszej wersji Buildera", rows[2].StateText);
        // Wygasłej paczki telefon już nie przyjmie — nawet gdy ustawienia się nie zmieniły.
        Assert.Equal("wygasła — zbuduj ją ponownie", rows[3].StateText);
        Assert.Equal(StatusLevel.Warning, rows[3].Level);
        Assert.Equal("nie zbudowana", rows[4].StateText);
        Assert.Null(rows[4].PackagePath);
        Assert.True(SidePackagesSpec.NeedsRebuild(SidePackageState.Expired));
        Assert.False(SidePackagesSpec.NeedsRebuild(SidePackageState.NotBuilt));
    }

    [Fact]
    public void TheNewestPackageOfTheFactionCountsAndItsExpiryIsShown()
    {
        var rows = SidePackagesSpec.Describe(
            new[] { Input("BLUFOR", "nowy") },
            new[]
            {
                Package("blufor", "stary", written: Now.AddDays(-2)),
                Package("BLUFOR", "nowy", written: Now.AddMinutes(-5), expires: Now.Date.AddDays(1).AddHours(9.5))
            },
            Now, english: false, Pl);

        Assert.Equal(SidePackageState.Current, rows[0].State);
        Assert.Equal("ważna do jutra 09:30", rows[0].Expiry);
    }

    [Fact]
    public void ExpiryTextNamesTodayTomorrowOrTheDate()
    {
        Assert.Equal("ważna do 18:00", SidePackagesSpec.ExpiryText(Now.Date.AddHours(18), Now, false));
        Assert.Equal("valid until tomorrow 07:15", SidePackagesSpec.ExpiryText(Now.Date.AddDays(1).AddHours(7.25), Now, true));
        Assert.Equal("ważna do 03.12.2026 10:00", SidePackagesSpec.ExpiryText(new DateTime(2026, 12, 3, 10, 0, 0), Now, false));
    }

    // ── Nagłówek i karta „Gotowość” ──

    private static SidePackageRow Row(SidePackageState state) =>
        new SidePackageRow("S", "#FFFFFF", state, state == SidePackageState.Current ? StatusLevel.Ok : StatusLevel.Warning, "", "", "", true, null);

    private static readonly PackageStatus Ready = new PackageStatus(StatusLevel.Ok, "Gotowe do zbudowania", "", Array.Empty<PackageStatusRow>());

    [Fact]
    public void HeaderBadgeShowsTheMostImportantThing()
    {
        var blocked = new PackageStatus(StatusLevel.Warning, "Popraw przed budowaniem", "x", Array.Empty<PackageStatusRow>());
        Assert.Equal((StatusLevel.Warning, "! Popraw przed budowaniem"), PackageScreenSpec.HeaderBadge(blocked, new[] { Row(SidePackageState.Current) }, false));

        Assert.Equal((StatusLevel.Ok, "✓ Paczki aktualne"), PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.Current), Row(SidePackageState.Current) }, false));
        Assert.Equal((StatusLevel.Ok, "✓ Package up to date"), PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.Current) }, true));
        Assert.Equal((StatusLevel.Warning, "! Nieaktualne: 2 z 3"),
            PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.Current), Row(SidePackageState.Changed), Row(SidePackageState.Expired) }, false));
        Assert.Equal((StatusLevel.Warning, "! Paczka nieaktualna"), PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.Unknown) }, false));
        Assert.Equal((StatusLevel.Info, "Paczki jeszcze nie zbudowane"),
            PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.NotBuilt), Row(SidePackageState.NotBuilt) }, false));
        Assert.Equal((StatusLevel.Info, "Zbudowane: 1 z 2"), PackageScreenSpec.HeaderBadge(Ready, new[] { Row(SidePackageState.Current), Row(SidePackageState.NotBuilt) }, false));
        Assert.Equal((StatusLevel.Info, ""), PackageScreenSpec.HeaderBadge(Ready, Array.Empty<SidePackageRow>(), false));
    }

    [Fact]
    public void ReadinessCardSumsUpSharedFilesInOneRow()
    {
        var files = new[]
        {
            new SourceFileEntry("ATAK/atak-civ.apk", 1000),
            new SourceFileEntry("maps/teren.mbtiles", 5000),
            new SourceFileEntry("notatki.pdf", 10)
        };
        var status = PackageStatusSpec.Build(files, new[] { new FactionStatusEntry("BLUFOR", "") }, english: false, Pl);
        var rows = PackageScreenSpec.ReadinessRows(status, english: false);

        Assert.Equal(new[] { "Strony konfliktu", "Pliki wspólne", "Serwer TAK", "Pominięte pliki" }, rows.Select(r => r.Label).ToArray());
        Assert.Equal(status.FilesSummary, rows[1].Value);
        Assert.Equal("ATAK, mapa offline", rows[1].Value);
        Assert.Equal(StatusLevel.Ok, rows[1].Level);
        Assert.Contains("ATAK (APK): atak-civ.apk", rows[1].Detail);

        // Sekcja „3. Pliki wspólne”: wiersze plików i pominięte pliki.
        Assert.Equal(new[] { "ATAK (APK)", "Meshtastic (APK)", "Pluginy ATAK", "Mapy offline", "Nakładki i trasy", "Pominięte pliki" },
            status.Rows.Where(r => r.Kind != StatusRowKind.Side).Select(r => r.Label).ToArray());
    }

    [Fact]
    public void BuildResultLineSaysWhatWasBuiltAndWithWhichKey()
    {
        Assert.Equal("✓ Zbudowano paczkę BLUFOR: out\\BLUFOR\\Gra_BLUFOR.ftak · podpisana kluczem ab12 cd34 ef56 7890",
            BuildResultSpec.Message(1, "BLUFOR", "out\\BLUFOR\\Gra_BLUFOR.ftak", "AB12CD34EF567890ffff", english: false));
        Assert.Equal("✓ Zbudowano 2 paczki w folderze out\\ · podpisane kluczem ab12 cd34 ef56 7890",
            BuildResultSpec.Message(2, "OPFOR", "out\\OPFOR\\a.ftak", "ab12cd34ef567890", english: false));
        Assert.Equal("✓ Zbudowano 5 paczek w folderze out\\ · BEZ PODPISU", BuildResultSpec.Message(5, "X", "", null, english: false));
        Assert.Equal("✓ Built 2 packages in the out\\ folder · UNSIGNED", BuildResultSpec.Message(2, "X", "", "", english: true));
        Assert.Equal("✓ Built the BLUFOR package: out\\BLUFOR\\a.ftak · signed with key ab12 cd34 ef56 7890",
            BuildResultSpec.Message(1, "BLUFOR", "out\\BLUFOR\\a.ftak", "ab12cd34ef567890", english: true));
    }

    [Fact]
    public void SigningRowTexts()
    {
        Assert.Equal(StatusLevel.Ok, PackageSignatureSpec.RowLevel(true, null));
        Assert.Equal(StatusLevel.Info, PackageSignatureSpec.RowLevel(false, null));
        Assert.Equal(StatusLevel.Warning, PackageSignatureSpec.RowLevel(true, "DPAPI"));
        Assert.Equal("ab12 cd34 ef56 7890", PackageSignatureSpec.RowValue("AB12CD34EF567890aaaa", true, null, false));
        Assert.Equal("powstanie przy budowaniu", PackageSignatureSpec.RowValue(null, false, null, false));
        Assert.Equal("key cannot be read", PackageSignatureSpec.RowValue(null, true, "DPAPI", true));
        Assert.Contains("Wczytaj kopię klucza", PackageSignatureSpec.RowHint(true, "DPAPI", false));
        Assert.Contains("zapisz jego kopię", PackageSignatureSpec.RowHint(false, null, false));
    }

    // ── Karty stron ──

    [Fact]
    public void CollapsedCardSummary()
    {
        Assert.Equal("OPFOR-MESH · bez serwera TAK · bez kanałów głosowych", FactionCardSpec.Summary("OPFOR-MESH", "", "", 0, false));
        Assert.Equal("kanał z linku · tak.example.org:8089 · 2 kanały głosowe",
            FactionCardSpec.Summary("X", "https://meshtastic.org/e/#CgMSAQE", "tak.example.org:8089", 2, false));
        Assert.Equal("no channel name · no TAK server · 1 voice channel", FactionCardSpec.Summary(" ", null, null, 1, true));
        Assert.EndsWith("5 kanałów głosowych", FactionCardSpec.Summary("A", "", "", 5, false));
    }

    [Fact]
    public void RadioAndVoiceSummaries()
    {
        Assert.Equal("EU 868 · Short fast · 3 skoki", FactionCardSpec.RadioSummary("EU_868", "SHORT_FAST", 3, false));
        Assert.Equal("EU 868 · Long fast · 7 hops", FactionCardSpec.RadioSummary("eu_868", "LONG_FAST", 12, true));
        Assert.Equal("Short fast", FactionCardSpec.PresetText(null));

        Assert.Equal("Dowodzenie (CH 1), Ratunkowy (446.093)", FactionCardSpec.VoiceSummary(
            new (string?, string?)[] { ("Dowodzenie", "CH 1 (446.00625)"), ("Ratunkowy", "446.093"), ("", "") }, false));
        Assert.Equal("A, B, C +2", FactionCardSpec.VoiceSummary(
            new (string?, string?)[] { ("A", ""), ("B", ""), ("C", ""), ("D", ""), ("E", "") }, false));
        Assert.Equal("brak", FactionCardSpec.VoiceSummary(null, false));
        Assert.Equal("none", FactionCardSpec.VoiceSummary(Array.Empty<(string?, string?)>(), true));
    }

    [Fact]
    public void KeyBadgeTellsWhetherTheChannelIsPrivate()
    {
        string aes256 = Convert.ToBase64String(new byte[32]);
        Assert.Equal((StatusLevel.Ok, "klucz prywatny"), FactionCardSpec.KeyBadge(aes256, "", false));
        Assert.Equal((StatusLevel.Warning, "klucz publiczny"), FactionCardSpec.KeyBadge("AQ==", "", false));
        Assert.Equal((StatusLevel.Warning, "brak klucza"), FactionCardSpec.KeyBadge("", null, false));
        Assert.Equal((StatusLevel.Warning, "invalid key"), FactionCardSpec.KeyBadge("%%%", null, true));
        Assert.Equal((StatusLevel.Ok, "kanał z linku"), FactionCardSpec.KeyBadge("", "https://meshtastic.org/e/#CgMSAQE", false));
    }

    [Fact]
    public void FactionFilesAreCountedFromItsOwnFolder()
    {
        // Etap 6: wiersz „Pliki strony” liczy wszystko z factions\<strona>\, co paczka zabiera (nie tylko nakładki).
        var files = new[]
        {
            new SourceFileEntry("factions/blufor/a.kml", 1),
            new SourceFileEntry("factions\\BLUFOR\\b.GPX", 1),
            new SourceFileEntry("factions/blufor/c.mbtiles", 1),
            new SourceFileEntry("factions/blufor/notatki.txt", 1),
            new SourceFileEntry("factions/opfor/d.kmz", 1),
            new SourceFileEntry("e.kmz", 1)
        };
        Assert.Equal(3, FactionCardSpec.CountOwnFiles(files, "BLUFOR"));
        Assert.Equal("2 pliki", FactionCardSpec.OwnFilesText(2, false));
        Assert.Equal("brak", FactionCardSpec.OwnFilesText(0, false));
        Assert.Equal("1 file", FactionCardSpec.OwnFilesText(1, true));
    }

    // ── 1. Wydarzenie: ważność paczek ──

    [Theory]
    [InlineData("0", "Unlimited")]
    [InlineData("24", "Hours24")]
    [InlineData("48h", "Hours48")]
    [InlineData("72", "Custom")]
    [InlineData("abc", "Custom")]
    [InlineData("", "Custom")]
    public void ValidityButtonsFollowTheHoursField(string text, string expected)
    {
        Assert.Equal(expected, ValidityChoiceSpec.FromText(text).ToString());
    }

    [Fact]
    public void BuildButtonAndCaption()
    {
        Assert.Equal("⚡ Zbuduj paczkę", ValidityChoiceSpec.BuildButtonText(1, false));
        Assert.Equal("⚡ Zbuduj paczki (3)", ValidityChoiceSpec.BuildButtonText(3, false));
        Assert.Equal("⚡ Build all packages (2)", ValidityChoiceSpec.BuildButtonText(2, true));
        Assert.Equal("bez limitu ważności · zapis do folderu out", ValidityChoiceSpec.BuildCaption(0, false));
        Assert.Equal("ważne 24 h od zbudowania · zapis do folderu out", ValidityChoiceSpec.BuildCaption(24, false));
        Assert.Equal("valid 48 h after building · saved to the out folder", ValidityChoiceSpec.BuildCaption(48, true));
    }

    // ── Odczyt z dysku: znaczniki treści i gotowe paczki ──

    [Fact]
    public void ContentStampIgnoresARewriteWithTheSameContent()
    {
        string dir = NewTempDir();
        try
        {
            // Ctrl+S zapisuje rozkaz OPORD ponownie — ta sama treść nie może oznaczyć paczki jako nieaktualnej.
            string path = Path.Combine(dir, "OPORD_BLUFOR.html");
            File.WriteAllText(path, "<html>rozkaz</html>");
            var first = new FileInfo(path);
            string stamp = PackageFreshness.Stamp(first.FullName, first.Length, first.LastWriteTimeUtc);
            Assert.StartsWith("sha256:", stamp);

            File.WriteAllText(path, "<html>rozkaz</html>");
            File.SetLastWriteTimeUtc(path, first.LastWriteTimeUtc.AddMinutes(5));
            var again = new FileInfo(path);
            Assert.Equal(stamp, PackageFreshness.Stamp(again.FullName, again.Length, again.LastWriteTimeUtc));

            File.WriteAllText(path, "<html>nowy rozkaz</html>");
            File.SetLastWriteTimeUtc(path, first.LastWriteTimeUtc.AddMinutes(10));
            var changed = new FileInfo(path);
            Assert.NotEqual(stamp, PackageFreshness.Stamp(changed.FullName, changed.Length, changed.LastWriteTimeUtc));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BuiltPackageTellsItsBuildInputAndExpiry()
    {
        string dir = NewTempDir();
        try
        {
            string current = Path.Combine(dir, "Gra_BLUFOR.ftak");
            WriteZip(current, "{\"schemaVersion\":\"3.0\",\"neverExpires\":false,\"expiresAt\":\"2026-11-30T10:00:00.0000000+00:00\",\"buildInputSha256\":\"abc\"}");
            var info = PackageFreshness.ReadPackage(current);
            Assert.NotNull(info);
            Assert.Equal("abc", info!.BuildInput);
            Assert.Equal(new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero).LocalDateTime, info.ExpiresLocal);
            Assert.Null(info.SignatureFingerprint);

            // Paczka sprzed etapu 5, która nie wygasa: bez skrótu wejścia i bez końca ważności.
            string older = Path.Combine(dir, "Gra_OPFOR.ftak");
            WriteZip(older, "{\"neverExpires\":true,\"expiresAt\":\"2126-01-01T00:00:00Z\"}");
            var old = PackageFreshness.ReadPackage(older);
            Assert.NotNull(old);
            Assert.Null(old!.BuildInput);
            Assert.Null(old.ExpiresLocal);

            Assert.Null(PackageFreshness.ReadPackage(Path.Combine(dir, "brak.ftak")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ── Ekran: kolory, style i teksty ──

    [Fact]
    public void ScreenColorsAreTheSameAsInTheOtherModules()
    {
        string xaml = File.ReadAllText(BuilderPath("MainWindow.xaml"));
        string panel = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.cs")));
        var pairs = new Dictionary<string, string>
        {
            ["Bg"] = "BrushCardBg",
            ["Panel"] = "BrushItemBg",
            ["Input"] = "BrushInputBg",
            ["Border"] = "BrushTileBorder",
            ["InputBorder"] = "BrushInputBorder",
            ["Accent"] = "BrushAccent",
            ["ButtonAccent"] = "BrushButtonAccent",
            ["DarkText"] = "BrushDarkFg",
            ["Muted"] = "BrushMutedText"
        };
        foreach (var pair in pairs)
        {
            var inXaml = Regex.Match(xaml, "<SolidColorBrush x:Key=\"" + pair.Key + "\" Color=\"#([0-9A-Fa-f]{6})\"/>");
            Assert.True(inXaml.Success, "Brak koloru " + pair.Key + " w MainWindow.xaml");
            var inCode = Regex.Match(panel, pair.Value + @" = CreateFrozenBrush\((\d+), (\d+), (\d+)\)");
            Assert.True(inCode.Success, "Brak " + pair.Value + " w TacticalConfigPanel.cs");
            string hex = string.Concat(Enumerable.Range(1, 3).Select(i => int.Parse(inCode.Groups[i].Value, CultureInfo.InvariantCulture).ToString("X2", CultureInfo.InvariantCulture)));
            Assert.Equal(hex, inXaml.Groups[1].Value.ToUpperInvariant());
        }
        // Tło okna = tło generatora map i programatora USB.
        Assert.Contains("Background=\"#091418\"", xaml);
    }

    [Fact]
    public void ButtonStylesUsedInCodeExistInTheWindow()
    {
        string xaml = File.ReadAllText(BuilderPath("MainWindow.xaml"));
        var keys = Regex.Matches(xaml, "x:Key=\"([A-Za-z]+)\"").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var used = Directory.EnumerateFiles(BuilderPath("Services"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "CardButton\\(win, \"([A-Za-z]+)\"").Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();
        Assert.NotEmpty(used);
        foreach (var style in used) Assert.True(keys.Contains(style), "Brak stylu " + style + " w MainWindow.xaml");
    }

    [Fact]
    public void EveryStaticTextOfTheScreenHasAnEnglishVersion()
    {
        string xaml = File.ReadAllText(BuilderPath("MainWindow.xaml"));
        string engine = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderLocalizationAndOpordEngine.cs")));
        int start = engine.IndexOf("PlToEn = new", StringComparison.Ordinal);
        int end = engine.IndexOf("PhraseReplacementsPlToEn = new", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "Nie znaleziono słownika PlToEn");
        var dictionary = Regex.Matches(engine.Substring(start, end - start), "\\[\"((?:[^\"\\\\]|\\\\.)*)\"\\]\\s*=")
            .Select(m => Regex.Unescape(m.Groups[1].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var languageNeutral = new HashSet<string>(StringComparer.Ordinal) { "24 h", "48 h", "0", "…" };

        foreach (var element in XDocument.Parse(xaml).Descendants())
        {
            if ((string?)element.Attribute("Tag") == "DYNAMIC_NO_I18N") continue;
            foreach (string attribute in new[] { "Text", "Content", "ToolTip" })
            {
                string? value = (string?)element.Attribute(attribute);
                if (string.IsNullOrWhiteSpace(value) || value.StartsWith("{", StringComparison.Ordinal) || languageNeutral.Contains(value)) continue;
                Assert.True(dictionary.Contains(value), "Brak tłumaczenia w słowniku BuilderI18n: „" + value + "”");
            }
        }
    }

    [Fact]
    public void TheOldBannerIsGoneAndPackagesRecordTheirBuildInput()
    {
        string simplifier = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderUiSimplifier.cs")));
        Assert.DoesNotContain("InjectOrUpdateActiveFactionAuditBar", simplifier);
        Assert.DoesNotContain("_activeFactionHubBanner", simplifier);
        // Paczka zapisuje skrót wejścia, a pliki wybiera tymi samymi regułami co karta „Paczki stron”.
        Assert.Contains("rootJson[Shell.PackageInputSpec.JsonKey]", simplifier);
        Assert.Contains("TacticalConfigPanel.PackageInputFingerprint(", simplifier);
        Assert.Contains("Shell.PackageInputSpec.Includes(", simplifier);
    }

    [Fact]
    public void HelpFilesNameTheNewButtons()
    {
        string help = WorkspaceService.SourceHelpText();
        Assert.Contains("„⚡ Zbuduj paczki”", help);
        Assert.Contains("„3. Pliki wspólne”", help);
        Assert.DoesNotContain("Buduj Wszystkie Strony", help);
        Assert.DoesNotContain("Status paczki", help);
        string readme = WorkspaceService.ProjectReadmeText("Test");
        Assert.Contains("„⚡ Zbuduj paczki”", readme);
        Assert.DoesNotContain("Buduj Wszystkie Strony", readme);
    }

    // ── Pomocnicze ──

    private static void WriteZip(string path, string config)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("config.json").Open(), new UTF8Encoding(false));
        writer.Write(config);
    }

    private static string NewTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fth-stage5-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>Plik projektu Buildera: od folderu testów w górę do apps/builder, gdzie leży FieldTakHub.Builder.</summary>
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
