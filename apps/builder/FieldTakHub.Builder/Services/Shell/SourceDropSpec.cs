using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FieldTakHub.Builder.Services.Shell;

// Przeciąganie plików na ekran generatora paczek (etap 6 porządkowania modułu 1): do którego podfolderu source trafia
// plik i co pokazać w dymku. Te same podfoldery co w pliku pomocy source\README-WRZUC-PLIKI-TUTAJ.txt
// (WorkspaceService.SourceFolders), te same rozszerzenia co budowanie paczki (PackageStatusSpec.PackagedExtensions)
// i to samo rozpoznawanie aplikacji po nazwie pliku (PackageStatusSpec.ClassifyApk). Bez WPF — testowane
// w FieldTakHub.Builder.Tests.

/// <summary>Rodzaj przeciągniętego pliku — od niego zależy folder w source.</summary>
internal enum DropKind
{
    Atak,
    Meshtastic,
    Plugin,
    OtherApk,
    AtakSettings,
    Map,
    Overlay,
    DataPackage,
    Certificate,
    Document,
    BuiltPackage,
    SigningKey,
    Unsupported
}

/// <summary>Co się stało z przeciągniętym plikiem.</summary>
internal enum DropOutcome
{
    /// <summary>Skopiowany do folderu source.</summary>
    Copied,
    /// <summary>Skopiowany w miejsce innego pliku o tej nazwie (po „Tak” w pytaniu).</summary>
    Replaced,
    /// <summary>Leżał już w folderze source — zmienił tylko podfolder.</summary>
    Moved,
    /// <summary>Ten sam plik już jest w folderze source.</summary>
    AlreadyThere,
    /// <summary>W source jest inny plik o tej nazwie i został (po „Nie” w pytaniu).</summary>
    KeptExisting,
    /// <summary>Drugi przeciągnięty plik o tej samej nazwie i do tego samego folderu.</summary>
    SameName,
    /// <summary>Paczka go nie zabierze, więc Builder go nie kopiuje.</summary>
    Skipped,
    Failed,
    Canceled
}

/// <param name="FileName">Nazwa pliku.</param>
/// <param name="Folder">Folder w source z ukośnikami „/” („maps”, „factions/blufor”; pusty — główny folder source).</param>
/// <param name="Error">Powód błędu kopiowania (tylko <see cref="DropOutcome.Failed"/>).</param>
internal sealed record DropItem(string FileName, string Folder, DropOutcome Outcome, DropKind Kind, string? Error = null);

internal static class SourceDropSpec
{
    public static DropKind Classify(string? fileName)
    {
        string name = Path.GetFileName(fileName ?? string.Empty);
        switch (Path.GetExtension(name).ToLowerInvariant())
        {
            case ".apk":
                // Te same reguły co wiersze „ATAK (APK)”, „Meshtastic (APK)” i manifest wersji APK w paczce.
                var role = PackageStatusSpec.ClassifyApk(name);
                if (role == ApkRole.Atak) return DropKind.Atak;
                if (role == ApkRole.Meshtastic) return DropKind.Meshtastic;
                return name.Contains("plugin", StringComparison.OrdinalIgnoreCase) ? DropKind.Plugin : DropKind.OtherApk;
            case ".pref": return DropKind.AtakSettings;
            case ".mbtiles":
            case ".sqlite": return DropKind.Map;
            case ".kml":
            case ".kmz":
            case ".gpx": return DropKind.Overlay;
            case ".zip": return DropKind.DataPackage;
            case ".p12": return DropKind.Certificate;
            case ".html": return DropKind.Document;
            case ".ftak": return DropKind.BuiltPackage;
            case ".fthkey": return DropKind.SigningKey;
            default: return DropKind.Unsupported;
        }
    }

    /// <summary>
    /// Aplikacje zostają wspólne także wtedy, gdy ktoś upuści je na kartę strony: manifest wersji APK w każdej paczce
    /// powstaje ze wszystkich plików .apk w source (ScanSourceApksAndBuildCompatibilityManifest), więc aplikacja tylko
    /// jednej strony trafiłaby do wymagań paczek pozostałych stron bez pliku.
    /// </summary>
    public static bool IsApp(DropKind kind) =>
        kind is DropKind.Atak or DropKind.Meshtastic or DropKind.Plugin or DropKind.OtherApk;

    /// <summary>
    /// Folder w source (ukośniki „/”, pusty — główny folder source) albo null, gdy pliku nie kopiujemy, bo paczka go
    /// nie zabierze. <paramref name="sideSlug"/> — strona, na której kartę upuszczono plik (null — wspólne pliki):
    /// wtedy wszystko oprócz aplikacji trafia do factions/&lt;strona&gt;, czyli tylko do paczki tej strony.
    /// </summary>
    public static string? TargetFolder(DropKind kind, string? sideSlug)
    {
        string? shared = kind switch
        {
            DropKind.Atak or DropKind.AtakSettings => "ATAK",
            DropKind.Meshtastic => "Meshtastic",
            DropKind.Plugin => "plugins",
            DropKind.OtherApk => "apk",
            DropKind.Map => "maps",
            DropKind.Overlay or DropKind.DataPackage => "datapackage",
            DropKind.Certificate => "certs",
            DropKind.Document => "",
            _ => null
        };
        if (shared == null || IsApp(kind)) return shared;
        string? side = SideFolder(sideSlug);
        return side ?? shared;
    }

    /// <summary>„factions/blufor” albo null, gdy nazwy strony nie da się użyć jako folderu.</summary>
    public static string? SideFolder(string? sideSlug)
    {
        string slug = (sideSlug ?? string.Empty).Trim().ToLowerInvariant();
        if (slug.Length == 0 || slug == "." || slug == ".." || slug.IndexOfAny(new[] { '/', '\\' }) >= 0) return null;
        return "factions/" + slug;
    }

    /// <summary>Folder do pokazania: „maps”, „source” (główny folder), „factions\blufor (tylko BLUFOR)”.</summary>
    public static string FolderLabel(string? folder, string? sideName, bool english)
    {
        string f = (folder ?? string.Empty).Trim('/');
        if (f.Length == 0) return "source";
        string shown = f.Replace('/', '\\');
        string side = (sideName ?? string.Empty).Trim();
        if (f.StartsWith("factions/", StringComparison.OrdinalIgnoreCase) && side.Length > 0)
            shown += english ? " (" + side + " only)" : " (tylko " + side + ")";
        return shown;
    }

    /// <summary>
    /// Podpowiedź w dymku w czasie przeciągania: dokąd trafią pliki po upuszczeniu w tym miejscu
    /// (na kartę strony albo gdziekolwiek indziej na ekranie).
    /// </summary>
    public static (string Title, string Text) DragHint(string? sideName, string? sideSlug, bool english)
    {
        string side = (sideName ?? string.Empty).Trim();
        string? folder = SideFolder(sideSlug);
        if (side.Length == 0 || folder == null)
        {
            return english
                ? ("Drop the files — they go into every faction's package",
                   "Builder sorts them into the source folders. Drop files for one faction only on its card.")
                : ("Upuść pliki — trafią do paczek wszystkich stron",
                   "Builder rozłoży je do folderów source. Pliki tylko dla jednej strony upuść na jej kartę.");
        }
        string path = "source\\" + folder.Replace('/', '\\') + "\\";
        return english
            ? ("Drop the files for " + side, "They go only into its package (" + path + "). Apps go into every faction's package.")
            : ("Upuść pliki dla strony " + side, "Trafią tylko do jej paczki (" + path + "). Aplikacje trafiają do paczek wszystkich stron.");
    }

    /// <summary>
    /// Wynik w dymku: poziom, tytuł („✓ Dodano 3 pliki”) i linie — co gdzie trafiło, co pominięto i dlaczego.
    /// <paramref name="truncated"/> — z przeciągniętych folderów przejrzano tylko pierwsze pliki (<see cref="SourceDropLimits.MaxFiles"/>).
    /// </summary>
    public static (StatusLevel Level, string Title, string Text) Summary(IReadOnlyList<DropItem>? items, string? sideName, bool english, bool truncated = false)
    {
        var all = items ?? Array.Empty<DropItem>();
        string L(string pl, string en) => english ? en : pl;
        string side = (sideName ?? string.Empty).Trim();

        var added = all.Where(i => i.Outcome is DropOutcome.Copied or DropOutcome.Replaced or DropOutcome.Moved).ToList();
        var failed = all.Where(i => i.Outcome == DropOutcome.Failed).ToList();
        var canceled = all.Where(i => i.Outcome == DropOutcome.Canceled).ToList();
        var skipped = all.Where(i => i.Outcome == DropOutcome.Skipped).ToList();
        var there = all.Where(i => i.Outcome == DropOutcome.AlreadyThere).ToList();
        var kept = all.Where(i => i.Outcome == DropOutcome.KeptExisting).ToList();
        var sameName = all.Where(i => i.Outcome == DropOutcome.SameName).ToList();

        string Files(int n) => PackageStatusSpec.CountText(n, "plik", "pliki", "plików", "file", "files", english);
        // Po „z” i po „nie udało się dodać” — dopełniacz: „z 1 pliku”, „z 3 plików”.
        string OfFiles(int n) => n.ToString(CultureInfo.InvariantCulture) + (english ? (n == 1 ? " file" : " files") : (n == 1 ? " pliku" : " plików"));
        bool forSide = side.Length > 0 && added.Any(i => i.Folder.StartsWith("factions/", StringComparison.OrdinalIgnoreCase));

        StatusLevel level;
        string title;
        if (canceled.Count > 0)
        {
            level = StatusLevel.Warning;
            title = L("! Przerwano — dodano ", "! Cancelled — added ")
                + added.Count.ToString(CultureInfo.InvariantCulture) + L(" z ", " of ") + OfFiles(added.Count + canceled.Count);
        }
        else if (failed.Count > 0)
        {
            level = StatusLevel.Warning;
            title = L("! Nie udało się dodać ", "! Could not add ") + OfFiles(failed.Count)
                + (added.Count > 0 ? L(" · dodano ", " · added ") + added.Count.ToString(CultureInfo.InvariantCulture) : "");
        }
        else if (added.Count > 0)
        {
            level = skipped.Count > 0 ? StatusLevel.Warning : StatusLevel.Ok;
            title = L("✓ Dodano ", "✓ Added ") + Files(added.Count)
                + (forSide ? L(" do strony ", " for ") + side : "")
                + (skipped.Count > 0
                    ? " · " + PackageStatusSpec.CountText(skipped.Count, "pominięty", "pominięte", "pominiętych", "skipped", "skipped", english)
                    : "");
        }
        else if (skipped.Count > 0 && there.Count + kept.Count + sameName.Count == 0)
        {
            level = StatusLevel.Warning;
            title = L("! Żaden z tych plików nie trafi do paczki", "! None of these files would go into a package");
        }
        else if (there.Count + kept.Count + sameName.Count > 0)
        {
            level = skipped.Count > 0 ? StatusLevel.Warning : StatusLevel.Info;
            title = there.Count + sameName.Count == 0
                ? L("Zostały obecne wersje plików", "Kept the current versions of the files")
                : L("Te pliki już są w folderze source", "These files are already in the source folder");
        }
        else
        {
            level = StatusLevel.Info;
            title = L("Nie ma plików do dodania", "No files to add");
        }

        var lines = new List<string>();
        foreach (var group in added.GroupBy(i => i.Folder, StringComparer.OrdinalIgnoreCase))
        {
            lines.Add(FolderLabel(group.Key, side, english) + ": " + Names(group.Select(i => i.FileName), 3)
                + (group.All(i => i.Outcome == DropOutcome.Moved) ? L(" (przeniesione)", " (moved)") : ""));
        }
        var replaced = added.Where(i => i.Outcome == DropOutcome.Replaced).ToList();
        if (replaced.Count > 0) lines.Add(L("Zastąpione przeciągniętymi: ", "Replaced with the dragged ones: ") + Names(replaced.Select(i => i.FileName), 3));
        if (side.Length > 0 && added.Any(i => IsApp(i.Kind)))
            lines.Add(L("Aplikacje trafiają do paczek wszystkich stron.", "Apps go into every faction's package."));
        if (there.Count > 0) lines.Add(L("Już są w folderze source: ", "Already in the source folder: ") + Names(there.Select(i => i.FileName), 3));
        if (kept.Count > 0) lines.Add(L("Zostały obecne wersje: ", "Kept the current versions: ") + Names(kept.Select(i => i.FileName), 3));
        if (sameName.Count > 0) lines.Add(L("Pominięte — powtórzona nazwa: ", "Skipped — repeated name: ") + Names(sameName.Select(i => i.FileName), 3));

        var packages = skipped.Where(i => i.Kind == DropKind.BuiltPackage).ToList();
        if (packages.Count > 0)
            lines.Add(L("Pominięte: ", "Skipped: ") + Names(packages.Select(i => i.FileName), 3)
                + L(" — to gotowe paczki; do folderu source trafiają pliki, z których paczka powstaje",
                    " — these are finished packages; the source folder holds the files packages are built from"));
        var keys = skipped.Where(i => i.Kind == DropKind.SigningKey).ToList();
        if (keys.Count > 0)
            lines.Add(L("Pominięte: ", "Skipped: ") + Names(keys.Select(i => i.FileName), 3)
                + L(" — to kopia klucza podpisu; wczytaj ją przyciskiem „📥 Wczytaj klucz” w karcie „Gotowość”",
                    " — this is a signing key backup; read it with “📥 Load key” on the “Readiness” card"));
        var unsupported = skipped.Where(i => i.Kind != DropKind.BuiltPackage && i.Kind != DropKind.SigningKey).ToList();
        if (unsupported.Count > 0)
        {
            var extensions = unsupported
                .Select(i => Path.GetExtension(i.FileName).ToLowerInvariant())
                .Select(e => e.Length > 0 ? e : L("bez rozszerzenia", "no extension"))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            lines.Add(L("Pominięte: ", "Skipped: ") + Names(unsupported.Select(i => i.FileName), 3)
                + L(" — paczka nie zabiera plików ", " — packages do not take ") + Names(extensions, 4)
                + (english ? " files" : ""));
        }
        if (failed.Count > 0)
        {
            string? reason = failed.Select(i => i.Error).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
            lines.Add(L("Błąd: ", "Error: ") + Names(failed.Select(i => i.FileName), 3)
                + (reason == null ? "" : " — " + reason.Trim()));
        }
        if (truncated)
            lines.Add(L("Z przeciągniętych folderów przejrzano tylko pierwsze ", "Only the first ")
                + SourceDropLimits.MaxFiles.ToString(CultureInfo.InvariantCulture)
                + L(" plików.", " files of the dragged folders were checked."));
        return (level, title, string.Join("\n", lines));
    }

    /// <summary>
    /// Ostrzeżenie, gdy w source są co najmniej dwie aplikacje ATAK albo Meshtastic: paczka zabierze wszystkie pliki,
    /// a manifest wersji APK wpisze tylko plik zapisany najpóźniej. Null — jest najwyżej po jednej.
    /// </summary>
    public static string? DuplicateAppsWarning(IEnumerable<string?>? apkFileNames, bool english)
    {
        var names = (apkFileNames ?? Enumerable.Empty<string?>())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => Path.GetFileName(n!))
            .ToList();
        var lines = new List<string>();
        foreach (var (role, label) in new[] { (ApkRole.Atak, "ATAK"), (ApkRole.Meshtastic, "Meshtastic") })
        {
            var same = names.Where(n => PackageStatusSpec.ClassifyApk(n) == role).ToList();
            if (same.Count < 2) continue;
            lines.Add(english
                ? "Source has " + same.Count.ToString(CultureInfo.InvariantCulture) + " " + label + " apps (" + Names(same, 3)
                  + ") — every package takes all of them, but its app list names only the file saved last. Keep one and remove the rest from the source folder."
                : "Folder source ma " + PackageStatusSpec.CountText(same.Count, "aplikacja", "aplikacje", "aplikacji", "", "", false) + " " + label + " (" + Names(same, 3)
                  + ") — każda paczka zabierze wszystkie, a w wymaganiach wersji wpisze tylko plik zapisany najpóźniej. Zostaw jedną, resztę usuń z folderu source.");
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>Pytanie, gdy w source są już inne pliki o tych nazwach (inny rozmiar albo czas zapisu).</summary>
    public static string ConflictQuestion(IReadOnlyList<string>? relativeTargets, bool english)
    {
        var list = (relativeTargets ?? Array.Empty<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        var shown = list.Take(8).Select(t => "• " + t.Replace('/', '\\')).ToList();
        if (list.Count > 8)
        {
            string more = (list.Count - 8).ToString(CultureInfo.InvariantCulture);
            shown.Add(english ? "• … and " + more + " more" : "• … i " + more + " innych");
        }
        string files = string.Join("\n", shown);
        return english
            ? "The source folder already has different files with these names:\n\n" + files +
              "\n\nReplace them with the dragged ones?\n\nYes — replace · No — keep the current ones (the other files are still added) · Cancel — add nothing."
            : "W folderze source są już inne pliki o tych nazwach:\n\n" + files +
              "\n\nZastąpić je przeciągniętymi?\n\nTak — zastąp · Nie — zostaw obecne (pozostałe pliki i tak zostaną dodane) · Anuluj — nie dodawaj niczego.";
    }

    /// <summary>„Kopiuję 2 z 5: teren.mbtiles”.</summary>
    public static string ProgressTitle(int index, int count, string? fileName, bool english) =>
        (english ? "Copying " : "Kopiuję ") + index.ToString(CultureInfo.InvariantCulture)
        + (english ? " of " : " z ") + count.ToString(CultureInfo.InvariantCulture) + ": " + (fileName ?? string.Empty);

    /// <summary>„1,2 GB z 3,4 GB”.</summary>
    public static string ProgressDetail(long done, long total, bool english, CultureInfo? culture = null) =>
        PackageStatusSpec.SizeText(Math.Max(0, done), culture) + (english ? " of " : " z ") + PackageStatusSpec.SizeText(Math.Max(0, total), culture);

    /// <summary>Filtr okna wyboru plików: rozszerzenia, które paczka zabiera, i „Wszystkie pliki”.</summary>
    public static string PickerFilter(bool english)
    {
        string patterns = string.Join(";", PackageStatusSpec.PackagedExtensions.OrderBy(e => e, StringComparer.Ordinal).Select(e => "*" + e));
        return (english ? "Package files" : "Pliki do paczek") + " (" + patterns + ")|" + patterns + "|"
            + (english ? "All files" : "Wszystkie pliki") + " (*.*)|*.*";
    }

    /// <summary>„a, b, c +2”.</summary>
    public static string Names(IEnumerable<string?>? names, int max)
    {
        var list = (names ?? Enumerable.Empty<string?>()).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).ToList();
        if (list.Count <= max) return string.Join(", ", list);
        return string.Join(", ", list.Take(max)) + " +" + (list.Count - max).ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>Granice jednego upuszczenia — wspólne dla kopiowania (SourceDropCopier) i tekstu w dymku.</summary>
internal static class SourceDropLimits
{
    /// <summary>Najwięcej plików przejrzanych z przeciągniętych folderów (np. folder z tysiącami kafelków mapy).</summary>
    public const int MaxFiles = 2000;
}
