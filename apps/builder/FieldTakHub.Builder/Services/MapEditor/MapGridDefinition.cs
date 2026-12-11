using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FieldTakHub.Builder.Services.MapEditor;

/// <summary>Stan arkusza i siatki w chwili zapisu mapy — dane wejściowe opisu siatki.</summary>
internal sealed record MapGridSheetState(
    double CanvasWidthPx,
    double CanvasHeightPx,
    double CenterLat,
    double CenterLon,
    int Zoom,
    double MetersPerPixel,
    int ScaleDenominator,
    double North,
    double South,
    double East,
    double West,
    string CoordSystem,
    bool SectorGridOverlay,
    double MainGridOpacity,
    int SectorSizeMeters,
    string SectorSubdivisionLabel,
    string MgrsSubdivisionLabel,
    string Wgs84FormatLabel);

/// <summary>
/// Opis siatki arkusza (fth_grid.json), zapisywany w pliku KMZ mapy obok obrazu GRG.
/// Dzięki niemu inny program (np. asystent SZTAB-AI) liczy te same kody sektorów (A1, B2…), keypad
/// i kratki MGRS, które widać na arkuszu. Wzory są te same co w RenderMetricSectorGridAndRulersOnContext,
/// FormatSectorCoordinateForLatLon i przy rysowaniu siatki MGRS w generatorze map.
/// </summary>
internal static class MapGridDefinition
{
    public const string EntryName = "fth_grid.json";
    public const string Kind = "fth-grid";
    public const int Version = 1;

    /// <summary>Bok sektora na arkuszu w pikselach — jak przy rysowaniu siatki sektorowej.</summary>
    public static double SectorPixels(int sectorSizeMeters, double metersPerPixel) =>
        Math.Max(24.0, Math.Clamp(sectorSizeMeters, 10, 5000) / metersPerPixel);

    /// <summary>Podział sektora według pozycji listy „Podział wewnątrz każdego sektora”.</summary>
    public static string SectorSubdivision(string label)
    {
        string l = label ?? "";
        if (l.Contains("Keypad")) return "keypad";
        if (l.Contains("A, B, C, D") || l.Contains("A,B,C,D")) return "quarters-abcd";
        if (l.Contains("NW")) return "quarters-nwse";
        if (l.Contains("4×4") || l.Contains("4x4")) return "grid-4x4";
        return "none";
    }

    /// <summary>Krok siatki MGRS w metrach — podwajany, dopóki oczko ma mniej niż 32 px, jak na arkuszu.</summary>
    public static int MgrsStepMeters(string mgrsSubdivisionLabel, double metersPerPixel)
    {
        string l = mgrsSubdivisionLabel ?? "";
        int step = l.Contains("250") ? 250 : (l.Contains("500") ? 500 : 100);
        while (step / metersPerPixel < 32.0 && step < 10000) step *= 2;
        return step;
    }

    /// <summary>Podział oczka MGRS rysowany na arkuszu: quarters (ćwiartki), keypad (1–9) albo none.</summary>
    public static string MgrsSubdivision(string label)
    {
        string l = label ?? "";
        if (l.Contains("50 m")) return "quarters";
        if (l.Contains("33 m")) return "keypad";
        return "none";
    }

    public static JsonObject Build(MapGridSheetState s, string generator, DateTime createdUtc)
    {
        double sectorPx = SectorPixels(s.SectorSizeMeters, s.MetersPerPixel);
        int columns = Math.Min(64, (int)Math.Ceiling(s.CanvasWidthPx / sectorPx));
        int rows = Math.Min(64, (int)Math.Ceiling(s.CanvasHeightPx / sectorPx));
        string coordSystem = s.CoordSystem ?? "";
        bool sectorsVisible = (s.SectorGridOverlay || coordSystem.Contains("Sektorowa")) && s.MainGridOpacity > 0.02;

        return new JsonObject
        {
            ["kind"] = Kind,
            ["version"] = Version,
            ["generator"] = generator ?? "",
            ["createdUtc"] = createdUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["coordSystem"] = coordSystem,
            ["projection"] = "EPSG:3857",
            ["canvas"] = new JsonObject
            {
                ["widthPx"] = s.CanvasWidthPx,
                ["heightPx"] = s.CanvasHeightPx,
                ["centerLat"] = s.CenterLat,
                ["centerLon"] = s.CenterLon,
                ["zoom"] = s.Zoom,
                ["metersPerPixel"] = s.MetersPerPixel,
                ["scaleDenominator"] = s.ScaleDenominator,
                ["north"] = s.North,
                ["south"] = s.South,
                ["east"] = s.East,
                ["west"] = s.West
            },
            ["sectorGrid"] = new JsonObject
            {
                ["visible"] = sectorsVisible,
                ["sizeMeters"] = Math.Clamp(s.SectorSizeMeters, 10, 5000),
                ["sectorPx"] = sectorPx,
                ["columns"] = columns,
                ["rows"] = rows,
                ["origin"] = "top-left",
                ["subdivision"] = SectorSubdivision(s.SectorSubdivisionLabel),
                ["subdivisionLabel"] = s.SectorSubdivisionLabel ?? ""
            },
            ["mgrsGrid"] = new JsonObject
            {
                ["stepMeters"] = MgrsStepMeters(s.MgrsSubdivisionLabel, s.MetersPerPixel),
                ["subdivision"] = MgrsSubdivision(s.MgrsSubdivisionLabel),
                ["subdivisionLabel"] = s.MgrsSubdivisionLabel ?? ""
            },
            ["wgs84LabelFormat"] = s.Wgs84FormatLabel ?? ""
        };
    }

    public static string ToJson(MapGridSheetState s, string generator, DateTime createdUtc) =>
        Build(s, generator, createdUtc).ToJsonString(new JsonSerializerOptions { WriteIndented = true });
}
