using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FieldTakHub.Builder.Services.Shell;

// Podpis paczek stron (etap 4 porządkowania modułu 1). Ten sam układ plików co w paczce .ftak v2, którą aplikacja
// na telefonie sprawdza od początku: lista sum SHA-256 wszystkich plików paczki, podpis Ed25519 tej listy i klucz
// publiczny organizatora. Bez WPF i bez klucza — testowane w FieldTakHub.Builder.Tests.

/// <summary>Pliki podpisu w paczce, lista sum i odcisk klucza.</summary>
internal static class PackageSignatureSpec
{
    public const string ChecksumsEntry = "META-INF/checksums.sha256";
    public const string SignatureEntry = "META-INF/signature.ed25519";
    public const string PublicKeyEntry = "META-INF/publisher.pub";

    /// <summary>Pliki podpisu. Nie ma ich na liście sum — telefon pomija dokładnie te trzy nazwy.</summary>
    public static IReadOnlyList<string> SignatureEntries { get; } = new[] { ChecksumsEntry, SignatureEntry, PublicKeyEntry };

    public static bool IsSignatureEntry(string? name) =>
        name != null && SignatureEntries.Any(s => s.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Lista sum: dla każdego pliku paczki linia „&lt;64 znaki hex&gt;, dwie spacje, &lt;nazwa w paczce&gt;\n”, w kolejności zapisu.
    /// Telefon sprawdza, że każdy plik paczki (poza plikami podpisu) jest na liście i ma tę samą sumę.
    /// </summary>
    public static string ChecksumsText(IEnumerable<(string Name, byte[] Sha256)> entries)
    {
        var sb = new StringBuilder();
        foreach (var (name, hash) in entries)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '\n', '\r' }) >= 0 || name.StartsWith("/", StringComparison.Ordinal) || name.Contains('\\'))
                throw new ArgumentException("Nieprawidłowa nazwa pliku w paczce: " + name);
            if (hash == null || hash.Length != 32)
                throw new ArgumentException("Suma SHA-256 musi mieć 32 bajty: " + name);
            sb.Append(Convert.ToHexString(hash).ToLowerInvariant()).Append("  ").Append(name).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Odcisk klucza: SHA-256 klucza publicznego, 64 znaki hex małymi literami — ten sam liczy telefon.</summary>
    public static string Fingerprint(byte[] publicKey) => Convert.ToHexString(SHA256.HashData(publicKey)).ToLowerInvariant();

    /// <summary>Skrócony odcisk jak w aplikacji na telefonie: pierwsze 16 znaków w grupach po 4, np. „ab12 cd34 ef56 7890”.</summary>
    public static string ShortFingerprint(string? fingerprint)
    {
        string f = (fingerprint ?? string.Empty).Trim().ToLowerInvariant();
        if (f.Length > 16) f = f.Substring(0, 16);
        var groups = new List<string>();
        for (int i = 0; i < f.Length; i += 4) groups.Add(f.Substring(i, Math.Min(4, f.Length - i)));
        return string.Join(" ", groups);
    }

    /// <summary>Nazwa pliku kopii klucza, np. „FieldTakHub-klucz-ab12cd34.fthkey” (początek odcisku odróżnia kopie kluczy).</summary>
    public static string BackupFileName(string? fingerprint)
    {
        string f = (fingerprint ?? string.Empty).Trim().ToLowerInvariant();
        return "FieldTakHub-klucz" + (f.Length >= 8 ? "-" + f.Substring(0, 8) : "") + ".fthkey";
    }

    /// <summary>Opis pod odciskiem na karcie „Podpis paczek”.</summary>
    /// <param name="hasKey">Czy na tym komputerze jest klucz.</param>
    /// <param name="problem">Klucz jest, ale nie da się go odczytać (np. inne konto Windows) — powód albo null.</param>
    public static string CardStatus(bool hasKey, string? problem, bool english)
    {
        if (!string.IsNullOrWhiteSpace(problem))
            return english
                ? "The key on this computer cannot be read by this Windows account, so packages are built without a signature. Load your key backup. (" + problem.Trim() + ")"
                : "Klucza na tym komputerze nie da się odczytać na tym koncie Windows, więc paczki powstaną bez podpisu. Wczytaj kopię klucza. (" + problem.Trim() + ")";
        if (!hasKey)
            return english
                ? "The key is created when you first build packages; then save a backup. Already have a key from another computer? Load it."
                : "Klucz powstanie przy pierwszym budowaniu paczek — potem zapisz jego kopię. Masz już klucz z innego komputera? Wczytaj go.";
        return english
            ? "Builder signs every faction package with this key. The phone shows the same key in the package details. Keep a key backup off this computer — without it, packages from another computer or after reinstalling Windows get a different key."
            : "Builder podpisuje tym kluczem każdą paczkę strony. Telefon pokazuje ten sam odcisk w szczegółach paczki („Podpis: Zgodny · klucz …”). Trzymaj kopię klucza poza tym komputerem — bez niej paczki z innego komputera albo po reinstalacji Windows dostaną inny klucz.";
    }

    /// <summary>Stan wiersza „Podpis paczek” w karcie „Gotowość” (etap 5): klucz jest, powstanie przy budowaniu albo nie da się go odczytać.</summary>
    public static StatusLevel RowLevel(bool hasKey, string? problem) =>
        !string.IsNullOrWhiteSpace(problem) ? StatusLevel.Warning : hasKey ? StatusLevel.Ok : StatusLevel.Info;

    /// <summary>Wartość wiersza „Podpis paczek”: skrócony odcisk klucza albo krótki stan.</summary>
    public static string RowValue(string? fingerprint, bool hasKey, string? problem, bool english)
    {
        if (!string.IsNullOrWhiteSpace(problem)) return english ? "key cannot be read" : "klucz nieczytelny";
        if (!hasKey || string.IsNullOrWhiteSpace(fingerprint)) return english ? "created on first build" : "powstanie przy budowaniu";
        return ShortFingerprint(fingerprint);
    }

    /// <summary>Krótka podpowiedź pod wierszem „Podpis paczek”; pełny opis (<see cref="CardStatus"/>) jest w podpowiedzi myszy.</summary>
    public static string RowHint(bool hasKey, string? problem, bool english)
    {
        if (!string.IsNullOrWhiteSpace(problem))
            return english ? "Packages will be built without a signature. Load your key backup." : "Paczki powstaną bez podpisu. Wczytaj kopię klucza.";
        if (!hasKey)
            return english ? "The key is created on the first build — then save a backup." : "Klucz powstanie przy pierwszym budowaniu — potem zapisz jego kopię.";
        return english
            ? "Every package is signed with this key. Keep a backup off this computer."
            : "Każda paczka jest podpisana tym kluczem. Trzymaj kopię klucza poza tym komputerem.";
    }

    /// <summary>Pytanie przed zastąpieniem klucza innym z kopii.</summary>
    public static string ReplaceKeyQuestion(string currentFingerprint, string newFingerprint, bool english) => english
        ? "Load key " + ShortFingerprint(newFingerprint) + " from the backup?\n\nIt replaces the current key " + ShortFingerprint(currentFingerprint) +
          " (a copy of it stays in the key folder). Phones that already have packages signed with the current key will warn about a changed key on the next package."
        : "Wczytać klucz " + ShortFingerprint(newFingerprint) + " z kopii?\n\nZastąpi obecny klucz " + ShortFingerprint(currentFingerprint) +
          " (jego kopia zostaje w folderze klucza). Telefony, które mają już paczki podpisane obecnym kluczem, ostrzegą przy następnej paczce o zmianie klucza.";

    /// <summary>Dopisek do opisu paczki w oknie „Rozdaj paczkę”.</summary>
    public static string PackageInfo(string? fingerprint, bool english)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            return english ? "Unsigned — rebuild it to sign it." : "Bez podpisu — zbuduj ją ponownie, żeby ją podpisać.";
        return (english ? "Signed with key " : "Podpisana kluczem ") + ShortFingerprint(fingerprint) + ".";
    }

    /// <summary>Stopka plakatu: odcisk klucza, który uczestnik porówna z telefonem. Null dla paczki bez podpisu.</summary>
    public static string? PosterFooter(string? fingerprint, bool english)
    {
        if (string.IsNullOrWhiteSpace(fingerprint)) return null;
        return english
            ? "Packages signed by the organiser — key " + ShortFingerprint(fingerprint) + ". The phone shows the same key in the package details."
            : "Paczki podpisane przez organizatora — klucz " + ShortFingerprint(fingerprint) + ". Telefon pokaże ten sam klucz w szczegółach paczki.";
    }

    /// <summary>Komunikat dla błędu kopii klucza z <c>SigningKeyService</c> (kody FTH-KEY-00x).</summary>
    public static string DescribeKeyError(string? message, bool english)
    {
        string m = message ?? string.Empty;
        if (m.Contains("FTH-KEY-001", StringComparison.Ordinal))
            return english ? "The password must have at least 10 characters." : "Hasło musi mieć co najmniej 10 znaków.";
        if (m.Contains("FTH-KEY-002", StringComparison.Ordinal))
            return english ? "This is not a Field TAK key backup, or its version is not supported." : "To nie jest kopia klucza Field TAK albo jej wersja jest nieobsługiwana.";
        if (m.Contains("FTH-KEY-003", StringComparison.Ordinal))
            return english ? "The key backup is damaged (the fingerprint does not match)." : "Kopia klucza jest uszkodzona (odcisk się nie zgadza).";
        if (m.Contains("FTH-KEY-004", StringComparison.Ordinal))
            return english ? "Wrong password, or the key backup is damaged." : "Złe hasło albo uszkodzona kopia klucza.";
        return m;
    }
}
