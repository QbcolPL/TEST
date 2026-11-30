using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace FieldTakHub.Builder.Services.Shell;

// Rozdawanie paczek .ftak (etap 2 porządkowania modułu 1): okno „Rozdaj paczkę” i plakat A4 z kodem z chmury,
// kodem Wi-Fi albo bez kodu paczki. Bez WPF — testowane w FieldTakHub.Builder.Tests.

/// <summary>Co koduje QR na plakacie strony. Wybór organizatora, zapisywany w projekcie dla każdej strony.</summary>
internal static class PosterQrModeSpec
{
    /// <summary>Plakat bez kodu paczki: tabela łączności, SOS i instrukcja.</summary>
    public const string None = "None";

    /// <summary>Kod z linkiem do paczki w chmurze (Dysk Google, Dropbox, własny serwer).</summary>
    public const string Cloud = "Cloud";

    /// <summary>Kod Wi-Fi do Buildera — działa tylko, gdy laptop organizatora jest w tej samej sieci.</summary>
    public const string Wifi = "Wifi";

    public static IReadOnlyList<string> All { get; } = new[] { None, Cloud, Wifi };

    public static string Normalize(string? mode)
    {
        string m = (mode ?? string.Empty).Trim();
        if (m.Equals(Cloud, StringComparison.OrdinalIgnoreCase)) return Cloud;
        if (m.Equals(Wifi, StringComparison.OrdinalIgnoreCase) || m.Equals("Wi-Fi", StringComparison.OrdinalIgnoreCase)) return Wifi;
        return None;
    }

    public static string Label(string? mode, bool english) => Normalize(mode) switch
    {
        Cloud => english ? "Code with a cloud link" : "Kod z linkiem z chmury",
        Wifi => english
            ? "Wi-Fi code to Builder — works only when the organizer's laptop is on the same network"
            : "Kod Wi-Fi do Buildera — działa tylko wtedy, gdy laptop organizatora jest w tej samej sieci",
        _ => english
            ? "Poster without a package code: comms table, SOS and instructions"
            : "Plakat bez kodu paczki: tabela łączności, SOS i instrukcja"
    };
}

internal enum CloudProvider { Other, GoogleDrive, Dropbox, OneDrive }

/// <summary>Link do paczki w chmurze po sprawdzeniu: adres do kodu QR (pobieranie pliku) i ewentualna uwaga.</summary>
internal sealed record CloudLink(string DirectUrl, CloudProvider Provider, string? Problem, bool Blocking);

/// <summary>
/// Link udostępniania z chmury → adres, pod którym telefon dostanie sam plik .ftak. Linki „do podglądu” z Dysku Google
/// i z Dropboxa otwierają stronę WWW — telefon odrzuca wtedy pobranie („To nie jest plik paczki”).
/// </summary>
internal static class CloudLinkSpec
{
    private static readonly Regex DriveFileId = new(@"/file/(?:u/\d+/)?d/([^/?#]+)", RegexOptions.Compiled);

    /// <summary>Null dla pustego pola.</summary>
    public static CloudLink? Analyze(string? text, bool english)
    {
        string t = (text ?? string.Empty).Trim();
        if (t.Length == 0) return null;

        if (t.Any(char.IsWhiteSpace) || !Uri.TryCreate(t, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) || string.IsNullOrEmpty(uri.Host))
        {
            return new CloudLink(t, CloudProvider.Other,
                english ? "This is not a link — it must start with https://." : "To nie jest link — musi zaczynać się od https://.", true);
        }

        string host = uri.Host.ToLowerInvariant();
        string path = uri.AbsolutePath;
        Dictionary<string, string> query = ParseQuery(uri.Query);

        if (host == "docs.google.com")
        {
            return new CloudLink(t, CloudProvider.GoogleDrive, english
                ? "This is a Google Docs link, not a package file. Upload the .ftak file to Google Drive and share that file."
                : "To link do dokumentu Google, a nie do pliku paczki. Wgraj plik .ftak na Dysk Google i udostępnij ten plik.", true);
        }

        if (host == "drive.google.com" || host.EndsWith(".drive.google.com", StringComparison.Ordinal))
        {
            if (path.Contains("/folders/", StringComparison.OrdinalIgnoreCase))
            {
                return new CloudLink(t, CloudProvider.GoogleDrive, english
                    ? "This is a Google Drive folder link. Share the .ftak file itself (Share → Copy link)."
                    : "To link do folderu na Dysku Google. Udostępnij sam plik .ftak (Udostępnij → Kopiuj link).", true);
            }

            Match m = DriveFileId.Match(path);
            string? id = m.Success ? Uri.UnescapeDataString(m.Groups[1].Value) : (query.TryGetValue("id", out string? qid) ? qid : null);
            if (string.IsNullOrWhiteSpace(id))
            {
                return new CloudLink(t, CloudProvider.GoogleDrive, english
                    ? "This Google Drive link does not point to a file. Open the package file on Drive and use Share → Copy link."
                    : "Ten link Dysku Google nie wskazuje pliku. Otwórz plik paczki na Dysku i użyj „Udostępnij → Kopiuj link”.", true);
            }

            // Ten sam adres, który tworzy telefon (NetRules.normalizeCloudUrl): bez strony „nie można sprawdzić wirusów”.
            string direct = "https://drive.usercontent.google.com/download?id=" + Uri.EscapeDataString(id) + "&export=download&confirm=t";
            if (query.TryGetValue("resourcekey", out string? key) && !string.IsNullOrWhiteSpace(key))
                direct += "&resourcekey=" + Uri.EscapeDataString(key);
            return new CloudLink(direct, CloudProvider.GoogleDrive, null, false);
        }

        if (host == "drive.usercontent.google.com")
            return new CloudLink(uri.AbsoluteUri, CloudProvider.GoogleDrive, null, false);

        if (host == "dropbox.com" || host == "www.dropbox.com")
        {
            if (path.StartsWith("/sh/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/scl/fo/", StringComparison.OrdinalIgnoreCase))
            {
                return new CloudLink(t, CloudProvider.Dropbox, english
                    ? "This is a Dropbox folder link. Share the .ftak file itself."
                    : "To link do folderu w Dropboxie. Udostępnij sam plik .ftak.", true);
            }
            if (!path.StartsWith("/s/", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("/scl/fi/", StringComparison.OrdinalIgnoreCase))
            {
                return new CloudLink(t, CloudProvider.Dropbox, english
                    ? "This is not a Dropbox sharing link. Click Share → Copy link next to the package file."
                    : "To nie jest link udostępniania Dropboxa. Kliknij „Udostępnij → Kopiuj link” przy pliku paczki.", true);
            }

            // dl=0 otwiera podgląd (strona WWW), dl=1 — sam plik. Pozostałe parametry (np. rlkey) muszą zostać.
            return new CloudLink(WithQueryParameter(uri, "dl", "1"), CloudProvider.Dropbox, null, false);
        }

        if (host == "dl.dropboxusercontent.com")
            return new CloudLink(uri.AbsoluteUri, CloudProvider.Dropbox, null, false);

        if (host == "1drv.ms" || host == "onedrive.live.com" || host.EndsWith(".onedrive.live.com", StringComparison.Ordinal) ||
            host == "onedrive.com" || host.EndsWith(".sharepoint.com", StringComparison.Ordinal))
        {
            string url = host.EndsWith(".sharepoint.com", StringComparison.Ordinal) ? WithQueryParameter(uri, "download", "1") : uri.AbsoluteUri;
            return new CloudLink(url, CloudProvider.OneDrive, english
                ? "OneDrive and SharePoint links often open a web page instead of the file. Click Check link; if it fails, use Google Drive or Dropbox."
                : "Linki OneDrive i SharePoint często otwierają stronę WWW zamiast pliku. Kliknij „Sprawdź link”, a jeśli nie zadziała — użyj Dysku Google albo Dropboxa.", false);
        }

        if (IsLocalHost(host))
        {
            return new CloudLink(uri.AbsoluteUri, CloudProvider.Other, english
                ? "This address is in a local network — it works only in that network. For Wi-Fi from this computer use the Wi-Fi code."
                : "To adres w sieci lokalnej — zadziała tylko w tej sieci. Do Wi-Fi z tego komputera użyj kodu Wi-Fi.", false);
        }

        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            return new CloudLink(uri.AbsoluteUri, CloudProvider.Other, english
                ? "The link is not encrypted (http://) — someone on the way could swap the package. Use https:// if you can."
                : "Link bez szyfrowania (http://) — ktoś po drodze mógłby podmienić paczkę. Jeśli możesz, użyj https://.", false);
        }

        return new CloudLink(uri.AbsoluteUri, CloudProvider.Other, null, false);
    }

    /// <summary>Nazwa usługi do podpisów (pusta dla własnego serwera).</summary>
    public static string ProviderName(CloudProvider provider, bool english) => provider switch
    {
        CloudProvider.GoogleDrive => english ? "Google Drive" : "Dysk Google",
        CloudProvider.Dropbox => "Dropbox",
        CloudProvider.OneDrive => "OneDrive",
        _ => ""
    };

    private static bool IsLocalHost(string host)
    {
        if (host == "localhost") return true;
        if (!IPAddress.TryParse(host, out IPAddress? ip)) return false;
        return IPAddress.IsLoopback(ip) || LanAddressHelper.IsPrivateIPv4(ip);
    }

    private static Dictionary<string, string> ParseQuery(string? query)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string q = (query ?? string.Empty).TrimStart('?');
        foreach (string part in q.Split('&'))
        {
            if (part.Length == 0) continue;
            int eq = part.IndexOf('=');
            string k = Uri.UnescapeDataString(eq >= 0 ? part.Substring(0, eq) : part);
            string v = eq >= 0 ? Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')) : string.Empty;
            map[k] = v;
        }
        return map;
    }

    /// <summary>Ustawia jeden parametr zapytania, pozostałe zostawia bez zmian (w tej samej kolejności i zapisie).</summary>
    private static string WithQueryParameter(Uri uri, string key, string value)
    {
        var parts = uri.Query.TrimStart('?').Split('&').Where(p => p.Length > 0).ToList();
        bool replaced = false;
        for (int i = 0; i < parts.Count; i++)
        {
            int eq = parts[i].IndexOf('=');
            string k = eq >= 0 ? parts[i].Substring(0, eq) : parts[i];
            if (!k.Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            parts[i] = key + "=" + value;
            replaced = true;
        }
        if (!replaced) parts.Add(key + "=" + value);
        return uri.GetLeftPart(UriPartial.Path) + "?" + string.Join("&", parts) + uri.Fragment;
    }
}

internal enum LinkCheckLevel { Ok, Warning, Error }

internal sealed record LinkCheckResult(LinkCheckLevel Level, string Message);

/// <summary>Wynik przycisku „Sprawdź link”: co dostanie telefon pod adresem z kodu.</summary>
internal static class CloudLinkCheckSpec
{
    public static LinkCheckResult Describe(int statusCode, string? contentType, byte[]? firstBytes, long? remoteBytes, long? localBytes, bool english)
    {
        if (statusCode < 200 || statusCode > 299)
        {
            return new LinkCheckResult(LinkCheckLevel.Error, english
                ? $"The server answered {statusCode} — the link does not work or the file is not shared with everyone who has the link."
                : $"Serwer odpowiedział kodem {statusCode} — link nie działa albo plik nie jest udostępniony każdemu, kto ma link.");
        }

        bool html = (contentType ?? string.Empty).Contains("text/html", StringComparison.OrdinalIgnoreCase) || StartsWithMarkup(firstBytes);
        if (html)
        {
            return new LinkCheckResult(LinkCheckLevel.Error, english
                ? "The link opens a web page, not the package file. Check that the file is shared with everyone who has the link."
                : "Link otwiera stronę WWW, a nie plik paczki. Sprawdź, czy plik jest udostępniony każdemu, kto ma link.");
        }

        if (!IsZip(firstBytes))
        {
            return new LinkCheckResult(LinkCheckLevel.Error, english
                ? "There is a file under the link, but it is not a .ftak package."
                : "Pod linkiem jest plik, ale to nie paczka .ftak.");
        }

        if (remoteBytes > 0 && localBytes > 0)
        {
            if (remoteBytes != localBytes)
            {
                return new LinkCheckResult(LinkCheckLevel.Warning, english
                    ? $"The link works, but the cloud file has {HumanBytes(remoteBytes.Value, true)} and the last built package {HumanBytes(localBytes.Value, true)}. Upload the new version under the same link."
                    : $"Link działa, ale plik w chmurze ma {HumanBytes(remoteBytes.Value, false)}, a ostatnio zbudowana paczka {HumanBytes(localBytes.Value, false)}. Wgraj nową wersję pod ten sam link.");
            }
            return new LinkCheckResult(LinkCheckLevel.Ok, english
                ? $"✓ The link works — phones get the package Builder built last ({HumanBytes(localBytes.Value, true)})."
                : $"✓ Link działa — telefon pobierze paczkę, którą Builder zbudował ostatnio ({HumanBytes(localBytes.Value, false)}).");
        }

        return new LinkCheckResult(LinkCheckLevel.Ok, english
            ? "✓ The link works — there is a .ftak package under it."
            : "✓ Link działa — pod adresem jest paczka .ftak.");
    }

    public static string HumanBytes(long bytes, bool english)
    {
        CultureInfo culture = english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");
        if (bytes < 1024) return bytes.ToString(culture) + " B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return kb.ToString("0", culture) + " KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return mb.ToString("0.0", culture) + " MB";
        return (mb / 1024.0).ToString("0.00", culture) + " GB";
    }

    private static bool IsZip(byte[]? b) => b != null && b.Length >= 4 && b[0] == 0x50 && b[1] == 0x4B && b[2] == 0x03 && b[3] == 0x04;

    private static bool StartsWithMarkup(byte[]? b)
    {
        if (b == null) return false;
        foreach (byte x in b)
        {
            if (x == ' ' || x == '\t' || x == '\r' || x == '\n' || x == 0xEF || x == 0xBB || x == 0xBF) continue;
            return x == '<';
        }
        return false;
    }
}

/// <summary>Sieć Wi-Fi w kodzie QR: telefon łączy się z nią sam (Android 10+ pyta o zgodę w okienku systemu).</summary>
internal sealed record WifiNetwork(string Ssid, string? Password, string Security);

internal static class WifiNetworkSpec
{
    public const string Wpa2 = "wpa2";
    public const string Wpa3 = "wpa3";
    public const string Open = "open";
    public const int MaxSsidBytes = 32;

    public static string NormalizeSecurity(string? security) =>
        (security ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            Wpa3 => Wpa3,
            Open => Open,
            _ => Wpa2
        };

    /// <summary>Sieć do kodu albo null, gdy nazwa jest pusta. Puste hasło — sieć otwarta (tak czyta to telefon).</summary>
    public static WifiNetwork? From(string? ssid, string? password, string? security)
    {
        string name = (ssid ?? string.Empty).Trim();
        if (name.Length == 0) return null;
        string pass = password ?? string.Empty;
        if (pass.Length == 0) return new WifiNetwork(name, null, Open);
        string sec = NormalizeSecurity(security);
        return new WifiNetwork(name, pass, sec == Open ? Wpa2 : sec);
    }

    public static string? Describe(string? ssid, string? password, bool english)
    {
        string name = (ssid ?? string.Empty).Trim();
        string pass = password ?? string.Empty;
        if (name.Length == 0)
        {
            return pass.Length == 0 ? null : english
                ? "Enter the network name too — without it the password does not go into the code."
                : "Wpisz też nazwę sieci — bez niej hasło nie trafi do kodu.";
        }
        if (Encoding.UTF8.GetByteCount(name) > MaxSsidBytes)
        {
            return english
                ? "The network name is longer than 32 bytes — phones will not find it."
                : "Nazwa sieci ma ponad 32 bajty (polska litera to 2) — telefon jej nie znajdzie.";
        }
        if (pass.Length > 0 && (pass.Length < 8 || pass.Length > 63))
            return english ? "A Wi-Fi password has 8 to 63 characters." : "Hasło Wi-Fi ma od 8 do 63 znaków.";
        return null;
    }
}

/// <summary>
/// Treść kodu QR z adresem paczki: fieldtak://provision?packageUrl=…&amp;label=…[&amp;wifiSsid=…]. Ten sam format,
/// który tworzy telefon przy udostępnianiu przez hotspot (QrParser.buildShareLink), a skaner aparatu otwiera
/// od razu aplikację Field TAK Hub. Bez sumy SHA-256 i rozmiaru — przebudowana paczka pod tym samym adresem
/// nie może unieważnić wydrukowanych plakatów.
/// </summary>
internal static class ProvisionLinkSpec
{
    public static string Build(string packageUrl, string? label, WifiNetwork? wifi)
    {
        var sb = new StringBuilder("fieldtak://provision?packageUrl=").Append(Uri.EscapeDataString(packageUrl ?? string.Empty));
        if (!string.IsNullOrWhiteSpace(label)) sb.Append("&label=").Append(Uri.EscapeDataString(label.Trim()));
        if (wifi != null && !string.IsNullOrWhiteSpace(wifi.Ssid))
        {
            sb.Append("&wifiSsid=").Append(Uri.EscapeDataString(wifi.Ssid));
            if (!string.IsNullOrEmpty(wifi.Password)) sb.Append("&wifiPass=").Append(Uri.EscapeDataString(wifi.Password));
            sb.Append("&wifiSec=").Append(Uri.EscapeDataString(wifi.Security));
        }
        return sb.ToString();
    }

    public static string Label(string? eventName, string? faction)
    {
        string ev = (eventName ?? string.Empty).Trim();
        string side = (faction ?? string.Empty).Trim();
        if (ev.Length == 0) return side;
        if (side.Length == 0) return ev;
        return ev + " — " + side;
    }
}

/// <summary>Serwer paczek w tym komputerze (Wi-Fi/LAN): adres paczki i uwagi do kodu Wi-Fi na plakacie.</summary>
internal static class WifiServerSpec
{
    /// <summary>Port zapisany w kodach i na plakatach. Gdy jest zajęty, serwer bierze następny — plakaty wtedy nie działają.</summary>
    public const int PreferredPort = 8766;

    public static string PackageUrl(string host, int port, string token) =>
        "http://" + host + ":" + port.ToString(CultureInfo.InvariantCulture) + "/deploy/" + token + ".ftak";

    /// <summary>
    /// Adres rozkazu OPORD strony (etap 2 modułu OPORD): ten sam token co adres paczki strony. „.html” — rozkaz
    /// w przeglądarce, „.json” — telefon zapisuje sam rozkaz, bez paczki.
    /// </summary>
    public static string OpordUrl(string host, int port, string token, bool json = false) =>
        "http://" + host + ":" + port.ToString(CultureInfo.InvariantCulture) + "/opord/" + token + (json ? ".json" : ".html");

    /// <summary>
    /// Żądanie rozkazu: „/opord/&lt;token&gt;.html” albo „.json”. Null — to nie adres rozkazu z tokenem strony, np. dawny
    /// adres z nazwą strony („/opord/BLUFOR.html”), pod którym osobny serwer :8769 dawał rozkaz każdemu w tej sieci.
    /// </summary>
    public static (string Token, bool Json)? OpordRequest(string? path)
    {
        const string prefix = "/opord/";
        if (string.IsNullOrEmpty(path) || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string name = path.Substring(prefix.Length);
        bool json = name.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        if (!json && !name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) return null;
        string token = name.Substring(0, name.Length - 5);
        return LanShareTokens.IsWellFormed(token) ? (token, json) : null;
    }

    /// <summary>
    /// Kod QR rozkazu. Z siecią Wi-Fi z okna „Rozdaj paczkę” — link Field TAK (jak kod paczki): telefon sam połączy się
    /// z siecią i pobierze rozkaz (.json). Bez sieci — zwykły adres strony rozkazu: aplikacja zapisze rozkaz, a aparat
    /// telefonu otworzy go w przeglądarce.
    /// </summary>
    public static string OpordCode(string host, int port, string token, string? label, WifiNetwork? network) =>
        network != null && !string.IsNullOrWhiteSpace(network.Ssid)
            ? ProvisionLinkSpec.Build(OpordUrl(host, port, token, json: true), label, network)
            : OpordUrl(host, port, token);

    /// <summary>
    /// Adres do kodu na plakacie: bieżący adres LAN komputera, a bez sieci — adres Hotspotu mobilnego Windows,
    /// gdy kod ma nazwę sieci (telefon dołączy do hotspotu i w razie czego połączy się z jego bramą, czyli z laptopem).
    /// Null — kodu nie da się zrobić.
    /// </summary>
    public static string? PosterHost(string? currentLanAddress, bool hasNetworkName)
    {
        if (!string.IsNullOrWhiteSpace(currentLanAddress)) return currentLanAddress.Trim();
        return hasNetworkName ? LanAddressHelper.WindowsMobileHotspotAddress : null;
    }

    public static IReadOnlyList<string> PosterNotes(string host, int port, bool hasNetworkName, bool english)
    {
        var notes = new List<string>();
        if (port != PreferredPort)
        {
            notes.Add(english
                ? $"Port {PreferredPort} is taken by another program, the server runs on {port}. The poster works only if Builder gets port {port} again on the day — better close the program that uses {PreferredPort}."
                : $"Port {PreferredPort} zajmuje inny program, serwer działa na {port}. Plakat zadziała tylko, gdy w dniu gry Builder znów dostanie port {port} — lepiej zamknij program, który zajmuje {PreferredPort}.");
        }
        if (!hasNetworkName && host != LanAddressHelper.WindowsMobileHotspotAddress)
        {
            notes.Add(english
                ? $"The code contains the address {host}. If the laptop gets another address on the day, the poster stops working. Most reliable: Windows Mobile hotspot and its name and password entered above — phones join it on their own."
                : $"Kod zawiera adres {host}. Jeśli w dniu gry laptop dostanie inny adres, plakat przestanie działać. Najpewniej: Hotspot mobilny Windows i jego nazwa oraz hasło wpisane powyżej — telefon połączy się sam.");
        }
        return notes;
    }
}

/// <summary>Teksty plakatu A4 zależne od tego, skąd uczestnik weźmie paczkę.</summary>
internal static class PosterTextSpec
{
    public static IReadOnlyList<string> Steps(string? mode, bool radioTableShown, string? wifiName, bool english)
    {
        string m = PosterQrModeSpec.Normalize(mode);
        string first;
        if (m == PosterQrModeSpec.Cloud)
        {
            first = english
                ? "1. Install the Field TAK Hub app and scan the QR code above with it (internet needed)."
                : "1. Zainstaluj aplikację Field TAK Hub i zeskanuj nią kod QR powyżej (potrzebny internet).";
        }
        else if (m == PosterQrModeSpec.Wifi)
        {
            first = string.IsNullOrWhiteSpace(wifiName)
                ? (english
                    ? "1. Join the organizer's Wi-Fi and scan the QR code above with the Field TAK Hub app."
                    : "1. Połącz telefon z siecią Wi-Fi organizatora i zeskanuj kod QR powyżej aplikacją Field TAK Hub.")
                : (english
                    ? $"1. Near the organizer's laptop scan the QR code above with the Field TAK Hub app — the phone joins „{wifiName.Trim()}” and downloads the package."
                    : $"1. Przy laptopie organizatora zeskanuj kod QR powyżej aplikacją Field TAK Hub — telefon połączy się z siecią „{wifiName.Trim()}” i pobierze paczkę.");
        }
        else
        {
            first = english
                ? "1. Get the package from the organizer (QR code on their screen or a file) and open it in the Field TAK Hub app."
                : "1. Paczkę dostaniesz od organizatora (kod QR na jego ekranie albo plik) — otwórz ją w aplikacji Field TAK Hub.";
        }

        string second = english
            ? "2. Enter your callsign and confirm the ATAK, offline map and Meshtastic radio setup."
            : "2. Wpisz swój znak wywoławczy (callsign) i zatwierdź ustawienia ATAK, map offline i radia Meshtastic.";
        string third = radioTableShown
            ? (english
                ? "3. Set your voice radio from the table above. In an emergency use SOS MGRS in the app."
                : "3. Ustaw radio głosowe według tabeli powyżej. W razie wypadku użyj SOS MGRS w aplikacji.")
            : (english ? "3. In an emergency use SOS MGRS in the app." : "3. W razie wypadku użyj SOS MGRS w aplikacji.");
        return new[] { first, second, third };
    }

    /// <summary>Podpis pod kodem QR na plakacie. Null, gdy plakat nie ma kodu.</summary>
    public static string? QrCaption(string? mode, CloudProvider provider, WifiNetwork? wifi, bool english)
    {
        string m = PosterQrModeSpec.Normalize(mode);
        if (m == PosterQrModeSpec.Cloud)
        {
            string name = CloudLinkSpec.ProviderName(provider, english);
            string where = name.Length == 0 ? "" : " (" + name + ")";
            return english
                ? "Scan with the Field TAK Hub app · download over the internet" + where
                : "Zeskanuj aplikacją Field TAK Hub · pobieranie przez internet" + where;
        }
        if (m == PosterQrModeSpec.Wifi)
        {
            if (wifi == null)
                return english ? "Scan near the organizer's laptop · organizer's Wi-Fi" : "Zeskanuj przy laptopie organizatora · sieć Wi-Fi organizatora";
            string pass = string.IsNullOrEmpty(wifi.Password) ? "" : (english ? " · password: " : " · hasło: ") + wifi.Password;
            return (english ? "Scan near the organizer's laptop · Wi-Fi: " : "Zeskanuj przy laptopie organizatora · Wi-Fi: ") + wifi.Ssid + pass;
        }
        return null;
    }
}

/// <summary>Nazwy plików w nagłówkach HTTP: telefon czyta je jako ISO-8859-1, więc polskie litery zamieniały się w krzaczki.</summary>
internal static class AsciiText
{
    public static string FileName(string? name)
    {
        string text = (name ?? string.Empty).Replace('ł', 'l').Replace('Ł', 'L');
        var sb = new StringBuilder(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c >= 32 && c < 127 && c != '"' && c != '\\' ? c : '_');
        }
        string result = sb.ToString().Trim();
        return result.Length == 0 ? "paczka.ftak" : result;
    }
}

/// <summary>Paczki zbudowane wcześniej (np. przed ponownym uruchomieniem Buildera) w folderze out\&lt;STRONA&gt;\.</summary>
internal static class PackageFiles
{
    public static string? FindLatest(string? folder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return null;
            return new DirectoryInfo(folder).GetFiles("*.ftak", SearchOption.TopDirectoryOnly)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => f.FullName)
                .FirstOrDefault();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
