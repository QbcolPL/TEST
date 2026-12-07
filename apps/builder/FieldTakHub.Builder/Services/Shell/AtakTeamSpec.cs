using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FieldTakHub.Builder.Services.Shell;

/// <summary>
/// Kolor zespołu w ATAK (ustawienie locationTeam). ATAK ma 14 stałych kolorów zespołu, a kolor strony w Builderze jest
/// dowolny — strona dostaje kolor wybrany na karcie strony („Kolor w ATAK”) albo, przy „Automatycznie”, najbliższy
/// kolorowi strony. Builder zapisuje wynik w paczce (pole AtakTeam w config.json), telefon ustawia go w ATAK przy
/// „Wyślij do ATAK”. Dobór najbliższego koloru jest taki sam w aplikacji Android (core/Atak.kt, nearestTeam) — dla
/// paczek bez pola AtakTeam. Bez WPF — testowane w FieldTakHub.Builder.Tests.
/// </summary>
internal static class AtakTeamSpec
{
    /// <summary>Pole paczki (config.json) i pliku projektu z kolorem zespołu.</summary>
    public const string JsonKey = "AtakTeam";

    /// <summary>Kolor zespołu: wartość dla ATAK, nazwa po polsku i kolor, którym ATAK rysuje zespół (Icon2525cIconAdapter.teamToColor).</summary>
    public sealed record Team(string Value, string Polish, string Hex);

    /// <summary>Zespoły ATAK w kolejności z ATAK (res/values/arrays.xml, squad_values). Telefon: Atak.TEAM_COLORS.</summary>
    public static readonly IReadOnlyList<Team> Teams = new[]
    {
        new Team("White", "Biały", "#FFFFFF"),
        new Team("Yellow", "Żółty", "#FFFF00"),
        new Team("Orange", "Pomarańczowy", "#FF7700"),
        new Team("Magenta", "Fuksja", "#FF00FF"),
        new Team("Red", "Czerwony", "#FF0000"),
        new Team("Maroon", "Bordowy", "#7F0000"),
        new Team("Purple", "Fioletowy", "#7F007F"),
        new Team("Dark Blue", "Granatowy", "#00007F"),
        new Team("Blue", "Niebieski", "#0000FF"),
        new Team("Cyan", "Cyjan", "#00FFFF"),
        new Team("Teal", "Morski", "#007F7F"),
        new Team("Green", "Zielony", "#00FF00"),
        new Team("Dark Green", "Ciemnozielony", "#007F00"),
        new Team("Brown", "Brązowy", "#A0714F")
    };

    /// <summary>Zespół o tej nazwie (bez względu na wielkość liter) albo null.</summary>
    public static Team? Find(string? value)
    {
        string v = (value ?? string.Empty).Trim();
        if (v.Length == 0) return null;
        return Teams.FirstOrDefault(t => string.Equals(t.Value, v, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Nazwa w pisowni ATAK („dark blue” → „Dark Blue”); pusta dla „Automatycznie” i dla nazw, których ATAK nie zna.</summary>
    public static string Normalize(string? value) => Find(value)?.Value ?? string.Empty;

    /// <summary>Kolor zespołu w paczce: wybrany na karcie strony, a bez wyboru — najbliższy kolorowi strony.</summary>
    public static string Resolve(string? chosen, string? colorHex)
    {
        string team = Normalize(chosen);
        return team.Length > 0 ? team : Nearest(colorHex);
    }

    /// <summary>Kolor, którym ATAK rysuje zespół („#RRGGBB”); pusty dla nieznanej nazwy.</summary>
    public static string HexOf(string? value) => Find(value)?.Hex ?? string.Empty;

    /// <summary>„Niebieski (Blue)” po polsku, „Blue” po angielsku; nieznana nazwa bez zmian.</summary>
    public static string Label(string? value, bool english)
    {
        var team = Find(value);
        if (team == null) return (value ?? string.Empty).Trim();
        return english ? team.Value : team.Polish + " (" + team.Value + ")";
    }

    // ── Lista wyboru na karcie strony ──

    private const string AutoPl = "Automatycznie — z koloru strony";
    private const string AutoEn = "Automatic — from the faction colour";

    /// <summary>Pozycja „Automatycznie” listy wyboru.</summary>
    public static string AutoChoice(bool english) => english ? AutoEn : AutoPl;

    /// <summary>Lista wyboru: „Automatycznie”, potem 14 zespołów ATAK.</summary>
    public static string[] Choices(bool english) =>
        new[] { AutoChoice(english) }.Concat(Teams.Select(t => Label(t.Value, english))).ToArray();

    /// <summary>Pozycja listy dla zapisanej wartości strony (pusta albo nieznana → „Automatycznie”).</summary>
    public static string ChoiceFor(string? value, bool english)
    {
        string team = Normalize(value);
        return team.Length == 0 ? AutoChoice(english) : Label(team, english);
    }

    /// <summary>Wartość strony z pozycji listy (w obu językach); „Automatycznie” → pusta.</summary>
    public static string FromChoice(string? choice)
    {
        string c = (choice ?? string.Empty).Trim();
        if (c.Length == 0 || c == AutoPl || c == AutoEn) return string.Empty;
        var team = Teams.FirstOrDefault(t => c == Label(t.Value, false) || c == Label(t.Value, true));
        return team?.Value ?? Normalize(c);
    }

    /// <summary>Tekst obok listy: który kolor telefon ustawi w ATAK.</summary>
    public static string ResultText(string? team, bool english)
    {
        string label = Label(team, english);
        if (label.Length == 0) return english ? "no colour — set the faction colour" : "brak — ustaw kolor strony";
        return english ? "ATAK: " + label : "w ATAK: " + label;
    }

    /// <summary>Podpowiedź listy na karcie strony.</summary>
    public static string ToolTip(bool english) => english
        ? "ATAK has 14 fixed team colours. The phone sets this one as ATAK's \"My Team\" with \"Send to ATAK\". "
          + "Automatic picks the one closest to the faction colour."
        : "ATAK ma 14 stałych kolorów zespołu. Telefon ustawia ten w ATAK jako „Mój zespół” (My Team) przy „Wyślij do ATAK”. "
          + "„Automatycznie” wybiera najbliższy kolorowi strony.";

    // ── Najbliższy zespół do koloru strony ──

    /// <summary>Poniżej tego nasycenia (chroma OKLab) kolor jest szary — ATAK nie ma szarego ani czarnego zespołu, więc dostaje White.</summary>
    private const double NeutralChroma = 0.035;

    /// <summary>
    /// Odcienie wzorcowe zespołów (bez White): kolor, którym rysuje ATAK, i odcienie, które zwykle wybiera się dla
    /// tego koloru. Kolory ATAK są czyste (#0000FF, #00007F), a „niebieska” strona ma raczej #2684FF — porównywany
    /// tylko z kolorami ATAK typowy kolor strony trafiał często w ciemny wariant albo sąsiedni odcień.
    /// Telefon: Atak.TEAM_REFERENCES — ta sama lista i reguła.
    /// </summary>
    private static readonly (string Team, int[] Shades)[] ReferenceShades =
    {
        ("Yellow", new[] { 0xFFFF00, 0xFFEB3B, 0xF1C40F }),
        ("Orange", new[] { 0xFF7700, 0xFF9800, 0xE67E22 }),
        ("Magenta", new[] { 0xFF00FF, 0xE84393 }),
        ("Red", new[] { 0xFF0000, 0xF44336, 0xE74C3C }),
        ("Maroon", new[] { 0x7F0000, 0x8E1B1B }),
        ("Purple", new[] { 0x7F007F, 0x9C27B0, 0x8E44AD }),
        ("Dark Blue", new[] { 0x00007F, 0x0D47A1, 0x1A237E }),
        ("Blue", new[] { 0x0000FF, 0x2196F3, 0x2684FF }),
        ("Cyan", new[] { 0x00FFFF, 0x00BCD4 }),
        ("Teal", new[] { 0x007F7F, 0x009688 }),
        ("Green", new[] { 0x00FF00, 0x4CAF50, 0x2ECC71 }),
        ("Dark Green", new[] { 0x007F00, 0x1B5E20, 0x2E7D32 }),
        ("Brown", new[] { 0xA0714F, 0x795548, 0x8B4513 })
    };

    private static readonly (string Team, Lch Color)[] References =
        ReferenceShades.SelectMany(r => r.Shades.Select(rgb => (r.Team, ToLch(rgb)))).ToArray();

    /// <summary>
    /// Zespół ATAK najbliższy kolorowi strony: szary → White, inaczej zespół najbliższego odcienia wzorcowego w OKLCh —
    /// najpierw odcień (2 × różnica / 180°), potem jasność, potem połowa różnicy nasycenia. Pusty, gdy kolor jest nieczytelny.
    /// </summary>
    public static string Nearest(string? colorHex)
    {
        if (!TryParseHex(colorHex, out int rgb)) return string.Empty;
        var c = ToLch(rgb);
        if (c.C < NeutralChroma) return "White";
        string best = string.Empty;
        double bestScore = double.MaxValue;
        foreach (var (team, t) in References)
        {
            double dh = Math.Abs(c.H - t.H);
            if (dh > 180.0) dh = 360.0 - dh;
            double score = 2.0 * dh / 180.0 + Math.Abs(c.L - t.L) + 0.5 * Math.Abs(c.C - t.C);
            if (score < bestScore)
            {
                bestScore = score;
                best = team;
            }
        }
        return best;
    }

    /// <summary>„#RGB”, „#RRGGBB” albo „#AARRGGBB” (z przezroczystością, jak w WPF) → kolor RGB.</summary>
    public static bool TryParseHex(string? hex, out int rgb)
    {
        rgb = 0;
        string h = (hex ?? string.Empty).Trim();
        if (h.StartsWith("#", StringComparison.Ordinal)) h = h.Substring(1);
        if (h.Length == 3) h = string.Concat(h.Select(ch => new string(ch, 2)));
        else if (h.Length == 8) h = h.Substring(2);
        if (h.Length != 6 || !h.All(Uri.IsHexDigit)) return false;
        return int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb);
    }

    /// <summary>Jasność, nasycenie (chroma) i kąt odcienia (stopnie) koloru w przestrzeni OKLab.</summary>
    private readonly record struct Lch(double L, double C, double H);

    private static double Linear(int channel)
    {
        double c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static Lch ToLch(int rgb)
    {
        double r = Linear((rgb >> 16) & 0xFF);
        double g = Linear((rgb >> 8) & 0xFF);
        double b = Linear(rgb & 0xFF);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        double lightness = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
        double a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
        double bb = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
        double h = Math.Atan2(bb, a) * 180.0 / Math.PI;
        if (h < 0) h += 360.0;
        return new Lch(lightness, Math.Sqrt(a * a + bb * bb), h);
    }
}
