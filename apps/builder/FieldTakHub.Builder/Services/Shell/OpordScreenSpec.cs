using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FieldTakHub.Builder.Services.Shell;

/// <summary>Sekcje rozkazu w spisie po lewej stronie ekranu „Rozkaz OPORD” (etap 1 modułu OPORD).</summary>
internal enum OpordSection { Header = 0, Situation = 1, Mission = 2, Execution = 3, Signals = 4, Logistics = 5, Annexes = 6 }

/// <summary>Pogoda i światło dnia z Open-Meteo albo — bez prognozy — tylko Słońce i Księżyc liczone w Builderze.</summary>
internal sealed record MetocValues(
    bool ForecastOk,
    int? WeatherCode,
    int? CloudsPct,
    double? PressureHpa,
    double? TempMin,
    double? TempMax,
    double? FeelsMin,
    double? FeelsMax,
    int? HumidityPct,
    double? PrecipMm,
    int? PrecipChancePct,
    int? WindDeg,
    double? WindMs,
    double? GustMs,
    string Sunrise,
    string Sunset,
    string Bmnt,
    string Eent,
    int MoonPhase,
    int MoonPct);

/// <summary>Teksty dnia zapisywane w rozkazie (te same pola czyta telefon) i akapit do pola „B. Teren i pogoda”.</summary>
internal sealed record MetocTexts(
    string Condition,
    string Temperature,
    string Wind,
    string HumidityPrecip,
    string SunTimes,
    string MoonPhase,
    string Paragraph);

/// <summary>
/// Reguły i teksty ekranu „Rozkaz OPORD” (etap 1 modułu OPORD) bez WPF: sekcje i ich numery, daty dni, zdanie zadania
/// głównego z pól 5W, klucz SARNEG, liczniki tekstów przykładowych, znacznik zapisu projektu i teksty pogody.
/// </summary>
internal static class OpordScreenSpec
{
    public static readonly OpordSection[] Sections =
    {
        OpordSection.Header, OpordSection.Situation, OpordSection.Mission, OpordSection.Execution,
        OpordSection.Signals, OpordSection.Logistics, OpordSection.Annexes
    };

    // ------------------------------------------------------------------ sekcje

    public static string Number(OpordSection section) =>
        section == OpordSection.Annexes ? "Z" : ((int)section).ToString(CultureInfo.InvariantCulture);

    public static string Title(OpordSection section, bool english) => section switch
    {
        OpordSection.Header => english ? "Header" : "Nagłówek",
        OpordSection.Situation => english ? "Situation" : "Sytuacja",
        OpordSection.Mission => english ? "Mission" : "Misja",
        OpordSection.Execution => english ? "Execution" : "Wykonanie",
        OpordSection.Signals => english ? "Communications and signals" : "Łączność i sygnały",
        OpordSection.Logistics => english ? "Logistics" : "Logistyka",
        _ => english ? "Annexes" : "Załączniki"
    };

    /// <summary>Nagłówek karty sekcji i rozdziału wydruku: „1. SYTUACJA”, „ZAŁĄCZNIKI”.</summary>
    public static string Heading(OpordSection section, bool english)
    {
        string title = Title(section, english).ToUpperInvariant();
        return section == OpordSection.Annexes ? title : Number(section) + ". " + title;
    }

    public static OpordSection? Previous(OpordSection section) =>
        section == OpordSection.Header ? null : (OpordSection)((int)section - 1);

    public static OpordSection? Next(OpordSection section) =>
        section == OpordSection.Annexes ? null : (OpordSection)((int)section + 1);

    /// <summary>Znaczek w spisie: „1 przykład”, „2 przykłady”, „5 przykładów”.</summary>
    public static string SamplesBadge(int count, bool english) =>
        PackageStatusSpec.CountText(count, "przykład", "przykłady", "przykładów", "sample", "samples", english);

    /// <summary>Załączniki dołączone do rozkazu dnia: „role · zadania · mapa” albo „brak”.</summary>
    public static string AnnexesSummary(bool roles, bool tasks, bool map, bool english)
    {
        var parts = new List<string>();
        if (roles) parts.Add(english ? "roles" : "role");
        if (tasks) parts.Add(english ? "tasks" : "zadania");
        if (map) parts.Add(english ? "map" : "mapa");
        return parts.Count == 0 ? (english ? "none" : "brak") : string.Join(" · ", parts);
    }

    /// <summary>„W rozkazie: 2 z 3 dni” — dni zaznaczone do wydruku, Discorda i paczki.</summary>
    public static string InOrderText(int selected, int total, bool english)
    {
        if (english) return "In the order: " + selected + " of " + total + (total == 1 ? " day" : " days");
        return "W rozkazie: " + selected + " z " + total + (total == 1 ? " dnia" : " dni");
    }

    // ------------------------------------------------------------------ daty dni

    private static readonly string[] PlShortDays = { "ndz", "pon", "wt", "śr", "czw", "pt", "sob" };
    private static readonly string[] PlLongDays = { "niedziela", "poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota" };
    private static readonly string[] EnShortDays = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
    private static readonly string[] EnLongDays = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

    public static bool TryIsoDate(string? iso, out DateTime date) =>
        DateTime.TryParseExact((iso ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>
    /// Data wpisana w polu dnia: DD-MM-RRRR (21-12-2026, 1-2-2027), 21122026, a także 21.12.2026, 21.12.26 i 2026-12-21.
    /// </summary>
    public static bool TryParseDate(string? text, out string iso)
    {
        iso = "";
        string t = (text ?? "").Trim().Replace(" ", "");
        string[] formats =
        {
            "yyyy-MM-dd",
            "dd-MM-yyyy", "d-M-yyyy", "d-MM-yyyy", "dd-M-yyyy", "dd-MM-yy", "d-M-yy", "ddMMyyyy",
            "d.M.yyyy", "dd.MM.yyyy", "d.MM.yyyy", "dd.M.yyyy", "d.M.yy", "dd.MM.yy", "d/M/yyyy", "dd/MM/yyyy"
        };
        if (!DateTime.TryParseExact(t, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)) return false;
        if (date.Year < 2000 || date.Year > 2100) return false;
        iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>Data na wydruku, w Discordzie i w FRAGO: 29.11.2026.</summary>
    public static string DateInputText(string? iso) =>
        TryIsoDate(iso, out DateTime date) ? date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : (iso ?? "").Trim();

    /// <summary>Zapis daty w polu dnia (z kalendarzem): DD-MM-RRRR, np. 21-12-2026.</summary>
    public const string DateFieldPattern = "dd-MM-yyyy";

    /// <summary>Data w polu dnia do edycji: 21-12-2026.</summary>
    public static string DateFieldText(string? iso) =>
        TryIsoDate(iso, out DateTime date) ? DateFieldText(date) : (iso ?? "").Trim();

    public static string DateFieldText(DateTime date) => date.ToString(DateFieldPattern, CultureInfo.InvariantCulture);

    /// <summary>Etykieta dnia w pasku dni: „Dzień 1 · ndz 29.11”.</summary>
    public static string DayChip(string? title, string? iso, bool english)
    {
        string name = string.IsNullOrWhiteSpace(title) ? (english ? "Day" : "Dzień") : title.Trim();
        if (!TryIsoDate(iso, out DateTime date)) return name;
        string day = (english ? EnShortDays : PlShortDays)[(int)date.DayOfWeek];
        return name + " · " + day + " " + date.ToString("dd.MM", CultureInfo.InvariantCulture);
    }

    /// <summary>Data pod nagłówkiem sekcji: „niedziela 29.11.2026”.</summary>
    public static string LongDate(string? iso, bool english)
    {
        if (!TryIsoDate(iso, out DateTime date)) return "";
        string day = (english ? EnLongDays : PlLongDays)[(int)date.DayOfWeek];
        return day + " " + date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------ misja

    /// <summary>
    /// Zadanie główne z pól kto, co, kiedy, gdzie, po co: jedno zdanie, przecinek przed celem i kropka na końcu.
    /// Pola zawierają własne przyimki („na wzgórzu 412”, „w celu…”), więc zdanie powstaje tak samo po polsku i po angielsku.
    /// </summary>
    public static string MissionSentence(string? who, string? what, string? when, string? where, string? why)
    {
        string head = string.Join(" ", new[] { who, what, when, where }.Select(OneLine).Where(s => s.Length > 0));
        string purpose = OneLine(why).TrimStart(',', ' ');
        string text = head.TrimEnd(',', ' ');
        if (purpose.Length > 0) text = text.Length == 0 ? purpose : text + ", " + purpose;
        text = text.Trim();
        if (text.Length == 0) return "";
        char last = text[text.Length - 1];
        return last == '.' || last == '!' || last == '?' ? text : text + ".";
    }

    private static string OneLine(string? value) =>
        string.Join(" ", (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // ------------------------------------------------------------------ SARNEG

    /// <summary>Stan klucza SARNEG: litery do siatki 0–9 (brakujące jako „·”) i opis przy polu.</summary>
    internal sealed record SarnegState(bool Valid, string Letters, string Text);

    public static SarnegState Sarneg(string? key, bool english)
    {
        string clean = SarnegDictionaryService.NormalizePolishChars(key ?? "").Trim();
        string letters = (clean.Length >= 10 ? clean.Substring(0, 10) : clean.PadRight(10, '·'));
        if (clean.Length == 0)
            return new SarnegState(false, letters, english ? "type 10 different letters or draw a key" : "wpisz 10 różnych liter albo wylosuj klucz");
        if (!clean.All(char.IsLetter))
            return new SarnegState(false, letters, english ? "letters only, no spaces or digits" : "same litery, bez spacji i cyfr");
        if (clean.Length != 10)
            return new SarnegState(false, letters, english ? clean.Length + " of 10 letters" : "wpisano " + clean.Length + " z 10 liter");
        var repeated = clean.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key.ToString()).ToList();
        if (repeated.Count > 0)
            return new SarnegState(false, letters, (english ? "repeated letters: " : "litery się powtarzają: ") + string.Join(", ", repeated));
        return new SarnegState(true, letters, english ? "10 different letters" : "10 różnych liter");
    }

    // ------------------------------------------------------------------ łączność

    /// <summary>Kanał w polach rozkazu czytanych przez telefon: częstotliwość z pasmem i rola z tonem.</summary>
    public static (string Frequency, string Channel) ChannelFields(string? role, string? band, string? freq, string? tone)
    {
        string f = Join(" · ", freq, band);
        string c = Join(" · ", role, tone);
        return (f, c);
    }

    /// <summary>Tabela kanałów jako tekst (telefon pokazuje ją czcionką o stałej szerokości).</summary>
    public static string ChannelsTableText(IEnumerable<(string Role, string Band, string Freq, string Tone)> rows)
    {
        var lines = rows
            .Select(r => Join(" — ", r.Role, r.Band, r.Freq, r.Tone))
            .Where(l => l.Length > 0)
            .ToList();
        return string.Join("\n", lines);
    }

    /// <summary>Jedna linia o kanale Meshtastic, serwerze TAK i numerze SOS strony (ekran, wydruk, telefon).</summary>
    public static string MeshSummary(string? channel, string? region, string? preset, string? server, string? phone, bool english)
    {
        var parts = new List<string> { "Meshtastic " + Join(" · ", channel, region, preset) };
        parts.Add(string.IsNullOrWhiteSpace(server)
            ? (english ? "TAK server: none (mesh only)" : "Serwer TAK: brak (tylko mesh)")
            : (english ? "TAK server " : "Serwer TAK ") + server.Trim());
        parts.Add(string.IsNullOrWhiteSpace(phone)
            ? (english ? "SOS: no number" : "SOS: brak numeru")
            : "SOS " + phone.Trim());
        return string.Join(" · ", parts.Select(p => p.Trim()));
    }

    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Select(p => (p ?? "").Trim()).Where(p => p.Length > 0));

    // ------------------------------------------------------------------ zapis projektu

    /// <summary>Znaczek w nagłówku ekranu: czy rozkaz jest już w pliku projektu .fthproj.</summary>
    public static (StatusLevel Level, string Text) SavedBadge(bool hasFile, bool unsaved, DateTime? savedAt, bool english)
    {
        if (!hasFile)
            return (StatusLevel.Warning, english ? "Project not saved yet · Ctrl+S" : "Projekt bez pliku · Ctrl+S");
        if (unsaved)
            return (StatusLevel.Warning, english ? "Unsaved changes · Ctrl+S" : "Niezapisane zmiany · Ctrl+S");
        string time = savedAt.HasValue ? " · " + savedAt.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
        return (StatusLevel.Ok, (english ? "Saved in the project" : "Zapisano w projekcie") + time);
    }

    // ------------------------------------------------------------------ pogoda i światło

    /// <summary>Kafelek pogody: pierwsza część tekstu dnia (do „ · ”) jako wartość, reszta pod nią.</summary>
    public static (string Main, string Sub) Tile(string? value)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0 || v == "-" || v == "--") return ("—", "");
        int cut = v.IndexOf(" · ", StringComparison.Ordinal);
        return cut < 0 ? (v, "") : (v.Substring(0, cut), v.Substring(cut + 3));
    }

    /// <summary>Faza Księżyca (0 nów … 7 ubywający sierp) i oświetlenie tarczy w procentach o 22:00 UTC danego dnia.</summary>
    public static (int Phase, int Pct) Moon(DateTime date)
    {
        var knownNewMoon = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        var sample = new DateTime(date.Year, date.Month, date.Day, 22, 0, 0, DateTimeKind.Utc);
        const double synodicMonth = 29.53058867;
        double days = (sample - knownNewMoon).TotalDays;
        double fraction = (((days % synodicMonth) + synodicMonth) % synodicMonth) / synodicMonth;
        int pct = (int)Math.Round(0.5 * (1.0 - Math.Cos(2.0 * Math.PI * fraction)) * 100.0);
        int phase = fraction < 0.04 || fraction >= 0.96 ? 0
            : fraction < 0.21 ? 1
            : fraction < 0.29 ? 2
            : fraction < 0.46 ? 3
            : fraction < 0.54 ? 4
            : fraction < 0.71 ? 5
            : fraction < 0.79 ? 6
            : 7;
        return (phase, pct);
    }

    public static string MoonName(int phase, bool english) => phase switch
    {
        0 => english ? "New moon" : "Nów",
        1 => english ? "Waxing crescent" : "Przybywający sierp",
        2 => english ? "First quarter" : "Pierwsza kwadra",
        3 => english ? "Waxing gibbous" : "Przybywający garb",
        4 => english ? "Full moon" : "Pełnia",
        5 => english ? "Waning gibbous" : "Ubywający garb",
        6 => english ? "Last quarter" : "Ostatnia kwadra",
        _ => english ? "Waning crescent" : "Ubywający sierp"
    };

    public static string NightLight(int pct, bool english) =>
        pct >= 55 ? (english ? "bright night" : "jasna noc")
        : pct >= 20 ? (english ? "moderately bright night" : "umiarkowanie jasna noc")
        : (english ? "dark night (IR recommended)" : "ciemna noc (zalecana podczerwień)");

    /// <summary>Kod pogody WMO z Open-Meteo po polsku albo po angielsku.</summary>
    public static string WeatherName(int code, bool english) => code switch
    {
        0 => english ? "clear sky" : "bezchmurnie",
        1 => english ? "mainly clear" : "przeważnie słonecznie",
        2 => english ? "partly cloudy" : "częściowe zachmurzenie",
        3 => english ? "overcast" : "pochmurno",
        45 or 48 => english ? "fog" : "mgła",
        51 or 53 or 55 or 56 or 57 => english ? "drizzle" : "mżawka",
        61 or 63 or 65 or 66 or 67 => english ? "rain" : "deszcz",
        71 or 73 or 75 or 77 => english ? "snow" : "śnieg",
        80 or 81 or 82 => english ? "rain showers" : "przelotny deszcz",
        85 or 86 => english ? "snow showers" : "przelotny śnieg",
        95 or 96 or 99 => english ? "thunderstorm" : "burza",
        _ => english ? "variable clouds" : "zmienne zachmurzenie"
    };

    public static string Cardinal(int degrees)
    {
        string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        return dirs[(int)Math.Round((((degrees % 360) + 360) % 360) / 45.0) % 8];
    }

    /// <summary>Teksty dnia z pogody: krótkie, z „ · ” między częściami (kafelki na ekranie, wydruk i telefon).</summary>
    public static MetocTexts ComposeMetoc(MetocValues v, string? dateIso, bool english)
    {
        var culture = english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");
        string Num(double value, string format) => value.ToString(format, culture).Replace("-", "−");
        string Deg(double value) => Num(Math.Round(value), "0");

        string condition = "", temperature = "", wind = "", humidity = "";
        if (v.ForecastOk)
        {
            var conditionParts = new List<string>();
            if (v.WeatherCode.HasValue) conditionParts.Add(Capitalize(WeatherName(v.WeatherCode.Value, english)));
            if (v.CloudsPct.HasValue) conditionParts.Add((english ? "clouds " : "zachmurzenie ") + v.CloudsPct.Value + "%");
            string visibility = Visibility(v, english);
            if (visibility.Length > 0) conditionParts.Add((english ? "visibility " : "widoczność ") + visibility);
            if (v.PressureHpa.HasValue) conditionParts.Add(Num(Math.Round(v.PressureHpa.Value), "0") + " hPa");
            condition = string.Join(" · ", conditionParts);

            if (v.TempMin.HasValue && v.TempMax.HasValue)
            {
                temperature = Deg(v.TempMin.Value) + " … " + Deg(v.TempMax.Value) + " °C";
                if (v.FeelsMin.HasValue && v.FeelsMax.HasValue)
                    temperature += " · " + (english ? "feels like " : "odczuwalna ") + Deg(v.FeelsMin.Value) + " … " + Deg(v.FeelsMax.Value) + " °C";
            }

            if (v.WindMs.HasValue)
            {
                string dir = v.WindDeg.HasValue ? Cardinal(v.WindDeg.Value) + " " : "";
                wind = dir + Num(Math.Round(v.WindMs.Value), "0") + " m/s";
                if (v.GustMs.HasValue) wind += " · " + (english ? "gusts " : "porywy ") + Num(Math.Round(v.GustMs.Value), "0") + " m/s";
            }

            var humidityParts = new List<string>();
            if (v.HumidityPct.HasValue) humidityParts.Add((english ? "humidity " : "wilgotność ") + v.HumidityPct.Value + "%");
            if (v.PrecipMm.HasValue)
            {
                string precip = (english ? "precipitation " : "opady ") + Num(v.PrecipMm.Value, "0.0") + " mm";
                if (v.PrecipChancePct.HasValue) precip += " (" + v.PrecipChancePct.Value + "%)";
                humidityParts.Add(precip);
            }
            humidity = string.Join(" · ", humidityParts);
        }

        string sun = Join(" – ", v.Sunrise, v.Sunset);
        string twilight = Join(" · ", string.IsNullOrWhiteSpace(v.Bmnt) ? "" : "BMNT " + v.Bmnt, string.IsNullOrWhiteSpace(v.Eent) ? "" : "EENT " + v.Eent);
        string sunTimes = Join(" · ", sun, twilight);
        string moon = MoonName(v.MoonPhase, english) + " · " + v.MoonPct + "% · " + NightLight(v.MoonPct, english);

        var sb = new StringBuilder();
        sb.Append(english ? "Weather (METOC) " : "Pogoda (METOC) ").Append(DateInputText(dateIso)).Append(": ");
        if (v.ForecastOk)
        {
            var parts = new List<string>();
            if (v.WeatherCode.HasValue) parts.Add(WeatherName(v.WeatherCode.Value, english));
            if (temperature.Length > 0) parts.Add(temperature.Split(new[] { " · " }, StringSplitOptions.None)[0]);
            if (wind.Length > 0) parts.Add((english ? "wind " : "wiatr ") + wind.Replace(" · ", " (") + (wind.Contains(" · ") ? ")" : ""));
            if (humidity.Length > 0) parts.Add(humidity.Replace(" · ", ", "));
            sb.Append(parts.Count == 0 ? (english ? "no forecast values" : "prognoza bez wartości") : string.Join(", ", parts)).Append(". ");
        }
        else
        {
            sb.Append(english ? "no forecast. " : "brak prognozy. ");
        }
        if (sun.Length > 0)
        {
            sb.Append(english ? "Sun " : "Słońce ").Append(v.Sunrise).Append('–').Append(v.Sunset);
            if (twilight.Length > 0) sb.Append(" (").Append(twilight.Replace(" · ", ", ")).Append(')');
            sb.Append(". ");
        }
        sb.Append(english ? "Moon: " : "Księżyc: ").Append(MoonName(v.MoonPhase, english).ToLowerInvariant())
          .Append(", ").Append(v.MoonPct).Append("% — ").Append(NightLight(v.MoonPct, english)).Append('.');

        return new MetocTexts(condition, temperature, wind, humidity, sunTimes, moon, sb.ToString());
    }

    private static string Visibility(MetocValues v, bool english)
    {
        if (v.WeatherCode is 45 or 48) return english ? "reduced (fog)" : "ograniczona (mgła)";
        if (v.PrecipMm.HasValue && v.PrecipMm.Value > 5.0) return english ? "moderate (precipitation)" : "umiarkowana (opady)";
        return v.WeatherCode.HasValue ? (english ? "good" : "dobra") : "";
    }

    private static string Capitalize(string text) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

    private const string LegacyMetocMarkerPl = "[PROGNOZA POGODY I DANE ŚWIETLNE METOC";
    private const string LegacyMetocMarkerEn = "[METOC WEATHER & LIGHT REPORT";

    /// <summary>
    /// Pole „B. Teren i pogoda” po pobraniu prognozy: tekst organizatora zostaje, poprzedni akapit pogody
    /// (także dawny blok „🌦️ [PROGNOZA POGODY…]”) zastępuje nowy.
    /// </summary>
    public static string WithMetocParagraph(string? existing, string paragraph)
    {
        string body = WithoutMetocParagraph(existing);
        return body.Length == 0 ? paragraph : body + "\n" + paragraph;
    }

    /// <summary>Pole „B. Teren i pogoda” bez akapitu pogody (nowy dzień: pogoda poprzedniego dnia nie przechodzi dalej).</summary>
    public static string WithoutMetocParagraph(string? existing)
    {
        string text = (existing ?? "").Replace("\r\n", "\n");
        int legacy = text.IndexOf(LegacyMetocMarkerPl, StringComparison.Ordinal);
        if (legacy < 0) legacy = text.IndexOf(LegacyMetocMarkerEn, StringComparison.Ordinal);
        if (legacy >= 0)
        {
            int lineStart = legacy == 0 ? 0 : text.LastIndexOf('\n', legacy - 1) + 1;
            text = text.Substring(0, lineStart);
        }
        var kept = text.Split('\n').Where(line => !IsMetocLine(line));
        return string.Join("\n", kept).TrimEnd();
    }

    private static bool IsMetocLine(string line)
    {
        string t = line.TrimStart();
        return t.StartsWith("Pogoda (METOC)", StringComparison.Ordinal) || t.StartsWith("Weather (METOC)", StringComparison.Ordinal);
    }

    /// <summary>Podpis pod kafelkami: skąd i kiedy jest prognoza.</summary>
    public static string MetocSource(bool forecastOk, DateTime fetchedAt, bool english)
    {
        string when = fetchedAt.ToString("dd.MM HH:mm", CultureInfo.InvariantCulture);
        return forecastOk
            ? (english ? "Open-Meteo · fetched " : "Open-Meteo · pobrano ") + when
            : (english ? "Sun and Moon calculated by the Builder · " : "Słońce i Księżyc policzone w Builderze · ") + when;
    }

    /// <summary>Opis rejonu dnia, gdy organizator nie wpisał miejscowości: obszar AO zaznaczony na mapie.</summary>
    public static string AoLocationName(string? mgrs, bool english) =>
        string.IsNullOrWhiteSpace(mgrs) ? "" : (english ? "AO from the map (MGRS " : "Obszar AO z mapy (MGRS ") + mgrs.Trim() + ")";
}
