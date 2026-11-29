using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services;

/// <summary>Przeciągnięty plik. <paramref name="FromFolder"/> — znaleziony w przeciągniętym folderze, a nie przeciągnięty sam.</summary>
internal sealed record DroppedFile(string Path, bool FromFolder);

/// <summary>Pliki z upuszczonych ścieżek. <paramref name="Truncated"/> — w folderach było więcej plików niż <see cref="SourceDropLimits.MaxFiles"/>.</summary>
internal sealed record DropInput(IReadOnlyList<DroppedFile> Files, bool Truncated);

/// <summary>Plik do rozłożenia: skąd, dokąd, folder w source, rozmiar, czy przenieść i czy zastępuje inny plik.</summary>
/// <param name="Move">Plik już leży w folderze source (np. przeciągnięty z Eksploratora na kartę strony) — zmienia tylko podfolder.</param>
/// <param name="Conflict">W miejscu docelowym jest już inny plik o tej nazwie.</param>
internal sealed record DropStep(string SourcePath, string TargetPath, string Folder, DropKind Kind, long Size, bool Move, bool Conflict);

/// <summary>Kroki do wykonania i pliki, których nie trzeba albo nie da się dodać.</summary>
internal sealed record DropPlan(IReadOnlyList<DropStep> Steps, IReadOnlyList<DropItem> Unchanged);

/// <summary>Postęp kopiowania: który plik z ilu i ile bajtów ze wszystkich.</summary>
internal sealed record DropProgress(int Index, int Count, string FileName, long Done, long Total);

/// <summary>
/// Rozkładanie plików przeciągniętych na ekran generatora paczek (etap 6) do podfolderów source według
/// <see cref="SourceDropSpec"/>. Bez WPF — testowane w FieldTakHub.Builder.Tests.
/// Oryginały zostają na miejscu (kopia). Plik przeciągnięty z samego folderu source zmienia tylko podfolder;
/// pliki source znalezione w przeciągniętym folderze zostają, gdzie są. Kopia powstaje najpierw jako
/// „.nazwa.fthpart” obok celu: przegląd folderu source pomija nazwy od kropki, a paczka — rozszerzenie .fthpart,
/// więc niedokończona kopia nigdzie się nie liczy. Kopia ma czas zapisu oryginału, jak w Eksploratorze.
/// </summary>
internal static class SourceDropCopier
{
    private const int BufferSize = 1 << 20;

    /// <summary>
    /// Pliki z upuszczonych ścieżek; z folderów — wszystkie pliki z podfolderami, bez ukrytych i systemowych
    /// i bez folderów z <paramref name="skipFolders"/> (np. out\ z gotowymi paczkami).
    /// </summary>
    public static DropInput ExpandPaths(IEnumerable<string?>? paths, IEnumerable<string?>? skipFolders = null, CancellationToken token = default)
    {
        var files = new List<DroppedFile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = (skipFolders ?? Enumerable.Empty<string?>())
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => Path.GetFullPath(f!))
            .ToList();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
        };
        bool truncated = false;
        foreach (string? raw in paths ?? Enumerable.Empty<string?>())
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string path;
            try
            {
                path = Path.GetFullPath(raw);
            }
            catch (Exception)
            {
                continue;
            }

            if (File.Exists(path))
            {
                if (seen.Add(path)) files.Add(new DroppedFile(path, false));
                continue;
            }
            if (!Directory.Exists(path) || skipped.Any(s => IsSameOrInside(path, s))) continue;
            try
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", options))
                {
                    token.ThrowIfCancellationRequested();
                    if (skipped.Any(s => IsSameOrInside(file, s))) continue;
                    if (files.Count >= SourceDropLimits.MaxFiles)
                    {
                        truncated = true;
                        break;
                    }
                    if (seen.Add(file)) files.Add(new DroppedFile(file, true));
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // Folder niedostępny w trakcie przeglądania — zostaje to, co już znaleziono.
            }
        }
        return new DropInput(files, truncated);
    }

    /// <summary>
    /// Plan: do którego folderu trafia każdy plik, które już tam są (ten sam rozmiar i czas zapisu), które zastąpiłyby
    /// inny plik o tej nazwie i których paczka nie zabierze. <paramref name="sideSlug"/> — strona z karty, na którą
    /// upuszczono pliki (null — wspólne pliki).
    /// </summary>
    public static DropPlan Plan(IEnumerable<DroppedFile>? files, string sourceDir, string? sideSlug, CancellationToken token = default)
    {
        string root = Path.GetFullPath(sourceDir);
        var steps = new List<DropStep>();
        var unchanged = new List<DropItem>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files ?? Enumerable.Empty<DroppedFile>())
        {
            token.ThrowIfCancellationRequested();
            string full = Path.GetFullPath(file.Path);
            string name = Path.GetFileName(full);
            if (string.IsNullOrEmpty(name)) continue;
            var kind = SourceDropSpec.Classify(name);
            bool inSource = IsSameOrInside(full, root);

            if (inSource && file.FromFolder)
            {
                // Folder przeciągnięty z samego source (albo zawierający source): pliki zostają, gdzie są.
                string current = Path.GetRelativePath(root, Path.GetDirectoryName(full) ?? root).Replace('\\', '/');
                unchanged.Add(new DropItem(name, current == "." ? "" : current, DropOutcome.AlreadyThere, kind));
                continue;
            }

            string? folder = SourceDropSpec.TargetFolder(kind, sideSlug);
            if (folder == null)
            {
                unchanged.Add(new DropItem(name, "", DropOutcome.Skipped, kind));
                continue;
            }

            string target = Path.GetFullPath(Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar), name));
            if (!IsSameOrInside(target, root))
            {
                unchanged.Add(new DropItem(name, "", DropOutcome.Skipped, kind));
                continue;
            }
            if (string.Equals(full, target, StringComparison.OrdinalIgnoreCase))
            {
                unchanged.Add(new DropItem(name, folder, DropOutcome.AlreadyThere, kind));
                continue;
            }
            if (!targets.Add(target))
            {
                // Dwa przeciągnięte pliki o tej samej nazwie do jednego folderu — zostaje pierwszy.
                unchanged.Add(new DropItem(name, folder, DropOutcome.SameName, kind));
                continue;
            }

            var info = new FileInfo(full);
            if (!info.Exists) continue;
            bool conflict = false;
            if (File.Exists(target))
            {
                var existing = new FileInfo(target);
                if (existing.Length == info.Length && existing.LastWriteTimeUtc == info.LastWriteTimeUtc)
                {
                    unchanged.Add(new DropItem(name, folder, DropOutcome.AlreadyThere, kind));
                    continue;
                }
                conflict = true;
            }
            steps.Add(new DropStep(full, target, folder, kind, info.Length, inSource, conflict));
        }
        return new DropPlan(steps, unchanged);
    }

    /// <summary>
    /// Kopiuje (albo przenosi) pliki z planu. Pliki w konflikcie — tylko gdy <paramref name="replaceConflicts"/>,
    /// inaczej zostaje obecna wersja. Po anulowaniu pozostałe pliki mają wynik <see cref="DropOutcome.Canceled"/>,
    /// a przerwana kopia znika.
    /// </summary>
    public static IReadOnlyList<DropItem> Execute(DropPlan plan, bool replaceConflicts, IProgress<DropProgress>? progress, CancellationToken token)
    {
        var results = new List<DropItem>(plan.Unchanged);
        var todo = new List<DropStep>();
        foreach (var step in plan.Steps)
        {
            if (step.Conflict && !replaceConflicts)
                results.Add(new DropItem(Path.GetFileName(step.TargetPath), step.Folder, DropOutcome.KeptExisting, step.Kind));
            else
                todo.Add(step);
        }

        long total = todo.Where(s => !s.Move).Sum(s => s.Size);
        long done = 0;
        for (int index = 0; index < todo.Count; index++)
        {
            var step = todo[index];
            string name = Path.GetFileName(step.TargetPath);
            if (token.IsCancellationRequested)
            {
                results.Add(new DropItem(name, step.Folder, DropOutcome.Canceled, step.Kind));
                continue;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(step.TargetPath) ?? step.TargetPath);
                if (step.Move)
                {
                    File.Move(step.SourcePath, step.TargetPath, overwrite: step.Conflict);
                    results.Add(new DropItem(name, step.Folder, DropOutcome.Moved, step.Kind));
                    continue;
                }

                int position = index + 1;
                long fileStart = done;
                var lastReport = DateTime.MinValue;
                progress?.Report(new DropProgress(position, todo.Count, name, done, total));
                try
                {
                    CopyFile(step, copied =>
                    {
                        done += copied;
                        var now = DateTime.UtcNow;
                        if ((now - lastReport).TotalMilliseconds < 120) return;
                        lastReport = now;
                        progress?.Report(new DropProgress(position, todo.Count, name, done, total));
                    }, token);
                }
                catch
                {
                    // Plik z błędem liczy się do postępu w całości — pasek i tak dochodzi do końca.
                    done = fileStart + step.Size;
                    throw;
                }
                results.Add(new DropItem(name, step.Folder, step.Conflict ? DropOutcome.Replaced : DropOutcome.Copied, step.Kind));
            }
            catch (OperationCanceledException)
            {
                results.Add(new DropItem(name, step.Folder, DropOutcome.Canceled, step.Kind));
            }
            catch (Exception ex)
            {
                results.Add(new DropItem(name, step.Folder, DropOutcome.Failed, step.Kind, ex.Message));
            }
        }
        return results;
    }

    /// <summary>Kopia przez plik tymczasowy obok celu; po błędzie albo anulowaniu plik tymczasowy znika.</summary>
    private static void CopyFile(DropStep step, Action<long> copied, CancellationToken token)
    {
        string directory = Path.GetDirectoryName(step.TargetPath) ?? ".";
        string temp = Path.Combine(directory, "." + Path.GetFileName(step.TargetPath) + ".fthpart");
        try
        {
            using (var input = new FileStream(step.SourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, BufferSize, FileOptions.SequentialScan))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    copied(read);
                }
            }
            File.SetLastWriteTimeUtc(temp, File.GetLastWriteTimeUtc(step.SourcePath));
            File.Move(temp, step.TargetPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception)
            {
                // Nie da się usunąć — zostaje plik .fthpart, którego ani przegląd source, ani paczka nie biorą.
            }
            throw;
        }
    }

    /// <summary>Czy ścieżka to <paramref name="folder"/> albo coś w jego środku (bez rozróżniania wielkości liter, jak w Windows).</summary>
    internal static bool IsSameOrInside(string path, string folder)
    {
        string p = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        string f = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (string.Equals(p, f, StringComparison.OrdinalIgnoreCase)) return true;
        return p.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
