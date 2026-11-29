using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services;

/// <summary>Podpis paczek stron kluczem organizatora (<see cref="SigningKeyService"/>) — etap 4.</summary>
internal sealed class PackageSigner
{
    private readonly Func<byte[], (byte[] Signature, byte[] PublicKey)> _sign;

    /// <param name="fingerprint">Odcisk klucza publicznego (64 znaki hex).</param>
    /// <param name="sign">Podpis Ed25519 danych: 64 bajty podpisu i 32 bajty klucza publicznego. Testy podają tu klucz tymczasowy.</param>
    internal PackageSigner(string fingerprint, Func<byte[], (byte[] Signature, byte[] PublicKey)> sign)
    {
        Fingerprint = fingerprint;
        _sign = sign;
    }

    /// <summary>Odcisk klucza (64 znaki hex) — ten sam pokazuje telefon w szczegółach paczki.</summary>
    public string Fingerprint { get; }

    /// <summary>Klucz organizatora z tego komputera; przy pierwszym użyciu Builder go tworzy. Null i powód, gdy klucza nie da się użyć.</summary>
    public static PackageSigner? TryCreate(out string problem)
    {
        try
        {
            var keys = new SigningKeyService();
            // Próbny podpis: klucz da się odczytać (DPAPI tego użytkownika Windows) i podpis ma właściwy rozmiar.
            var (signature, publicKey, fingerprint) = keys.Sign("Field TAK Hub"u8);
            if (signature.Length != 64 || publicKey.Length != 32)
                throw new CryptographicException("Nieprawidłowy klucz Ed25519.");
            problem = "";
            return new PackageSigner(fingerprint, data =>
            {
                var (sig, pub, _) = keys.Sign(data);
                return (sig, pub);
            });
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return null;
        }
    }

    public (byte[] Signature, byte[] PublicKey) Sign(byte[] data) => _sign(data);
}

/// <summary>
/// Zapis plików paczki .ftak z sumą SHA-256 liczoną w trakcie zapisu, a na końcu pliki podpisu
/// (<see cref="PackageSignatureSpec"/>). Pilnuje też, żeby nazwa nie powtórzyła się w paczce — np. opord.html
/// z folderu source nie trafi obok rozkazu strony (telefon czytałby wtedy jeden z dwóch plików o tej samej nazwie).
/// </summary>
internal sealed class FtakArchiveWriter
{
    private readonly ZipArchive _zip;
    private readonly List<(string Name, byte[] Sha256)> _entries = new();
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);

    public FtakArchiveWriter(ZipArchive zip) => _zip = zip;

    /// <summary>Fałsz, gdy plik o tej nazwie już jest w paczce albo nazwa należy do plików podpisu.</summary>
    public bool CanAdd(string name) =>
        !string.IsNullOrEmpty(name) && !PackageSignatureSpec.IsSignatureEntry(name) && !_names.Contains(name);

    public bool Add(string name, byte[] content, CompressionLevel level)
    {
        using var stream = new MemoryStream(content, writable: false);
        return Add(name, stream, level);
    }

    public bool Add(string name, Stream content, CompressionLevel level)
    {
        if (!CanAdd(name)) return false;
        var entry = _zip.CreateEntry(name, level);
        using (var target = entry.Open())
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = content.Read(buffer, 0, buffer.Length)) > 0)
            {
                target.Write(buffer, 0, read);
                hash.AppendData(buffer, 0, read);
            }
            _entries.Add((name, hash.GetHashAndReset()));
        }
        _names.Add(name);
        return true;
    }

    /// <summary>Lista sum wszystkich zapisanych plików, jej podpis Ed25519 i klucz publiczny. Zwraca odcisk klucza.</summary>
    public string WriteSignature(Func<byte[], (byte[] Signature, byte[] PublicKey)> sign)
    {
        byte[] checksums = Encoding.UTF8.GetBytes(PackageSignatureSpec.ChecksumsText(_entries));
        var (signature, publicKey) = sign(checksums);
        if (signature == null || signature.Length != 64 || publicKey == null || publicKey.Length != 32)
            throw new CryptographicException("Nieprawidłowy podpis Ed25519 (oczekiwano 64 bajtów podpisu i 32 bajtów klucza).");
        WriteRaw(PackageSignatureSpec.ChecksumsEntry, checksums);
        WriteRaw(PackageSignatureSpec.SignatureEntry, Encoding.ASCII.GetBytes(Convert.ToBase64String(signature)));
        WriteRaw(PackageSignatureSpec.PublicKeyEntry, Encoding.ASCII.GetBytes(Convert.ToBase64String(publicKey)));
        return PackageSignatureSpec.Fingerprint(publicKey);
    }

    private void WriteRaw(string name, byte[] bytes)
    {
        var entry = _zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>
    /// Odcisk klucza, którym podpisano paczkę (META-INF/publisher.pub), albo null dla paczki bez podpisu.
    /// Nie sprawdza podpisu — to robi telefon; tu chodzi o to, co pokazać w oknie „Rozdaj paczkę” i na plakacie.
    /// </summary>
    public static string? ReadFingerprint(string? ftakPath)
    {
        if (string.IsNullOrWhiteSpace(ftakPath) || !File.Exists(ftakPath)) return null;
        try
        {
            using var zip = ZipFile.OpenRead(ftakPath);
            var entry = zip.GetEntry(PackageSignatureSpec.PublicKeyEntry);
            if (entry == null || entry.Length > 1024) return null;
            using var reader = new StreamReader(entry.Open(), Encoding.ASCII);
            byte[] publicKey = Convert.FromBase64String(reader.ReadToEnd().Trim());
            return publicKey.Length == 32 ? PackageSignatureSpec.Fingerprint(publicKey) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
