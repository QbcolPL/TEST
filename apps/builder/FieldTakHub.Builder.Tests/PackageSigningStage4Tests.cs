using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using NSec.Cryptography;
using Xunit;
using SystemSha256 = System.Security.Cryptography.SHA256;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Generator paczek .ftak, etap 4: podpis paczek stron kluczem Ed25519 organizatora w układzie, który sprawdza
/// aplikacja na telefonie (FtakReader.kt, verifySignature). Testy używają klucza tymczasowego — nigdy klucza z tego komputera.
/// </summary>
public class PackageSigningStage4Tests
{
    // ── Format listy sum i odcisku — ten sam co w aplikacji Android ──

    [Fact]
    public void ChecksumsListHasOneLinePerFileInWriteOrder()
    {
        byte[] a = SystemSha256.HashData(Encoding.UTF8.GetBytes("a"));
        byte[] b = SystemSha256.HashData(Encoding.UTF8.GetBytes("b"));
        string text = PackageSignatureSpec.ChecksumsText(new[] { ("config.json", a), ("maps/Łódź teren.kmz", b) });

        Assert.Equal(
            "ca978112ca1bbdcafac231b39a23dc4da786eff8147c4e72b9807785afee48bb  config.json\n" +
            "3e23e8160039594a33894f6564e1b1348bbd7a0088d42c4acb73eeaed59c009d  maps/Łódź teren.kmz\n", text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/config.json")]
    [InlineData("maps\\teren.kmz")]
    [InlineData("zla\nnazwa.kml")]
    public void ChecksumsListRejectsNamesThePhoneWouldReadDifferently(string name)
    {
        Assert.Throws<ArgumentException>(() => PackageSignatureSpec.ChecksumsText(new[] { (name, new byte[32]) }));
    }

    [Fact]
    public void ChecksumsListRejectsAHashOfWrongLength()
    {
        Assert.Throws<ArgumentException>(() => PackageSignatureSpec.ChecksumsText(new[] { ("config.json", new byte[31]) }));
    }

    [Fact]
    public void FingerprintIsSha256OfThePublicKeyInLowercaseHex()
    {
        byte[] pub = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        string fp = PackageSignatureSpec.Fingerprint(pub);
        Assert.Equal(64, fp.Length);
        Assert.Equal(Convert.ToHexString(SystemSha256.HashData(pub)).ToLowerInvariant(), fp);
    }

    [Theory]
    [InlineData("2d1fe84656a8606c47b7c19ec62caff86b488328f8e8a80fe433840ac799cbb7", "2d1f e846 56a8 606c")]
    [InlineData("2D1FE84656A8606C47B7", "2d1f e846 56a8 606c")]
    [InlineData("2d1fe8", "2d1f e8")]
    [InlineData(null, "")]
    public void ShortFingerprintLooksLikeOnThePhone(string? fingerprint, string expected)
    {
        // Telefon: fingerprint.take(16).chunked(4).joinToString(" ") (SignatureInfo.shortFingerprint).
        Assert.Equal(expected, PackageSignatureSpec.ShortFingerprint(fingerprint));
    }

    // ── Zapis paczki z podpisem ──

    [Fact]
    public void SignedPackagePassesThePhoneCheck()
    {
        using var key = NewKey();
        string path = TempFile();
        try
        {
            string fingerprint = WritePackage(path, key, new Dictionary<string, byte[]>
            {
                ["config.json"] = Encoding.UTF8.GetBytes("{\"schemaVersion\":\"3.0\"}"),
                ["manifest.json"] = Encoding.UTF8.GetBytes("{\"schemaVersion\":\"3.0\"}"),
                ["opord.html"] = Encoding.UTF8.GetBytes("<html>OPORD</html>"),
                ["apk/ATAK-CIV-5.6.0.apk"] = new byte[200_000],
                ["maps/Łódź teren.kmz"] = new byte[] { 4, 4, 4, 4 }
            });

            Assert.Null(PhoneCheck(path, out string? phoneFingerprint));
            Assert.Equal(fingerprint, phoneFingerprint);
            Assert.Equal(PackageSignatureSpec.Fingerprint(key.PublicKey.Export(KeyBlobFormat.RawPublicKey)), fingerprint);
            Assert.Equal(fingerprint, FtakArchiveWriter.ReadFingerprint(path));

            using var zip = ZipFile.OpenRead(path);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Equal(PackageSignatureSpec.SignatureEntries, names.Skip(names.Count - 3));
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ChangedOrAddedFileFailsThePhoneCheck()
    {
        using var key = NewKey();
        string path = TempFile();
        string changed = TempFile();
        string added = TempFile();
        try
        {
            WritePackage(path, key, new Dictionary<string, byte[]>
            {
                ["config.json"] = Encoding.UTF8.GetBytes("{}"),
                ["maps/teren.kmz"] = new byte[] { 1, 2, 3 }
            });
            CopyPackage(path, changed, (name, bytes) => name == "maps/teren.kmz" ? new byte[] { 9, 9, 9 } : bytes, extra: null);
            CopyPackage(path, added, (_, bytes) => bytes, extra: ("datapackage/obcy.zip", new byte[] { 7 }));

            Assert.Null(PhoneCheck(path, out _));
            Assert.Equal("Zmieniony plik: maps/teren.kmz", PhoneCheck(changed, out _));
            Assert.Equal("Plik spoza podpisu: datapackage/obcy.zip", PhoneCheck(added, out _));
        }
        finally
        {
            File.Delete(path);
            File.Delete(changed);
            File.Delete(added);
        }
    }

    [Fact]
    public void WriterKeepsOneFileForEachNameAndNeverWritesSignatureFilesAsContent()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var writer = new FtakArchiveWriter(zip);
            Assert.True(writer.Add("opord.html", new byte[] { 1 }, CompressionLevel.Optimal));
            // opord.html z folderu source — zostaje rozkaz Buildera (telefon szuka nazw bez rozróżniania wielkości liter).
            Assert.False(writer.CanAdd("OPORD.html"));
            Assert.False(writer.Add("opord.html", new byte[] { 2 }, CompressionLevel.Optimal));
            foreach (string name in PackageSignatureSpec.SignatureEntries) Assert.False(writer.CanAdd(name));
            Assert.False(writer.CanAdd("meta-inf/PUBLISHER.pub"));
        }
        stream.Position = 0;
        using var read = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Equal(new[] { "opord.html" }, read.Entries.Select(e => e.FullName));
    }

    [Fact]
    public void SignatureOfWrongSizeIsRefused()
    {
        using var stream = new MemoryStream();
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var writer = new FtakArchiveWriter(zip);
        writer.Add("config.json", new byte[] { 1 }, CompressionLevel.Optimal);
        Assert.ThrowsAny<Exception>(() => writer.WriteSignature(_ => (new byte[10], new byte[32])));
    }

    [Fact]
    public void UnsignedPackageHasNoFingerprint()
    {
        string path = TempFile();
        try
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                new FtakArchiveWriter(zip).Add("config.json", new byte[] { 1 }, CompressionLevel.Optimal);

            Assert.Null(FtakArchiveWriter.ReadFingerprint(path));
            Assert.Null(FtakArchiveWriter.ReadFingerprint(path + ".brak"));
            Assert.Null(FtakArchiveWriter.ReadFingerprint(null));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SignerFromADelegateSignsWithTheGivenKey()
    {
        using var key = NewKey();
        byte[] pub = key.PublicKey.Export(KeyBlobFormat.RawPublicKey);
        var signer = new PackageSigner(PackageSignatureSpec.Fingerprint(pub), data => (SignatureAlgorithm.Ed25519.Sign(key, data), pub));
        byte[] message = Encoding.UTF8.GetBytes("Field TAK Hub");
        var (signature, publicKey) = signer.Sign(message);
        Assert.True(SignatureAlgorithm.Ed25519.Verify(PublicKey.Import(SignatureAlgorithm.Ed25519, publicKey, KeyBlobFormat.RawPublicKey), message, signature));
    }

    // ── Teksty: karta „Podpis paczek”, okno „Rozdaj paczkę”, plakat ──

    [Fact]
    public void CardDescribesEachKeyState()
    {
        Assert.Contains("pierwszym budowaniu", PackageSignatureSpec.CardStatus(false, null, english: false));
        Assert.Contains("„Podpis: Zgodny · klucz …”", PackageSignatureSpec.CardStatus(true, null, english: false));
        string unreadable = PackageSignatureSpec.CardStatus(true, "Key not valid for use in specified state.", english: false);
        Assert.Contains("bez podpisu", unreadable);
        Assert.Contains("Key not valid", unreadable);
        foreach (bool hasKey in new[] { true, false })
            Assert.DoesNotContain("ą", PackageSignatureSpec.CardStatus(hasKey, null, english: true));
    }

    [Fact]
    public void PackageInfoAndPosterShowTheShortFingerprint()
    {
        const string fp = "2d1fe84656a8606c47b7c19ec62caff86b488328f8e8a80fe433840ac799cbb7";
        Assert.Equal("Podpisana kluczem 2d1f e846 56a8 606c.", PackageSignatureSpec.PackageInfo(fp, english: false));
        Assert.Contains("zbuduj ją ponownie", PackageSignatureSpec.PackageInfo(null, english: false));
        Assert.Contains("2d1f e846 56a8 606c", PackageSignatureSpec.PosterFooter(fp, english: false));
        Assert.Contains("2d1f e846 56a8 606c", PackageSignatureSpec.PosterFooter(fp, english: true));
        Assert.Null(PackageSignatureSpec.PosterFooter(null, english: false));
        Assert.Null(PackageSignatureSpec.PosterFooter(" ", english: true));
    }

    [Fact]
    public void ReplacingTheKeyNamesBothKeys()
    {
        string question = PackageSignatureSpec.ReplaceKeyQuestion(new string('a', 64), new string('b', 64), english: false);
        Assert.Contains("aaaa aaaa aaaa aaaa", question);
        Assert.Contains("bbbb bbbb bbbb bbbb", question);
    }

    [Theory]
    [InlineData("FTH-KEY-001: backup password must contain at least 10 characters.", "co najmniej 10 znaków")]
    [InlineData("FTH-KEY-002: unsupported publisher key backup.", "nie jest kopia klucza")]
    [InlineData("FTH-KEY-003: backup fingerprint mismatch.", "uszkodzona")]
    [InlineData("FTH-KEY-004: wrong password or damaged backup.", "Złe hasło")]
    public void KeyBackupErrorsAreExplained(string error, string expected)
    {
        Assert.Contains(expected, PackageSignatureSpec.DescribeKeyError(error, english: false), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BackupFileNameStartsWithTheFingerprint()
    {
        Assert.Equal("FieldTakHub-klucz-2d1fe846.fthkey", PackageSignatureSpec.BackupFileName("2D1FE84656A8606C"));
        Assert.Equal("FieldTakHub-klucz.fthkey", PackageSignatureSpec.BackupFileName(null));
    }

    [Fact]
    public void BackupFingerprintIsReadWithoutThePassword()
    {
        string path = TempFile();
        try
        {
            File.WriteAllText(path, "{\"schema\":\"fieldtak.publisher-key-backup\",\"version\":1,\"fingerprint\":\"abc123\"}");
            Assert.Equal("abc123", SigningKeyService.BackupFingerprint(path));
            File.WriteAllText(path, "{\"schema\":\"inny-plik\",\"fingerprint\":\"abc123\"}");
            Assert.Null(SigningKeyService.BackupFingerprint(path));
            File.WriteAllText(path, "to nie jest JSON");
            Assert.Null(SigningKeyService.BackupFingerprint(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ── Pomocnicze ──

    private static Key NewKey() => Key.Create(SignatureAlgorithm.Ed25519);

    private static string TempFile() => Path.Combine(Path.GetTempPath(), "fth-stage4-" + Guid.NewGuid().ToString("N") + ".ftak");

    /// <summary>Paczka jak z Buildera: pliki przez <see cref="FtakArchiveWriter"/>, na końcu podpis. Zwraca odcisk klucza.</summary>
    private static string WritePackage(string path, Key key, IReadOnlyDictionary<string, byte[]> files)
    {
        byte[] pub = key.PublicKey.Export(KeyBlobFormat.RawPublicKey);
        var signer = new PackageSigner(PackageSignatureSpec.Fingerprint(pub), data => (SignatureAlgorithm.Ed25519.Sign(key, data), pub));
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8);
        var writer = new FtakArchiveWriter(zip);
        foreach (var file in files)
        {
            using var content = new MemoryStream(file.Value, writable: false);
            Assert.True(writer.Add(file.Key, content, CompressionLevel.Fastest));
        }
        return writer.WriteSignature(signer.Sign);
    }

    /// <summary>Kopia paczki ze zmienioną treścią plików albo jednym plikiem więcej (podpis zostaje stary).</summary>
    private static void CopyPackage(string from, string to, Func<string, byte[], byte[]> content, (string Name, byte[] Bytes)? extra)
    {
        using var source = ZipFile.OpenRead(from);
        using var fs = new FileStream(to, FileMode.Create, FileAccess.Write);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8);
        foreach (var entry in source.Entries)
        {
            byte[] bytes = ReadAll(entry);
            using var target = zip.CreateEntry(entry.FullName).Open();
            byte[] output = content(entry.FullName, bytes);
            target.Write(output, 0, output.Length);
        }
        if (extra is { } add)
        {
            using var target = zip.CreateEntry(add.Name).Open();
            target.Write(add.Bytes, 0, add.Bytes.Length);
        }
    }

    /// <summary>
    /// Te same reguły co FtakParser.verifySignature w aplikacji Android: podpis Ed25519 listy sum, każdy plik paczki
    /// (poza trzema plikami podpisu) na liście i z tą samą sumą. Zwraca null albo komunikat telefonu.
    /// </summary>
    private static string? PhoneCheck(string path, out string? fingerprint)
    {
        fingerprint = null;
        using var zip = ZipFile.OpenRead(path);
        var entries = zip.Entries.Where(e => !e.FullName.EndsWith("/", StringComparison.Ordinal))
            .ToDictionary(e => e.FullName.Replace('\\', '/').TrimStart('/'), e => e);
        if (!entries.TryGetValue(PackageSignatureSpec.ChecksumsEntry, out var checksEntry)) return "Brak listy sum kontrolnych (META-INF/checksums.sha256).";
        byte[] checks = ReadAll(checksEntry);
        byte[]? sig = entries.TryGetValue(PackageSignatureSpec.SignatureEntry, out var s) ? Convert.FromBase64String(Encoding.ASCII.GetString(ReadAll(s)).Trim()) : null;
        byte[]? pub = entries.TryGetValue(PackageSignatureSpec.PublicKeyEntry, out var p) ? Convert.FromBase64String(Encoding.ASCII.GetString(ReadAll(p)).Trim()) : null;
        if (sig == null || sig.Length != 64 || pub == null || pub.Length != 32) return "Brak lub uszkodzony podpis wydawcy.";
        if (!SignatureAlgorithm.Ed25519.Verify(PublicKey.Import(SignatureAlgorithm.Ed25519, pub, KeyBlobFormat.RawPublicKey), checks, sig))
            return "Podpis nie zgadza się z zawartością — paczkę zmieniono po podpisaniu.";

        var listed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string raw in Encoding.UTF8.GetString(checks).Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Trim().Length == 0) continue;
            int split = line.IndexOf("  ", StringComparison.Ordinal);
            if (split != 64) return "Uszkodzona linia listy sum kontrolnych.";
            listed[line.Substring(split + 2)] = line.Substring(0, 64).ToLowerInvariant();
        }
        foreach (string name in entries.Keys)
        {
            if (PackageSignatureSpec.SignatureEntries.Contains(name)) continue;
            if (!listed.ContainsKey(name)) return "Plik spoza podpisu: " + name;
        }
        foreach (var (name, hash) in listed)
        {
            if (!entries.TryGetValue(name, out var entry)) return "Brak podpisanego pliku: " + name;
            if (Convert.ToHexString(SystemSha256.HashData(ReadAll(entry))).ToLowerInvariant() != hash) return "Zmieniony plik: " + name;
        }
        fingerprint = Convert.ToHexString(SystemSha256.HashData(pub)).ToLowerInvariant();
        return null;
    }

    private static byte[] ReadAll(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
