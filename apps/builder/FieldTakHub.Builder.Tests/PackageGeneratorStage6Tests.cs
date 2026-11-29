using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Generator paczek .ftak, etap 6: pliki przeciągnięte na ekran trafiają same do właściwych podfolderów source
/// (SourceDropSpec — reguły i teksty, SourceDropCopier — kopiowanie), a upuszczone na kartę strony — tylko do jej paczki.
/// </summary>
public class PackageGeneratorStage6Tests
{
    private static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL");

    // ── Dokąd trafia plik ──

    [Theory]
    [InlineData("ATAK-CIV-5.4.0.apk", "Atak")]
    [InlineData("Meshtastic-2.5.9.apk", "Meshtastic")]
    [InlineData("atak-meshtastic-plugin.apk", "Plugin")]
    [InlineData("ATAK-Plugin-DataSync.apk", "Plugin")]
    [InlineData("OsmAnd.apk", "OtherApk")]
    [InlineData("server.pref", "AtakSettings")]
    [InlineData("teren.MBTILES", "Map")]
    [InlineData("warstwa.sqlite", "Map")]
    [InlineData("strefa.kml", "Overlay")]
    [InlineData("trasa.gpx", "Overlay")]
    [InlineData("plan.kmz", "Overlay")]
    [InlineData("misja.zip", "DataPackage")]
    [InlineData("truststore.p12", "Certificate")]
    [InlineData("instrukcja.html", "Document")]
    [InlineData("BLUFOR.ftak", "BuiltPackage")]
    [InlineData("klucz.fthkey", "SigningKey")]
    [InlineData("plan.pdf", "Unsupported")]
    [InlineData("README", "Unsupported")]
    public void DroppedFilesAreRecognisedByTheirNames(string fileName, string kind)
    {
        Assert.Equal(kind, SourceDropSpec.Classify(fileName).ToString());
        Assert.Equal(kind, SourceDropSpec.Classify(Path.Combine("C:\\Pobrane", fileName)).ToString());
    }

    [Fact]
    public void SharedFilesGoToTheFoldersFromTheHelpFile()
    {
        var expected = new Dictionary<DropKind, string?>
        {
            [DropKind.Atak] = "ATAK",
            [DropKind.AtakSettings] = "ATAK",
            [DropKind.Meshtastic] = "Meshtastic",
            [DropKind.Plugin] = "plugins",
            [DropKind.OtherApk] = "apk",
            [DropKind.Map] = "maps",
            [DropKind.Overlay] = "datapackage",
            [DropKind.DataPackage] = "datapackage",
            [DropKind.Certificate] = "certs",
            [DropKind.Document] = "",
            [DropKind.BuiltPackage] = null,
            [DropKind.SigningKey] = null,
            [DropKind.Unsupported] = null
        };
        Assert.Equal(Enum.GetValues<DropKind>().Length, expected.Count);
        foreach (var pair in expected)
        {
            string? folder = SourceDropSpec.TargetFolder(pair.Key, null);
            Assert.Equal(pair.Value, folder);
            // Ten sam zestaw podfolderów co w pliku pomocy i przy zakładaniu projektu.
            if (!string.IsNullOrEmpty(folder)) Assert.Contains(folder, WorkspaceService.SourceFolders);
        }
    }

    [Fact]
    public void EveryExtensionThePackageTakesHasAFolderAndOthersAreNotCopied()
    {
        foreach (string extension in PackageStatusSpec.PackagedExtensions)
            Assert.NotNull(SourceDropSpec.TargetFolder(SourceDropSpec.Classify("plik" + extension), null));
        foreach (string extension in new[] { ".pdf", ".tif", ".geojson", ".json", ".txt", ".ftak", ".fthkey", ".fthproj" })
        {
            Assert.Null(SourceDropSpec.TargetFolder(SourceDropSpec.Classify("plik" + extension), null));
            Assert.Null(SourceDropSpec.TargetFolder(SourceDropSpec.Classify("plik" + extension), "blufor"));
        }
    }

    [Fact]
    public void FilesDroppedOnAFactionCardGoOnlyIntoItsPackageExceptApps()
    {
        foreach (var kind in new[] { DropKind.Overlay, DropKind.Map, DropKind.DataPackage, DropKind.Certificate, DropKind.AtakSettings, DropKind.Document })
        {
            string? folder = SourceDropSpec.TargetFolder(kind, "BLUFOR");
            Assert.Equal("factions/blufor", folder);
            // Paczka bierze te pliki tylko dla tej strony — te same reguły co budowanie (PackageInputSpec).
            Assert.True(PackageInputSpec.Includes(folder + "/plik.kml", "blufor", false));
            Assert.False(PackageInputSpec.Includes(folder + "/plik.kml", "opfor", false));
        }
        // Aplikacje są wspólne: manifest wersji APK każdej paczki powstaje ze wszystkich plików .apk w source.
        Assert.Equal("ATAK", SourceDropSpec.TargetFolder(DropKind.Atak, "blufor"));
        Assert.Equal("Meshtastic", SourceDropSpec.TargetFolder(DropKind.Meshtastic, "blufor"));
        Assert.Equal("plugins", SourceDropSpec.TargetFolder(DropKind.Plugin, "blufor"));
        Assert.Equal("apk", SourceDropSpec.TargetFolder(DropKind.OtherApk, "blufor"));
        Assert.True(SourceDropSpec.IsApp(DropKind.Plugin));
        Assert.False(SourceDropSpec.IsApp(DropKind.Map));
        // Nazwa strony, której nie da się użyć jako folderu — pliki idą do wspólnych folderów, nie poza factions\.
        Assert.Null(SourceDropSpec.SideFolder(".."));
        Assert.Null(SourceDropSpec.SideFolder(" "));
        Assert.Equal("datapackage", SourceDropSpec.TargetFolder(DropKind.Overlay, ".."));
    }

    [Fact]
    public void FolderLabelsSayWhichFactionGetsTheFiles()
    {
        Assert.Equal("maps", SourceDropSpec.FolderLabel("maps", "BLUFOR", false));
        Assert.Equal("source", SourceDropSpec.FolderLabel("", null, false));
        Assert.Equal("factions\\blufor (tylko BLUFOR)", SourceDropSpec.FolderLabel("factions/blufor", "BLUFOR", false));
        Assert.Equal("factions\\blufor (BLUFOR only)", SourceDropSpec.FolderLabel("factions/blufor", "BLUFOR", true));
    }

    [Fact]
    public void DragHintSaysWhereTheFilesWillGo()
    {
        var shared = SourceDropSpec.DragHint(null, null, false);
        Assert.Contains("wszystkich stron", shared.Title);
        Assert.Contains("na jej kartę", shared.Text);

        var side = SourceDropSpec.DragHint("BLUFOR", "blufor", false);
        Assert.Equal("Upuść pliki dla strony BLUFOR", side.Title);
        Assert.Contains("source\\factions\\blufor\\", side.Text);
        Assert.Contains("Aplikacje", side.Text);

        var english = SourceDropSpec.DragHint("BLUFOR", "blufor", true);
        Assert.Equal("Drop the files for BLUFOR", english.Title);
        Assert.Contains("only into its package", english.Text);
    }

    // ── Dymek z wynikiem ──

    [Fact]
    public void SummarySaysWhatWentWhereAndWhatWasSkipped()
    {
        var items = new List<DropItem>
        {
            new("teren.mbtiles", "maps", DropOutcome.Copied, DropKind.Map),
            new("ATAK-CIV.apk", "ATAK", DropOutcome.Copied, DropKind.Atak),
            new("plan.pdf", "", DropOutcome.Skipped, DropKind.Unsupported),
            new("BLUFOR.ftak", "", DropOutcome.Skipped, DropKind.BuiltPackage)
        };
        var (level, title, text) = SourceDropSpec.Summary(items, null, false);
        Assert.Equal(StatusLevel.Warning, level);
        Assert.Equal("✓ Dodano 2 pliki · 2 pominięte", title);
        Assert.Contains("maps: teren.mbtiles", text);
        Assert.Contains("ATAK: ATAK-CIV.apk", text);
        Assert.Contains("Pominięte: plan.pdf — paczka nie zabiera plików .pdf", text);
        Assert.Contains("Pominięte: BLUFOR.ftak — to gotowe paczki", text);

        var english = SourceDropSpec.Summary(items, null, true);
        Assert.Equal("✓ Added 2 files · 2 skipped", english.Title);
        Assert.Contains("packages do not take .pdf files", english.Text);

        var ok = SourceDropSpec.Summary(new[] { new DropItem("a.kml", "datapackage", DropOutcome.Copied, DropKind.Overlay) }, null, false);
        Assert.Equal(StatusLevel.Ok, ok.Level);
        Assert.Equal("✓ Dodano 1 plik", ok.Title);
    }

    [Fact]
    public void SummaryForAFactionCardNamesTheFactionAndTheSharedApps()
    {
        var items = new[]
        {
            new DropItem("strefa.kml", "factions/blufor", DropOutcome.Copied, DropKind.Overlay),
            new DropItem("ATAK-CIV.apk", "ATAK", DropOutcome.Copied, DropKind.Atak),
            new DropItem("stara.kml", "factions/blufor", DropOutcome.Moved, DropKind.Overlay)
        };
        var (level, title, text) = SourceDropSpec.Summary(items, "BLUFOR", false);
        Assert.Equal(StatusLevel.Ok, level);
        Assert.Equal("✓ Dodano 3 pliki do strony BLUFOR", title);
        Assert.Contains("factions\\blufor (tylko BLUFOR): strefa.kml, stara.kml", text);
        Assert.Contains("Aplikacje trafiają do paczek wszystkich stron.", text);

        var moved = SourceDropSpec.Summary(new[] { items[2] }, "BLUFOR", false);
        Assert.Contains("(przeniesione)", moved.Text);
    }

    [Fact]
    public void SummaryReportsCancelErrorsAndFilesAlreadyInPlace()
    {
        var canceled = SourceDropSpec.Summary(new[]
        {
            new DropItem("a.kml", "datapackage", DropOutcome.Copied, DropKind.Overlay),
            new DropItem("b.mbtiles", "maps", DropOutcome.Canceled, DropKind.Map),
            new DropItem("c.mbtiles", "maps", DropOutcome.Canceled, DropKind.Map)
        }, null, false);
        Assert.Equal(StatusLevel.Warning, canceled.Level);
        Assert.Equal("! Przerwano — dodano 1 z 3 plików", canceled.Title);

        var failed = SourceDropSpec.Summary(new[] { new DropItem("a.kml", "datapackage", DropOutcome.Failed, DropKind.Overlay, "Odmowa dostępu.") }, null, false);
        Assert.Equal("! Nie udało się dodać 1 pliku", failed.Title);
        Assert.Contains("Błąd: a.kml — Odmowa dostępu.", failed.Text);

        var there = SourceDropSpec.Summary(new[] { new DropItem("a.kml", "datapackage", DropOutcome.AlreadyThere, DropKind.Overlay) }, null, false);
        Assert.Equal(StatusLevel.Info, there.Level);
        Assert.Equal("Te pliki już są w folderze source", there.Title);

        var kept = SourceDropSpec.Summary(new[] { new DropItem("a.kml", "datapackage", DropOutcome.KeptExisting, DropKind.Overlay) }, null, false);
        Assert.Equal("Zostały obecne wersje plików", kept.Title);

        var skipped = SourceDropSpec.Summary(new[] { new DropItem("klucz.fthkey", "", DropOutcome.Skipped, DropKind.SigningKey) }, null, false);
        Assert.Equal("! Żaden z tych plików nie trafi do paczki", skipped.Title);
        Assert.Contains("„📥 Wczytaj klucz”", skipped.Text);

        Assert.Equal("Nie ma plików do dodania", SourceDropSpec.Summary(Array.Empty<DropItem>(), null, false).Title);
        Assert.Contains(SourceDropLimits.MaxFiles.ToString(CultureInfo.InvariantCulture),
            SourceDropSpec.Summary(Array.Empty<DropItem>(), null, false, truncated: true).Text);
    }

    [Fact]
    public void TwoCopiesOfTheSameAppAreReported()
    {
        string? warning = SourceDropSpec.DuplicateAppsWarning(new[] { "ATAK-CIV-5.3.apk", "ATAK-CIV-5.4.apk", "Meshtastic.apk", "atak-plugin.apk" }, false);
        Assert.NotNull(warning);
        Assert.Contains("2 aplikacje ATAK", warning);
        Assert.Contains("ATAK-CIV-5.3.apk", warning);
        Assert.Contains("ATAK-CIV-5.4.apk", warning);
        Assert.DoesNotContain("Meshtastic", warning);
        Assert.Null(SourceDropSpec.DuplicateAppsWarning(new[] { "ATAK-CIV-5.4.apk", "Meshtastic.apk", "atak-plugin.apk" }, false));
        Assert.Contains("2 Meshtastic apps", SourceDropSpec.DuplicateAppsWarning(new[] { "Meshtastic-1.apk", "meshtastic-2.apk" }, true));
    }

    [Fact]
    public void ConflictQuestionListsTheFilesAndTheChoices()
    {
        var targets = Enumerable.Range(1, 10).Select(i => "maps/teren" + i.ToString(CultureInfo.InvariantCulture) + ".mbtiles").ToList();
        string question = SourceDropSpec.ConflictQuestion(targets, false);
        Assert.Contains("• maps\\teren1.mbtiles", question);
        Assert.DoesNotContain("teren9.mbtiles", question);
        Assert.Contains("… i 2 innych", question);
        Assert.Contains("Tak — zastąp", question);
        Assert.Contains("Anuluj — nie dodawaj niczego", question);
    }

    [Fact]
    public void ProgressAndPickerTexts()
    {
        Assert.Equal("Kopiuję 2 z 5: teren.mbtiles", SourceDropSpec.ProgressTitle(2, 5, "teren.mbtiles", false));
        Assert.Equal("Copying 2 of 5: teren.mbtiles", SourceDropSpec.ProgressTitle(2, 5, "teren.mbtiles", true));
        Assert.Equal(PackageStatusSpec.SizeText(1536, Pl) + " z " + PackageStatusSpec.SizeText(3 * 1048576L, Pl),
            SourceDropSpec.ProgressDetail(1536, 3 * 1048576L, false, Pl));

        string filter = SourceDropSpec.PickerFilter(false);
        Assert.Equal(4, filter.Split('|').Length);
        foreach (string extension in PackageStatusSpec.PackagedExtensions) Assert.Contains("*" + extension, filter);
        Assert.EndsWith("|*.*", filter);
        Assert.StartsWith("Package files", SourceDropSpec.PickerFilter(true));
    }

    // ── Kopiowanie do folderu source ──

    [Fact]
    public void DroppedFilesAreCopiedIntoTheRightFoldersAndOriginalsStay()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            string outside = Path.Combine(root, "Pobrane");
            Directory.CreateDirectory(source);
            var apk = WriteFile(outside, "ATAK-CIV-5.4.0.apk", "apk", new DateTime(2025, 5, 1, 10, 0, 0, DateTimeKind.Utc));
            var map = WriteFile(outside, "teren.mbtiles", "mapa offline");
            var overlay = WriteFile(outside, "strefa.kml", "<kml/>");
            var pdf = WriteFile(outside, "plan.pdf", "pdf");

            var input = SourceDropCopier.ExpandPaths(new[] { apk, map, overlay, pdf });
            Assert.False(input.Truncated);
            Assert.All(input.Files, f => Assert.False(f.FromFolder));
            var plan = SourceDropCopier.Plan(input.Files, source, null);
            Assert.Equal(3, plan.Steps.Count);
            Assert.All(plan.Steps, s => Assert.False(s.Move || s.Conflict));
            Assert.Single(plan.Unchanged, i => i.FileName == "plan.pdf" && i.Outcome == DropOutcome.Skipped);

            var results = SourceDropCopier.Execute(plan, false, null, CancellationToken.None);
            Assert.Equal(3, results.Count(r => r.Outcome == DropOutcome.Copied));
            Assert.Equal("apk", File.ReadAllText(Path.Combine(source, "ATAK", "ATAK-CIV-5.4.0.apk")));
            Assert.Equal("mapa offline", File.ReadAllText(Path.Combine(source, "maps", "teren.mbtiles")));
            Assert.Equal("<kml/>", File.ReadAllText(Path.Combine(source, "datapackage", "strefa.kml")));
            Assert.False(File.Exists(Path.Combine(source, "plan.pdf")));
            // Kopia ma czas zapisu oryginału, a oryginały zostają na miejscu.
            Assert.Equal(File.GetLastWriteTimeUtc(apk), File.GetLastWriteTimeUtc(Path.Combine(source, "ATAK", "ATAK-CIV-5.4.0.apk")));
            Assert.True(File.Exists(apk) && File.Exists(map) && File.Exists(overlay));
            Assert.Empty(Directory.GetFiles(source, "*.fthpart", SearchOption.AllDirectories));

            // Te same pliki jeszcze raz — nic do zrobienia.
            var again = SourceDropCopier.Plan(SourceDropCopier.ExpandPaths(new[] { apk, map, overlay }).Files, source, null);
            Assert.Empty(again.Steps);
            Assert.Equal(3, again.Unchanged.Count(i => i.Outcome == DropOutcome.AlreadyThere));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ADifferentFileWithTheSameNameIsReplacedOnlyWhenAsked()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            WriteFile(Path.Combine(source, "maps"), "teren.mbtiles", "stara mapa");
            var dropped = WriteFile(Path.Combine(root, "Pobrane"), "teren.mbtiles", "nowa, większa mapa");

            var plan = SourceDropCopier.Plan(SourceDropCopier.ExpandPaths(new[] { dropped }).Files, source, null);
            var step = Assert.Single(plan.Steps);
            Assert.True(step.Conflict);

            var kept = SourceDropCopier.Execute(plan, false, null, CancellationToken.None);
            Assert.Equal(DropOutcome.KeptExisting, Assert.Single(kept).Outcome);
            Assert.Equal("stara mapa", File.ReadAllText(Path.Combine(source, "maps", "teren.mbtiles")));

            var replaced = SourceDropCopier.Execute(plan, true, null, CancellationToken.None);
            Assert.Equal(DropOutcome.Replaced, Assert.Single(replaced).Outcome);
            Assert.Equal("nowa, większa mapa", File.ReadAllText(Path.Combine(source, "maps", "teren.mbtiles")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FilesDroppedOnAFactionCardLandInItsFolderAndSourceFilesMove()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            var overlay = WriteFile(Path.Combine(root, "Pobrane"), "strefa.kml", "<kml/>");
            var apk = WriteFile(Path.Combine(root, "Pobrane"), "ATAK-CIV-5.4.0.apk", "apk");
            // Nakładka wspólna przeciągnięta z samego folderu source na kartę strony — zmienia tylko folder.
            var shared = WriteFile(Path.Combine(source, "datapackage"), "wspolna.kml", "<kml>wspólna</kml>");

            var plan = SourceDropCopier.Plan(SourceDropCopier.ExpandPaths(new[] { overlay, apk, shared }).Files, source, "blufor");
            var results = SourceDropCopier.Execute(plan, false, null, CancellationToken.None);

            Assert.True(File.Exists(Path.Combine(source, "factions", "blufor", "strefa.kml")));
            Assert.True(File.Exists(Path.Combine(source, "ATAK", "ATAK-CIV-5.4.0.apk")));
            Assert.Equal("<kml>wspólna</kml>", File.ReadAllText(Path.Combine(source, "factions", "blufor", "wspolna.kml")));
            Assert.False(File.Exists(shared));
            Assert.Contains(results, r => r.FileName == "wspolna.kml" && r.Outcome == DropOutcome.Moved && r.Folder == "factions/blufor");
            Assert.True(File.Exists(overlay));

            // To, co policzy wiersz „Pliki strony” w karcie BLUFOR.
            var listed = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                .Select(f => new SourceFileEntry(Path.GetRelativePath(source, f), new FileInfo(f).Length))
                .ToList();
            Assert.Equal(2, FactionCardSpec.CountOwnFiles(listed, "blufor"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DroppedFolderIsExpandedButFilesOfSourceAndOutStayWhereTheyAre()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            string output = Path.Combine(root, "out");
            var sideOverlay = WriteFile(Path.Combine(source, "factions", "blufor"), "strefa.kml", "<kml/>");
            WriteFile(Path.Combine(output, "BLUFOR"), "BLUFOR.ftak", "paczka");
            WriteFile(Path.Combine(output, "BLUFOR"), "plakat.html", "<html/>");
            WriteFile(Path.Combine(root, "materialy", "mapy"), "teren.mbtiles", "mapa");
            string hidden = WriteFile(Path.Combine(root, "materialy"), ".ukryty.kml", "<kml/>");
            try { File.SetAttributes(hidden, File.GetAttributes(hidden) | FileAttributes.Hidden); } catch (Exception) { }

            // Przeciągnięty cały folder projektu (z source i out).
            var input = SourceDropCopier.ExpandPaths(new[] { root }, new[] { output });
            Assert.All(input.Files, f => Assert.True(f.FromFolder));
            Assert.DoesNotContain(input.Files, f => SourceDropCopier.IsSameOrInside(f.Path, output));
            Assert.DoesNotContain(input.Files, f => Path.GetFileName(f.Path) == ".ukryty.kml");

            var plan = SourceDropCopier.Plan(input.Files, source, null);
            var step = Assert.Single(plan.Steps);
            Assert.Equal("maps", step.Folder);
            Assert.Contains(plan.Unchanged, i => i.FileName == "strefa.kml" && i.Outcome == DropOutcome.AlreadyThere && i.Folder == "factions/blufor");

            SourceDropCopier.Execute(plan, false, null, CancellationToken.None);
            Assert.True(File.Exists(sideOverlay));
            Assert.True(File.Exists(Path.Combine(source, "maps", "teren.mbtiles")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TwoDroppedFilesWithTheSameNameKeepTheFirst()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            var first = WriteFile(Path.Combine(root, "a"), "strefa.kml", "pierwsza");
            var second = WriteFile(Path.Combine(root, "b"), "strefa.kml", "druga");
            var plan = SourceDropCopier.Plan(SourceDropCopier.ExpandPaths(new[] { first, second }).Files, source, null);
            Assert.Single(plan.Steps);
            Assert.Single(plan.Unchanged, i => i.Outcome == DropOutcome.SameName);
            SourceDropCopier.Execute(plan, false, null, CancellationToken.None);
            Assert.Equal("pierwsza", File.ReadAllText(Path.Combine(source, "datapackage", "strefa.kml")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CancelledCopyLeavesNoHalfWrittenFile()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            var map = WriteFile(Path.Combine(root, "Pobrane"), "teren.mbtiles", new string('x', 4096));
            var overlay = WriteFile(Path.Combine(root, "Pobrane"), "strefa.kml", "<kml/>");
            var plan = SourceDropCopier.Plan(SourceDropCopier.ExpandPaths(new[] { map, overlay }).Files, source, null);

            using var cts = new CancellationTokenSource();
            var results = SourceDropCopier.Execute(plan, false, new CancelOnFirstReport(cts), cts.Token);

            Assert.All(results, r => Assert.Equal(DropOutcome.Canceled, r.Outcome));
            Assert.False(File.Exists(Path.Combine(source, "maps", "teren.mbtiles")));
            Assert.False(File.Exists(Path.Combine(source, "datapackage", "strefa.kml")));
            Assert.Empty(Directory.GetFiles(source, "*.fthpart", SearchOption.AllDirectories));
            Assert.Equal("! Przerwano — dodano 0 z 2 plików", SourceDropSpec.Summary(results, null, false).Title);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FolderComparisonUsesWholeFolderNames()
    {
        string root = NewTempDir();
        try
        {
            string source = Path.Combine(root, "source");
            Assert.True(SourceDropCopier.IsSameOrInside(source, source));
            Assert.True(SourceDropCopier.IsSameOrInside(Path.Combine(source, "maps", "a.mbtiles"), source));
            Assert.True(SourceDropCopier.IsSameOrInside(Path.Combine(root, "SOURCE", "a.kml"), source));
            Assert.False(SourceDropCopier.IsSameOrInside(Path.Combine(root, "source2", "a.kml"), source));
            Assert.False(SourceDropCopier.IsSameOrInside(root, source));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ── Ekran i pliki pomocy ──

    [Fact]
    public void TheScreenHasTheDropZoneAndTheToast()
    {
        string xaml = File.ReadAllText(BuilderPath("MainWindow.xaml"));
        foreach (string name in new[] { "AppLayout", "SourceDropZone", "SourceDropFrame", "DropToast", "DropToastTitle", "DropToastText", "DropToastTrack", "DropToastBar", "DropToastButton", "DropToastButtonText" })
            Assert.Contains("x:Name=\"" + name + "\"", xaml);
        Assert.Contains("Upuść tu APK, mapy offline, nakładki i certyfikaty — Builder sam rozłoży je do folderów", xaml);

        string window = File.ReadAllText(BuilderPath("MainWindow.xaml.cs"));
        Assert.Contains("SourceDropView.Attach(this);", window);
        Assert.Contains("DropToast.Visibility = Visibility.Collapsed;", window);

        // Karty stron przyjmują pliki tylko tej strony; podgląd zdarzeń przed polami tekstowymi.
        string cards = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.FactionCards.cs")));
        Assert.Equal(2, Regex.Matches(cards, @"_factionCardSides\[card\] = fac;").Count);
        string view = File.ReadAllText(BuilderPath(Path.Combine("Services", "SourceDropView.cs")));
        Assert.Contains("layout.PreviewDrop +=", view);
        Assert.Contains("DragDropEffects.Copy", view);
        Assert.DoesNotContain("DragDropEffects.Move", view);
    }

    [Fact]
    public void HelpFileTellsAboutDraggingFiles()
    {
        string help = WorkspaceService.SourceHelpText();
        Assert.Contains("przeciągnąć na ekran generatora paczek", help);
        Assert.Contains("drag files onto the package generator screen", help);
        Assert.Contains("„Pliki strony”", help);
        Assert.DoesNotContain("„Nakładki strony”", help);
    }

    // ── Pomocnicze ──

    /// <summary>Anuluje kopiowanie przy pierwszym zgłoszeniu postępu (synchronicznie, w wątku kopiowania).</summary>
    private sealed class CancelOnFirstReport : IProgress<DropProgress>
    {
        private readonly CancellationTokenSource _cts;

        public CancelOnFirstReport(CancellationTokenSource cts) => _cts = cts;

        public void Report(DropProgress value) => _cts.Cancel();
    }

    private static string WriteFile(string folder, string name, string content, DateTime? writeTimeUtc = null)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, content);
        if (writeTimeUtc.HasValue) File.SetLastWriteTimeUtc(path, writeTimeUtc.Value);
        return path;
    }

    private static string NewTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fth-stage6-" + Guid.NewGuid().ToString("N"));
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
