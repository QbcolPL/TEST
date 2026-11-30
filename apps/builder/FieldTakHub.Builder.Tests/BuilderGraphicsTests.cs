using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FieldTakHub.Builder.Services;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Grafiki z paczki Field TAK Hub w Builderze: ikona programu, emblemat i ikony modułów w pasku bocznym,
/// logo w stopce wydruku mapy. Ikony mają kolory Buildera, nie paczki, i ten sam kwadrat 24 x 24.
/// </summary>
public class BuilderGraphicsTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace P = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string Cube = "M 12.0,2.6 L 20.5,7.2 V 16.8 L 12.0,21.4 L 3.5,16.8 V 7.2 Z";

    [Fact]
    public void IconDictionaryHasEveryIconTheSidebarUses()
    {
        var doc = XDocument.Load(BuilderPath(Path.Combine("Assets", "FthTacticalIcons.xaml")));
        var keys = doc.Root!.Elements(P + "DrawingImage").Select(e => (string?)e.Attribute(X + "Key")).ToList();
        foreach (var key in new[] { FthIcons.Emblem, FthIcons.Packages, FthIcons.Maps, FthIcons.Opord, FthIcons.Usb })
            Assert.Contains(key, keys);
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.EndsWith("/Assets/FthTacticalIcons.xaml", FthIcons.DictionaryUri, StringComparison.Ordinal);
    }

    [Fact]
    public void IconsUseBuilderColoursAndTheSameBox()
    {
        string text = File.ReadAllText(BuilderPath(Path.Combine("Assets", "FthTacticalIcons.xaml")));
        // Accent, ButtonAccent, Muted, ostrzeżenie, zielony, czerwony, DarkText, Bg — kolory z MainWindow.xaml.
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1FE0C5", "2CE5D0", "8AA8A4", "FAB040", "22C55E", "EF4444", "061618", "091418", "1A0505", "000000"
        };
        foreach (Match m in Regex.Matches(text, "\"#([0-9A-Fa-f]{2})([0-9A-Fa-f]{6})\""))
            Assert.True(allowed.Contains(m.Groups[2].Value), "Kolor spoza palety Buildera: #" + m.Groups[2].Value);
        foreach (var packColour in new[] { "3AFCE0", "1FE8CC", "779DA8" })
            Assert.DoesNotContain(packColour, text, StringComparison.OrdinalIgnoreCase);

        foreach (var image in XDocument.Parse(text).Root!.Elements(P + "DrawingImage"))
        {
            var group = image.Descendants(P + "DrawingGroup").First();
            Assert.Equal("M 0,0 H 24 V 24 H 0 Z", (string?)group.Attribute("ClipGeometry"));
            Assert.Equal("#00000000", (string?)group.Elements(P + "GeometryDrawing").First().Attribute("Brush"));
        }
    }

    [Fact]
    public void ProgramIconHasEveryWindowsSize()
    {
        string csproj = File.ReadAllText(BuilderPath("FieldTakHub.Builder.csproj"));
        string icon = Regex.Match(csproj, "<ApplicationIcon>([^<]+)</ApplicationIcon>").Groups[1].Value;
        Assert.Equal("Assets\\tak-field-hub-builder.ico", icon);
        byte[] ico = File.ReadAllBytes(BuilderPath(Path.Combine("Assets", "tak-field-hub-builder.ico")));
        Assert.Equal(0, BitConverter.ToUInt16(ico, 0));
        Assert.Equal(1, BitConverter.ToUInt16(ico, 2));
        int count = BitConverter.ToUInt16(ico, 4);
        var sizes = Enumerable.Range(0, count).Select(i => ico[6 + 16 * i] == 0 ? 256 : (int)ico[6 + 16 * i]).ToList();
        foreach (int size in new[] { 16, 24, 32, 48, 256 })
            Assert.Contains(size, sizes);
        Assert.Contains("Icon=\"Assets/tak-field-hub-builder.ico\"", File.ReadAllText(BuilderPath("MainWindow.xaml")));
    }

    [Fact]
    public void MapPrintFooterUsesTheEmblemTile()
    {
        string print = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalMapGeneratorView.Print.cs")));
        string uri = Regex.Match(print, "PrintLogoPackUri = \"pack://application:,,,/([^\"]+)\"").Groups[1].Value;
        Assert.Equal("Assets/fth-emblem-tile.png", uri);
        Assert.True(File.Exists(BuilderPath(Path.Combine("Assets", "fth-emblem-tile.png"))));
        // Logo linii 2.x zniknęło razem z odwołaniami do niego.
        Assert.False(File.Exists(BuilderPath(Path.Combine("Assets", "field-tak-hub-2.3-icon.png"))));
        foreach (var file in Directory.EnumerateFiles(BuilderPath("Services"), "*.cs", SearchOption.AllDirectories))
            Assert.DoesNotContain("field-tak-hub-2.3-icon", File.ReadAllText(file));
    }

    [Fact]
    public void SidebarAndHeaderUseThePackIconsWithAFallback()
    {
        string engine = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderCoreSidebarAndProjectEngine.cs")));
        // Każdy moduł: przycisk w pełnym pasku i w wąskim pasku.
        foreach (var key in new[] { "FthIcons.Packages", "FthIcons.Maps", "FthIcons.Opord", "FthIcons.Usb" })
            Assert.Equal(2, Regex.Matches(engine, Regex.Escape(key) + "\\);").Count);
        Assert.Contains("FthIcons.Image(FthIcons.Emblem, 26) ?? CreateTacticalVectorIcon(", engine);
        Assert.Contains("?? CreateTacticalVectorIcon(svgPathData", engine);

        // Nagłówek generatora paczek ma tę samą ikonę co jego przycisk w pasku bocznym.
        Assert.Contains(Cube, File.ReadAllText(BuilderPath("MainWindow.xaml")));
        Assert.Contains(Cube, File.ReadAllText(BuilderPath(Path.Combine("Assets", "FthTacticalIcons.xaml"))));
    }

    private static string BuilderPath(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string builder = Path.Combine(dir.FullName, "FieldTakHub.Builder");
            if (File.Exists(Path.Combine(builder, "MainWindow.xaml")))
                return Path.Combine(builder, relative);
        }
        throw new InvalidOperationException("Nie znaleziono folderu FieldTakHub.Builder nad " + AppContext.BaseDirectory);
    }
}
