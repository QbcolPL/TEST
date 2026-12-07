using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace FieldTakHub.Builder.Services.Shell;

// Ekran generatora paczek po przebudowie (etap 5 porządkowania modułu 1): sekcje „Wydarzenie”, „Strony konfliktu”
// i „Pliki wspólne”, a po prawej „Gotowość” i „Paczki stron”. Tu są reguły bez WPF — testowane w FieldTakHub.Builder.Tests.

/// <summary>
/// Skrót tego, z czego powstaje paczka strony: ustawienia strony, nazwa wydarzenia, ważność, rozkaz OPORD i pliki
/// z folderu source. Builder zapisuje go w config.json paczki i porównuje z ekranem — tak wie, że paczka jest nieaktualna.
/// </summary>
internal static class PackageInputSpec
{
    /// <summary>Pole config.json z tym skrótem.</summary>
    public const string JsonKey = "buildInputSha256";

    /// <summary>Pola strony z pliku projektu, które trafiają do paczki. Ustawienia plakatu i rozdawania nie zmieniają paczki.</summary>
    public static readonly IReadOnlyList<string> SideKeys = new[]
    {
        "Name", "ColorHex", "PliStrategy", "LoraRegion", "LoraModemPreset", "HopLimit",
        "ChannelName", "ChannelUrl", "Psk", "OtsHost", "EnrollmentUri", "EmergencyPhone", "VoiceChannels"
    };

    /// <summary>Ustawienia strony (węzeł JSON z pliku projektu), nazwa wydarzenia i ważność paczek jako stały tekst.</summary>
    public static string SettingsText(JsonObject? side, string? eventName, int validityHours)
    {
        var sb = new StringBuilder();
        sb.Append("event=").Append((eventName ?? string.Empty).Trim()).Append('\n');
        sb.Append("validity=").Append(validityHours.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (string key in SideKeys)
        {
            JsonNode? node = side?[key];
            sb.Append(key).Append('=').Append(node == null ? "null" : node.ToJsonString()).Append('\n');
        }
        // Kolor zespołu ATAK wybrany ręcznie. Przy „Automatycznie” pola nie ma — wynika z ColorHex, a paczki zbudowane
        // przed tym polem nie wyglądają po aktualizacji na nieaktualne.
        string atakTeam = AtakTeamSpec.Normalize(side?[AtakTeamSpec.JsonKey]?.ToString());
        if (atakTeam.Length > 0) sb.Append(AtakTeamSpec.JsonKey).Append('=').Append(atakTeam).Append('\n');
        return sb.ToString();
    }

    /// <summary>
    /// Czy plik z folderu source trafia do paczki strony — te same reguły co zapis paczki
    /// (CleanFactionPackageEngine): rozszerzenia z <see cref="PackageStatusSpec.PackagedExtensions"/>, z folderu
    /// factions\ tylko podfolder tej strony, a strona z własnymi nakładkami .kmz / .gpx nie bierze wspólnych spoza
    /// maps\ i datapackage\.
    /// </summary>
    public static bool Includes(string? relativePath, string? sideSlug, bool sideHasOwnVectors)
    {
        string rel = (relativePath ?? string.Empty).Replace('\\', '/').TrimStart('/');
        string ext = Path.GetExtension(rel).ToLowerInvariant();
        if (!PackageStatusSpec.PackagedExtensions.Contains(ext)) return false;
        string lower = rel.ToLowerInvariant();
        if (lower.StartsWith("factions/", StringComparison.Ordinal))
        {
            string[] parts = lower.Split('/');
            return parts.Length >= 2 && parts[1] == (sideSlug ?? string.Empty).Trim().ToLowerInvariant();
        }
        if (sideHasOwnVectors && (ext == ".kmz" || ext == ".gpx")
            && !lower.StartsWith("maps/", StringComparison.Ordinal) && !lower.StartsWith("datapackage/", StringComparison.Ordinal))
            return false;
        return true;
    }

    /// <summary>Czy strona ma własne nakładki .kmz albo .gpx w source\factions\&lt;strona&gt;\.</summary>
    public static bool SideHasOwnVectors(IEnumerable<string?> relativePaths, string? sideSlug)
    {
        string prefix = "factions/" + (sideSlug ?? string.Empty).Trim().ToLowerInvariant() + "/";
        foreach (string? path in relativePaths)
        {
            string lower = (path ?? string.Empty).Replace('\\', '/').TrimStart('/').ToLowerInvariant();
            if (lower.StartsWith(prefix, StringComparison.Ordinal) && (lower.EndsWith(".kmz", StringComparison.Ordinal) || lower.EndsWith(".gpx", StringComparison.Ordinal)))
                return true;
        }
        return false;
    }

    /// <summary>Pliki z folderu source, które trafią do paczki strony.</summary>
    public static IReadOnlyList<SourceFileEntry> FilesForSide(IEnumerable<SourceFileEntry?>? files, string? sideSlug)
    {
        var list = (files ?? Enumerable.Empty<SourceFileEntry?>())
            .Where(f => f != null && !string.IsNullOrWhiteSpace(f.RelativePath))
            .Select(f => f!)
            .ToList();
        bool own = SideHasOwnVectors(list.Select(f => f.RelativePath), sideSlug);
        return list.Where(f => Includes(f.RelativePath, sideSlug, own)).ToList();
    }

    /// <summary>Skrót SHA-256 (64 znaki hex): ustawienia, rozkaz OPORD i pliki strony w stałej kolejności.</summary>
    public static string Fingerprint(string? settingsText, string? opordStamp, IEnumerable<SourceFileEntry> sideFiles)
    {
        var sb = new StringBuilder(settingsText ?? string.Empty);
        sb.Append("opord=").Append(string.IsNullOrEmpty(opordStamp) ? "-" : opordStamp).Append('\n');
        foreach (var file in sideFiles.OrderBy(f => Normalize(f.RelativePath), StringComparer.Ordinal))
        {
            sb.Append(Normalize(file.RelativePath)).Append('|')
              .Append(string.IsNullOrEmpty(file.Stamp) ? "size:" + file.Size.ToString(CultureInfo.InvariantCulture) : file.Stamp)
              .Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    private static string Normalize(string? path) => (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
}

/// <summary>Stan paczki strony w karcie „Paczki stron”.</summary>
/// <summary>
/// Stan paczki strony: nie zbudowana, aktualna, nieaktualna (zmiany po budowaniu), bez skrótu wejścia (paczka ze starszego
/// Buildera) albo wygasła (telefon już jej nie przyjmie).
/// </summary>
internal enum SidePackageState { NotBuilt, Current, Changed, Unknown, Expired }

/// <summary>Strona konfliktu dla karty „Paczki stron”: nazwa, kolor, folder w out\ i skrót obecnych ustawień i plików.</summary>
internal sealed record SideInput(string Name, string ColorHex, string FolderName, string? InputFingerprint);

/// <summary>Wiersz karty „Paczki stron”.</summary>
internal sealed record SidePackageRow(
    string Name,
    string ColorHex,
    SidePackageState State,
    StatusLevel Level,
    string StateText,
    string When,
    string Size,
    bool Signed,
    string? PackagePath,
    string Expiry = "");

internal static class SidePackagesSpec
{
    public static IReadOnlyList<SidePackageRow> Describe(
        IEnumerable<SideInput>? sides,
        IEnumerable<BuiltPackageEntry>? packages,
        DateTime now,
        bool english,
        CultureInfo? culture = null)
    {
        var built = (packages ?? Enumerable.Empty<BuiltPackageEntry>())
            .Where(p => p != null && !string.IsNullOrWhiteSpace(p.FullPath))
            .ToList();
        var rows = new List<SidePackageRow>();
        foreach (var side in sides ?? Enumerable.Empty<SideInput>())
        {
            if (side == null || string.IsNullOrWhiteSpace(side.Name)) continue;
            var package = built
                .Where(p => string.Equals(ParentFolderName(p.FullPath), side.FolderName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.LastWriteLocal)
                .FirstOrDefault();
            if (package == null)
            {
                rows.Add(new SidePackageRow(side.Name, side.ColorHex, SidePackageState.NotBuilt, StatusLevel.Info,
                    english ? "not built" : "nie zbudowana", "", "", false, null));
                continue;
            }

            SidePackageState state;
            if (package.ExpiresLocal is DateTime expires && expires <= now) state = SidePackageState.Expired;
            else if (string.IsNullOrWhiteSpace(package.BuildInput) || string.IsNullOrWhiteSpace(side.InputFingerprint)) state = SidePackageState.Unknown;
            else if (string.Equals(package.BuildInput.Trim(), side.InputFingerprint.Trim(), StringComparison.OrdinalIgnoreCase)) state = SidePackageState.Current;
            else state = SidePackageState.Changed;

            rows.Add(new SidePackageRow(
                side.Name,
                side.ColorHex,
                state,
                state == SidePackageState.Current ? StatusLevel.Ok : StatusLevel.Warning,
                StateText(state, english),
                LatestPackagesSpec.WhenText(package.LastWriteLocal, now, english),
                PackageStatusSpec.SizeText(package.Size, culture),
                package.Signed,
                package.FullPath,
                package.ExpiresLocal is DateTime until && state != SidePackageState.Expired ? ExpiryText(until, now, english) : ""));
        }
        return rows;
    }

    public static string StateText(SidePackageState state, bool english) => state switch
    {
        SidePackageState.NotBuilt => english ? "not built" : "nie zbudowana",
        SidePackageState.Current => english ? "up to date" : "aktualna",
        SidePackageState.Changed => english ? "out of date — changed since the build" : "nieaktualna — zmiany po budowaniu",
        SidePackageState.Expired => english ? "expired — build it again" : "wygasła — zbuduj ją ponownie",
        _ => english ? "rebuild — made by an older Builder" : "zbuduj ponownie — ze starszej wersji Buildera"
    };

    /// <summary>Do kiedy telefon przyjmie paczkę: „ważna do 18:00”, „ważna do jutra 09:30”, dalej — z datą.</summary>
    public static string ExpiryText(DateTime expires, DateTime now, bool english)
    {
        string time = expires.ToString("HH:mm", CultureInfo.InvariantCulture);
        string prefix = english ? "valid until " : "ważna do ";
        if (expires.Date == now.Date) return prefix + time;
        if (expires.Date == now.Date.AddDays(1)) return prefix + (english ? "tomorrow " : "jutra ") + time;
        return prefix + expires.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>Paczka do odświeżenia: zmiany po budowaniu, ze starszego Buildera albo wygasła.</summary>
    public static bool NeedsRebuild(SidePackageState state) =>
        state is SidePackageState.Changed or SidePackageState.Unknown or SidePackageState.Expired;

    /// <summary>Nazwa folderu, w którym leży paczka (out\&lt;STRONA&gt;\plik.ftak → STRONA).</summary>
    public static string ParentFolderName(string? path)
    {
        string p = (path ?? string.Empty).Replace('\\', '/').TrimEnd('/');
        int cut = p.LastIndexOf('/');
        if (cut <= 0) return string.Empty;
        string folder = p.Substring(0, cut);
        int previous = folder.LastIndexOf('/');
        return previous >= 0 ? folder.Substring(previous + 1) : folder;
    }
}

/// <summary>Teksty karty strony konfliktu: linia zwiniętej karty, radio LoRa, kanały głosowe, znacznik klucza.</summary>
internal static class FactionCardSpec
{
    /// <summary>Linia zwiniętej karty: „OPFOR-MESH · bez serwera TAK · bez kanałów głosowych”.</summary>
    public static string Summary(string? channelName, string? channelLink, string? serverHost, int voiceChannels, bool english)
    {
        var parts = new List<string>();
        string channel = (channelName ?? string.Empty).Trim();
        if (MeshChannelLinkSpec.IsChannelLink(channelLink)) parts.Add(english ? "channel from a link" : "kanał z linku");
        else parts.Add(channel.Length == 0 ? (english ? "no channel name" : "bez nazwy kanału") : channel);

        string host = (serverHost ?? string.Empty).Trim();
        parts.Add(host.Length == 0 ? (english ? "no TAK server" : "bez serwera TAK") : host);

        parts.Add(voiceChannels <= 0
            ? (english ? "no voice channels" : "bez kanałów głosowych")
            : PackageStatusSpec.CountText(voiceChannels, "kanał głosowy", "kanały głosowe", "kanałów głosowych", "voice channel", "voice channels", english));
        return string.Join(" · ", parts);
    }

    /// <summary>Radio LoRa jedną linią: „EU 868 · Short fast · 3 skoki”.</summary>
    public static string RadioSummary(string? region, string? preset, int hops, bool english)
    {
        string regionText = LoraRegionSpec.Normalize(region).Replace('_', ' ');
        string hopsText = PackageStatusSpec.CountText(Math.Clamp(hops, 1, 7), "skok", "skoki", "skoków", "hop", "hops", english);
        return regionText + " · " + PresetText(preset) + " · " + hopsText;
    }

    /// <summary>„SHORT_FAST” → „Short fast”.</summary>
    public static string PresetText(string? preset)
    {
        string p = string.IsNullOrWhiteSpace(preset) ? "SHORT_FAST" : preset.Trim();
        string spaced = p.Replace('_', ' ').ToLowerInvariant();
        return char.ToUpperInvariant(spaced[0]) + spaced.Substring(1);
    }

    /// <summary>Kanały głosowe jedną linią: „Dowodzenie (CH 1), Ratunkowy (CH 8)”; ponad trzy — „… +2”.</summary>
    public static string VoiceSummary(IEnumerable<(string? Role, string? Frequency)>? channels, bool english)
    {
        var items = (channels ?? Enumerable.Empty<(string? Role, string? Frequency)>())
            .Select(c => VoiceItem(c.Role, c.Frequency))
            .Where(text => text.Length > 0)
            .ToList();
        if (items.Count == 0) return english ? "none" : "brak";
        string summary = string.Join(", ", items.Take(3));
        if (items.Count > 3) summary += " +" + (items.Count - 3).ToString(CultureInfo.InvariantCulture);
        return summary;
    }

    private static string VoiceItem(string? role, string? frequency)
    {
        string r = (role ?? string.Empty).Trim();
        string f = (frequency ?? string.Empty).Trim();
        int cut = f.IndexOf(" (", StringComparison.Ordinal);
        if (cut > 0) f = f.Substring(0, cut).Trim();
        if (r.Length == 0) return f;
        return f.Length == 0 ? r : r + " (" + f + ")";
    }

    /// <summary>Znacznik przy nazwie strony: czy kanał ma prywatny klucz.</summary>
    public static (StatusLevel Level, string Text) KeyBadge(string? psk, string? channelLink, bool english)
    {
        if (MeshChannelLinkSpec.IsChannelLink(channelLink)) return (StatusLevel.Ok, english ? "channel from a link" : "kanał z linku");
        return ChannelKeySpec.Classify(psk) switch
        {
            ChannelKeyKind.Aes128 or ChannelKeyKind.Aes256 => (StatusLevel.Ok, english ? "private key" : "klucz prywatny"),
            ChannelKeyKind.PublicDefault => (StatusLevel.Warning, english ? "public key" : "klucz publiczny"),
            ChannelKeyKind.Missing => (StatusLevel.Warning, english ? "no key" : "brak klucza"),
            _ => (StatusLevel.Warning, english ? "invalid key" : "zły klucz")
        };
    }

    /// <summary>
    /// Pytanie przed „Nowy klucz”, gdy strona ma już klucz prywatny: nowy klucz odcina telefony i płytki z obecnym.
    /// </summary>
    public static string NewKeyQuestion(string? sideName, bool english)
    {
        string name = (sideName ?? string.Empty).Trim();
        return english
            ? "Draw a new channel key for " + name + "?\n\nPhones and boards with the current key will stop hearing this channel. " +
              "After the change, build and hand out this faction's package again and reprogram its USB boards."
            : "Wylosować nowy klucz kanału strony " + name + "?\n\nTelefony i płytki z obecnym kluczem przestaną słyszeć ten kanał. " +
              "Po zmianie zbuduj i rozdaj paczkę tej strony ponownie, a płytki USB zaprogramuj jeszcze raz.";
    }

    /// <summary>Wiersz pod kanałem po „Nowy klucz” — sam klucz widać tylko pod „zmień” przy radiu.</summary>
    public static string NewKeyNote(string? fingerprint, bool english)
    {
        string mark = string.IsNullOrWhiteSpace(fingerprint) ? string.Empty : (english ? " (fingerprint " : " (odcisk ") + fingerprint.Trim() + ")";
        return english
            ? "New channel key" + mark + ". Build and hand out this faction's package again; reprogram its USB boards."
            : "Nowy klucz kanału" + mark + ". Zbuduj i rozdaj paczkę tej strony ponownie; płytki USB zaprogramuj jeszcze raz.";
    }

    /// <summary>Podpowiedź „Nowy klucz”; przy kanale z linku przycisk jest nieaktywny, bo klucz jest w linku.</summary>
    public static string NewKeyToolTip(bool channelFromLink, bool english) => channelFromLink
        ? (english
            ? "This faction uses its own channel link — the key is in the link. To draw a key of its own, remove the link under “change” next to LoRa radio."
            : "Ta strona ma własny link kanału — klucz jest w linku. Żeby wylosować własny klucz, usuń link pod „zmień” przy Radio LoRa.")
        : (english
            ? "A new random AES-256 key. Phones and boards with the previous key stop hearing this channel."
            : "Nowy losowy klucz AES-256. Telefony i płytki z poprzednim kluczem przestaną słyszeć ten kanał.");

    /// <summary>
    /// Pliki tylko tej strony: wszystko z source\factions\&lt;strona&gt;\, co paczka zabiera (wiersz „Pliki strony”;
    /// od etapu 6 trafiają tam też pliki upuszczone na kartę strony — nakładki, mapy, certyfikaty…).
    /// </summary>
    public static int CountOwnFiles(IEnumerable<SourceFileEntry?>? files, string? sideSlug)
    {
        string prefix = "factions/" + (sideSlug ?? string.Empty).Trim().ToLowerInvariant() + "/";
        int count = 0;
        foreach (var file in files ?? Enumerable.Empty<SourceFileEntry?>())
        {
            string lower = (file?.RelativePath ?? string.Empty).Replace('\\', '/').TrimStart('/').ToLowerInvariant();
            if (lower.StartsWith(prefix, StringComparison.Ordinal) && PackageStatusSpec.IsPackaged(lower)) count++;
        }
        return count;
    }

    public static string OwnFilesText(int count, bool english) => count <= 0
        ? (english ? "none" : "brak")
        : PackageStatusSpec.CountText(count, "plik", "pliki", "plików", "file", "files", english);
}

/// <summary>Przyciski ważności paczek w sekcji „Wydarzenie”: bez limitu, 24 h, 48 h albo własna liczba godzin.</summary>
internal enum ValidityChoice { Unlimited, Hours24, Hours48, Custom }

internal static class ValidityChoiceSpec
{
    public static ValidityChoice FromText(string? text)
    {
        if (!PackageValiditySpec.TryParseHours(text, out int hours)) return ValidityChoice.Custom;
        return hours switch
        {
            0 => ValidityChoice.Unlimited,
            24 => ValidityChoice.Hours24,
            48 => ValidityChoice.Hours48,
            _ => ValidityChoice.Custom
        };
    }

    /// <summary>Podpis pod przyciskiem „Zbuduj paczki”: „bez limitu ważności · zapis do folderu out”.</summary>
    public static string BuildCaption(int validityHours, bool english)
    {
        string validity = validityHours <= 0
            ? (english ? "no expiry" : "bez limitu ważności")
            : (english ? "valid " : "ważne ") + validityHours.ToString(CultureInfo.InvariantCulture) + (english ? " h after building" : " h od zbudowania");
        return validity + (english ? " · saved to the out folder" : " · zapis do folderu out");
    }

    /// <summary>„⚡ Zbuduj paczki (2)”, przy jednej stronie „⚡ Zbuduj paczkę” (po angielsku „⚡ Build all packages (2)”).</summary>
    public static string BuildButtonText(int sides, bool english)
    {
        if (sides == 1) return english ? "⚡ Build the package" : "⚡ Zbuduj paczkę";
        string count = " (" + Math.Max(0, sides).ToString(CultureInfo.InvariantCulture) + ")";
        return (english ? "⚡ Build all packages" : "⚡ Zbuduj paczki") + count;
    }
}

/// <summary>Nagłówek ekranu i karta „Gotowość”: krótki stan w nagłówku i kolejność wierszy karty.</summary>
internal static class PackageScreenSpec
{
    /// <summary>
    /// Znaczek w nagłówku ekranu — najważniejsza rzecz naraz: najpierw to, co blokuje budowanie, potem paczki do
    /// odświeżenia, na końcu stan paczek. Pusty tekst — bez znaczka (brak stron).
    /// </summary>
    public static (StatusLevel Level, string Text) HeaderBadge(PackageStatus? status, IReadOnlyList<SidePackageRow>? sides, bool english)
    {
        if (status != null && status.Level == StatusLevel.Warning) return (StatusLevel.Warning, "! " + status.Headline);
        var rows = sides ?? Array.Empty<SidePackageRow>();
        if (rows.Count == 0) return (StatusLevel.Info, string.Empty);

        int current = rows.Count(r => r.State == SidePackageState.Current);
        int stale = rows.Count(r => SidePackagesSpec.NeedsRebuild(r.State));
        bool one = rows.Count == 1;
        if (current == rows.Count)
            return (StatusLevel.Ok, "✓ " + (english ? (one ? "Package up to date" : "Packages up to date") : (one ? "Paczka aktualna" : "Paczki aktualne")));
        if (stale > 0)
        {
            if (one) return (StatusLevel.Warning, "! " + (english ? "Package out of date" : "Paczka nieaktualna"));
            return (StatusLevel.Warning, "! " + (english ? "Out of date: " : "Nieaktualne: ") + Count(stale, rows.Count, english));
        }
        if (current == 0)
            return (StatusLevel.Info, english ? (one ? "Package not built yet" : "Packages not built yet") : (one ? "Paczka jeszcze nie zbudowana" : "Paczki jeszcze nie zbudowane"));
        return (StatusLevel.Info, (english ? "Built: " : "Zbudowane: ") + Count(current, rows.Count, english));
    }

    private static string Count(int part, int all, bool english) =>
        part.ToString(CultureInfo.InvariantCulture) + (english ? " of " : " z ") + all.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Wiersze karty „Gotowość”: strony konfliktu, jedna linia o plikach wspólnych (szczegóły są w sekcji
    /// „3. Pliki wspólne”), serwer TAK, uwagi do ustawień stron i pominięte pliki.
    /// </summary>
    public static IReadOnlyList<PackageStatusRow> ReadinessRows(PackageStatus? status, bool english)
    {
        var result = new List<PackageStatusRow>();
        if (status == null) return result;
        var sideRows = status.Rows.Where(r => r.Kind == StatusRowKind.Side).ToList();
        var fileRows = status.Rows.Where(r => r.Kind == StatusRowKind.File).ToList();

        if (sideRows.Count > 0) result.Add(sideRows[0]);
        if (fileRows.Count > 0)
        {
            bool any = fileRows.Any(r => r.Level == StatusLevel.Ok);
            result.Add(new PackageStatusRow(any ? StatusLevel.Ok : StatusLevel.Info,
                english ? "Shared files" : "Pliki wspólne",
                status.FilesSummary,
                string.Join("\n", fileRows.Select(r => r.Label + ": " + r.Value)),
                StatusRowKind.File));
        }
        result.AddRange(sideRows.Skip(1));
        result.AddRange(status.Rows.Where(r => r.Kind == StatusRowKind.Skipped));
        return result;
    }
}

/// <summary>Linia wyniku pod przyciskiem „Zbuduj paczki” (i w oknie „Rozdaj paczkę”).</summary>
internal static class BuildResultSpec
{
    /// <param name="builtCount">Ile paczek zbudowano.</param>
    /// <param name="sideName">Strona ostatniej paczki — przy jednej paczce w tekście.</param>
    /// <param name="packageRelativePath">Np. out\BLUFOR\GRA_BLUFOR.ftak — przy jednej paczce.</param>
    /// <param name="fingerprint">Odcisk klucza podpisu; null — paczki bez podpisu.</param>
    public static string Message(int builtCount, string? sideName, string? packageRelativePath, string? fingerprint, bool english)
    {
        string what;
        if (builtCount <= 1)
        {
            string side = (sideName ?? string.Empty).Trim();
            string path = (packageRelativePath ?? string.Empty).Trim();
            what = english
                ? "✓ Built the " + side + " package" + (path.Length > 0 ? ": " + path : "")
                : "✓ Zbudowano paczkę " + side + (path.Length > 0 ? ": " + path : "");
        }
        else
        {
            string n = builtCount.ToString(CultureInfo.InvariantCulture);
            what = english
                ? "✓ Built " + n + " packages in the out\\ folder"
                : "✓ Zbudowano " + n + " " + PackageStatusSpec.PolishForm(builtCount, "paczkę", "paczki", "paczek") + " w folderze out\\";
        }
        string signature = string.IsNullOrWhiteSpace(fingerprint)
            ? (english ? "UNSIGNED" : "BEZ PODPISU")
            : (english ? "signed with key " : builtCount <= 1 ? "podpisana kluczem " : "podpisane kluczem ")
              + PackageSignatureSpec.ShortFingerprint(fingerprint);
        return what + " · " + signature;
    }
}
