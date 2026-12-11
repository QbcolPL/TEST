using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.MapEditor;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>Opis siatki arkusza (fth_grid.json) w pliku KMZ mapy — dla programów, które liczą sektory jak arkusz.</summary>
public class MapGridDefinitionTests
{
    // Arkusz A3 poziomo w skali 1:5000: 420 mm × 5000 = 2100 m na 1600 px.
    private const double Mpp = 2100.0 / 1600.0;

    private static MapGridSheetState Sheet(string coordSystem = "MGRS / UTM (Siatka wojskowa w metrach)", int sectorMeters = 250,
        bool overlay = true, double opacity = 0.85, string mgrsLabel = "Co 33 m (Keypad 1-9)", double mpp = Mpp) =>
        new MapGridSheetState(1600, 1131, 49.849444, 18.812667, 16, mpp, 5000, 49.856111, 49.842776, 18.827295, 18.798039,
            coordSystem, overlay, opacity, sectorMeters, "Keypad 1-9 (3×3)", mgrsLabel,
            "DMS (49°50'58\"N) — Stopnie Minuty Sekundy");

    [Fact]
    public void SectorPixelsMatchTheSheetDrawing()
    {
        Assert.Equal(250 / Mpp, MapGridDefinition.SectorPixels(250, Mpp), 9);
        Assert.Equal(24.0, MapGridDefinition.SectorPixels(10, Mpp), 9);
        Assert.Equal(5000 / Mpp, MapGridDefinition.SectorPixels(9000, Mpp), 9);
    }

    [Theory]
    [InlineData("Keypad 1-9 (3×3)", "keypad")]
    [InlineData("Ćwiartki A, B, C, D (2×2)", "quarters-abcd")]
    [InlineData("Ćwiartki NW, NE, SW, SE (2×2)", "quarters-nwse")]
    [InlineData("Siatka 4×4 (16 podsektorów)", "grid-4x4")]
    [InlineData("Brak podziału (Tylko sektory A1, B2...)", "none")]
    public void SectorSubdivisionFollowsTheListEntries(string label, string expected) =>
        Assert.Equal(expected, MapGridDefinition.SectorSubdivision(label));

    [Theory]
    [InlineData("Co 33 m (Keypad 1-9)", "keypad")]
    [InlineData("Co 50 m (Ćwiartki A,B,C,D)", "quarters")]
    [InlineData("Brak podziału (Tylko 100 m)", "none")]
    public void MgrsSubdivisionFollowsTheListEntries(string label, string expected) =>
        Assert.Equal(expected, MapGridDefinition.MgrsSubdivision(label));

    [Fact]
    public void MgrsStepDoublesWhenCellsAreTooSmall()
    {
        Assert.Equal(100, MapGridDefinition.MgrsStepMeters("Co 33 m (Keypad 1-9)", Mpp));
        Assert.Equal(200, MapGridDefinition.MgrsStepMeters("Co 33 m (Keypad 1-9)", 5.0));
        Assert.Equal(500, MapGridDefinition.MgrsStepMeters("Siatka co 500 m", 1.0));
    }

    [Fact]
    public void DefinitionDescribesSheetSectorsAndMgrsGrid()
    {
        JsonObject d = MapGridDefinition.Build(Sheet(), "Field TAK Hub Builder 2.3.0", new DateTime(2026, 12, 11, 13, 0, 0, DateTimeKind.Utc));
        Assert.Equal("fth-grid", (string?)d["kind"]);
        Assert.Equal(1, (int?)d["version"]);
        Assert.Equal("2026-12-11T13:00:00Z", (string?)d["createdUtc"]);
        Assert.Equal(1600.0, (double?)d["canvas"]?["widthPx"]);
        Assert.Equal(16, (int?)d["canvas"]?["zoom"]);
        Assert.Equal(Mpp, (double?)d["canvas"]?["metersPerPixel"]);
        double sectorPx = 250 / Mpp;
        Assert.Equal(sectorPx, (double?)d["sectorGrid"]?["sectorPx"] ?? 0, 9);
        Assert.Equal((int)Math.Ceiling(1600 / sectorPx), (int?)d["sectorGrid"]?["columns"]);
        Assert.Equal((int)Math.Ceiling(1131 / sectorPx), (int?)d["sectorGrid"]?["rows"]);
        Assert.Equal("keypad", (string?)d["sectorGrid"]?["subdivision"]);
        Assert.True((bool?)d["sectorGrid"]?["visible"]);
        Assert.Equal(100, (int?)d["mgrsGrid"]?["stepMeters"]);
        Assert.Equal("keypad", (string?)d["mgrsGrid"]?["subdivision"]);
    }

    [Fact]
    public void SectorVisibilityFollowsOverlayCoordinateSystemAndOpacity()
    {
        Assert.False((bool?)MapGridDefinition.Build(Sheet(overlay: false), "", DateTime.UtcNow)["sectorGrid"]?["visible"]);
        Assert.True((bool?)MapGridDefinition.Build(Sheet("Siatka Sektorowa (A1, B2, C3...)", overlay: false), "", DateTime.UtcNow)["sectorGrid"]?["visible"]);
        Assert.False((bool?)MapGridDefinition.Build(Sheet(opacity: 0.0), "", DateTime.UtcNow)["sectorGrid"]?["visible"]);
    }

    [Fact]
    public void KmzCarriesTheDefinitionOnlyWhenGiven()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fth-grid-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string json = MapGridDefinition.ToJson(Sheet(), "test", DateTime.UtcNow);
            string withGrid = Path.Combine(dir, "z_opisem.kmz");
            string withoutGrid = Path.Combine(dir, "bez_opisu.kmz");
            var objects = new List<TacticalMapObjectItem>();
            TacticalVectorFileIoEngine.WriteFullKmzArchive(withGrid, "Mapa", new byte[] { 1, 2, 3 }, 49.86, 49.84, 18.83, 18.79, objects, json);
            TacticalVectorFileIoEngine.WriteFullKmzArchive(withoutGrid, "Mapa", new byte[] { 1, 2, 3 }, 49.86, 49.84, 18.83, 18.79, objects);

            using (var zip = ZipFile.OpenRead(withGrid))
            {
                var entry = zip.GetEntry(MapGridDefinition.EntryName);
                Assert.NotNull(entry);
                using var reader = new StreamReader(entry!.Open());
                Assert.Equal(json, reader.ReadToEnd());
                Assert.NotNull(zip.GetEntry("doc.kml"));
            }
            using (var zip = ZipFile.OpenRead(withoutGrid))
            {
                Assert.Null(zip.GetEntry(MapGridDefinition.EntryName));
                Assert.NotNull(zip.GetEntry("doc.kml"));
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
