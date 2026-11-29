using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services;

/// <summary>
/// Skrót wejścia i koniec ważności (config.json) oraz odcisk podpisu odczytane z gotowej paczki .ftak.
/// <paramref name="ExpiresLocal"/> null — paczka nie wygasa.
/// </summary>
internal sealed record BuiltPackageInfo(string? BuildInput, string? SignatureFingerprint, DateTime? ExpiresLocal = null);

/// <summary>
/// Odczyt z dysku do karty „Paczki stron” (etap 5): znaczniki treści plików z folderu source i zapisanego rozkazu
/// OPORD oraz skrót wejścia i podpis z gotowej paczki. Wyniki zostają w pamięci, dopóki plik się nie zmieni
/// (ten sam rozmiar i czas zapisu) — przegląd folderu co kilka sekund nie czyta plików od nowa.
/// </summary>
internal static class PackageFreshness
{
    /// <summary>
    /// Pliki do tej wielkości Builder porównuje po treści (SHA-256), większe — po rozmiarze i czasie zapisu.
    /// Dzięki temu np. rozkaz zapisywany ponownie przy Ctrl+S bez zmian nie oznacza paczki jako nieaktualnej.
    /// </summary>
    private const long ContentHashLimit = 4L * 1024 * 1024;

    private static readonly ConcurrentDictionary<string, (long Size, long Ticks, string Stamp)> StampCache =
        new ConcurrentDictionary<string, (long Size, long Ticks, string Stamp)>(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, (long Size, long Ticks, BuiltPackageInfo Info)> PackageCache =
        new ConcurrentDictionary<string, (long Size, long Ticks, BuiltPackageInfo Info)>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Znacznik treści pliku: „sha256:…” dla małych plików, „size:…|time:…” dla dużych albo zablokowanych.</summary>
    public static string Stamp(string fullPath, long size, DateTime lastWriteUtc)
    {
        long ticks = lastWriteUtc.Ticks;
        if (StampCache.TryGetValue(fullPath, out var cached) && cached.Size == size && cached.Ticks == ticks) return cached.Stamp;

        string bySizeAndTime = "size:" + size.ToString(CultureInfo.InvariantCulture) + "|time:" + ticks.ToString(CultureInfo.InvariantCulture);
        if (size > ContentHashLimit)
        {
            StampCache[fullPath] = (size, ticks, bySizeAndTime);
            return bySizeAndTime;
        }
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            string stamp = "sha256:" + Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            StampCache[fullPath] = (size, ticks, stamp);
            return stamp;
        }
        catch (Exception)
        {
            return bySizeAndTime; // plik zajęty — bez zapamiętania, następny przegląd spróbuje znowu
        }
    }

    /// <summary>
    /// Znacznik rozkazu OPORD strony zapisywanego przy każdej zmianie w generatorze OPORD
    /// (%LOCALAPPDATA%\FieldTakHub\opord_&lt;strona&gt;.json) albo „-”, gdy rozkazu jeszcze nie zapisano.
    /// </summary>
    public static string OpordStamp(string? sideName)
    {
        try
        {
            string slug = TacticalConfigPanel.SanitizeFileName(sideName ?? string.Empty).ToLowerInvariant();
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FieldTakHub", "opord_" + slug + ".json");
            var info = new FileInfo(path);
            if (!info.Exists) return "-";
            return Stamp(info.FullName, info.Length, info.LastWriteTimeUtc);
        }
        catch (Exception)
        {
            return "-";
        }
    }

    /// <summary>Skrót wejścia i ważność z config.json oraz odcisk podpisu z gotowej paczki; null — paczki nie da się odczytać (np. w trakcie zapisu).</summary>
    public static BuiltPackageInfo? ReadPackage(string? ftakPath)
    {
        if (string.IsNullOrWhiteSpace(ftakPath)) return null;
        try
        {
            var file = new FileInfo(ftakPath);
            if (!file.Exists) return null;
            long ticks = file.LastWriteTimeUtc.Ticks;
            if (PackageCache.TryGetValue(file.FullName, out var cached) && cached.Size == file.Length && cached.Ticks == ticks) return cached.Info;

            string? input = null;
            DateTime? expires = null;
            using (var zip = ZipFile.OpenRead(file.FullName))
            {
                var entry = zip.GetEntry("config.json") ?? zip.GetEntry("manifest.json");
                if (entry != null && entry.Length <= 8L * 1024 * 1024)
                {
                    using var stream = entry.Open();
                    using var doc = JsonDocument.Parse(stream);
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        if (root.TryGetProperty(PackageInputSpec.JsonKey, out var value) && value.ValueKind == JsonValueKind.String)
                            input = value.GetString();
                        expires = ExpiryOf(root);
                    }
                }
            }
            var info = new BuiltPackageInfo(input, FtakArchiveWriter.ReadFingerprint(file.FullName), expires);
            PackageCache[file.FullName] = (file.Length, ticks, info);
            return info;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Koniec ważności paczki z config.json (pola „neverExpires” i „expiresAt”, które sprawdza telefon); null — paczka nie wygasa
    /// albo nie da się tego odczytać.
    /// </summary>
    private static DateTime? ExpiryOf(JsonElement root)
    {
        if (root.TryGetProperty("neverExpires", out var never) && never.ValueKind == JsonValueKind.True) return null;
        if (!root.TryGetProperty("expiresAt", out var at) || at.ValueKind != JsonValueKind.String) return null;
        return DateTimeOffset.TryParse(at.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when)
            ? when.LocalDateTime
            : null;
    }
}
