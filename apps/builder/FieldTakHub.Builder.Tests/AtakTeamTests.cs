using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Kolor zespołu w ATAK (pole AtakTeam paczki). ATAK ma 14 stałych kolorów zespołu, a kolor strony w Builderze jest
/// dowolny: strona dostaje kolor wybrany na karcie („Kolor w ATAK”) albo najbliższy kolorowi strony. Telefon dobiera
/// najbliższy tak samo (core/Atak.kt, nearestTeam) — te same przypadki są w CoreTest.kt.
/// </summary>
public class AtakTeamTests
{
    [Theory]
    [InlineData("#2684FF", "Blue")]        // domyślny BLUFOR
    [InlineData("#EB4034", "Red")]         // domyślny OPFOR
    [InlineData("#2ECC71", "Green")]       // pierwsza dodana strona
    [InlineData("#F5B82E", "Yellow")]
    [InlineData("#9B59B6", "Purple")]
    [InlineData("#FF9F43", "Orange")]
    [InlineData("#E84393", "Magenta")]
    [InlineData("#54A0FF", "Blue")]
    [InlineData("#FF6B6B", "Red")]
    [InlineData("#3498DB", "Blue")]
    [InlineData("#1E88E5", "Blue")]
    [InlineData("#FFC107", "Yellow")]
    [InlineData("#00897B", "Teal")]
    [InlineData("#6D4C41", "Brown")]
    [InlineData("#7B1FA2", "Purple")]
    [InlineData("#283593", "Dark Blue")]
    [InlineData("#1B5E20", "Dark Green")]
    [InlineData("#808080", "White")]
    [InlineData("#000000", "White")]
    [InlineData("#EEEEEE", "White")]
    public void SideColourGetsTheClosestAtakTeam(string hex, string team)
    {
        Assert.Equal(team, AtakTeamSpec.Nearest(hex));
    }

    [Fact]
    public void AtaksOwnColoursGiveTheirOwnTeam()
    {
        Assert.Equal(14, AtakTeamSpec.Teams.Count);
        foreach (var team in AtakTeamSpec.Teams) Assert.Equal(team.Value, AtakTeamSpec.Nearest(team.Hex));
    }

    [Fact]
    public void ColourFormatsFromTheProjectAreRead()
    {
        Assert.True(AtakTeamSpec.TryParseHex("#FF2684FF", out int argb));   // WPF z przezroczystością
        Assert.Equal(0x2684FF, argb);
        Assert.True(AtakTeamSpec.TryParseHex("#26F", out int shortForm));
        Assert.Equal(0x2266FF, shortForm);
        Assert.True(AtakTeamSpec.TryParseHex(" 2684ff ", out int bare));
        Assert.Equal(0x2684FF, bare);
        Assert.False(AtakTeamSpec.TryParseHex("#GG0000", out _));
        Assert.False(AtakTeamSpec.TryParseHex("", out _));
        Assert.False(AtakTeamSpec.TryParseHex(null, out _));
        Assert.Equal("", AtakTeamSpec.Nearest("niebieski"));
    }

    [Theory]
    [InlineData("Blue", "Blue")]
    [InlineData(" dark blue ", "Dark Blue")]
    [InlineData("DARK GREEN", "Dark Green")]
    [InlineData("Pink", "")]                // kolor błędu w ATAK, nie do wyboru
    [InlineData("", "")]
    [InlineData(null, "")]
    public void TeamNamesAreSpelledLikeAtak(string? value, string expected)
    {
        Assert.Equal(expected, AtakTeamSpec.Normalize(value));
    }

    [Fact]
    public void ChosenTeamWinsOverTheSideColour()
    {
        Assert.Equal("Dark Green", AtakTeamSpec.Resolve("Dark Green", "#2684FF"));
        Assert.Equal("Blue", AtakTeamSpec.Resolve("", "#2684FF"));
        Assert.Equal("Red", AtakTeamSpec.Resolve("Pink", "#EB4034"));
        Assert.Equal("", AtakTeamSpec.Resolve(null, "brak koloru"));
    }

    [Fact]
    public void ListOnTheSideCardRoundTripsInBothLanguages()
    {
        foreach (bool english in new[] { false, true })
        {
            string[] choices = AtakTeamSpec.Choices(english);
            Assert.Equal(15, choices.Length);
            Assert.Equal(AtakTeamSpec.AutoChoice(english), choices[0]);
            Assert.Equal(choices.Length, choices.Distinct().Count());
            Assert.Equal("", AtakTeamSpec.FromChoice(choices[0]));
            Assert.Equal(AtakTeamSpec.AutoChoice(english), AtakTeamSpec.ChoiceFor("", english));
            Assert.Equal(AtakTeamSpec.AutoChoice(english), AtakTeamSpec.ChoiceFor("Pink", english));
            foreach (var team in AtakTeamSpec.Teams)
            {
                string choice = AtakTeamSpec.ChoiceFor(team.Value, english);
                Assert.Contains(choice, choices);
                Assert.Equal(team.Value, AtakTeamSpec.FromChoice(choice));
            }
        }
    }

    [Fact]
    public void LabelsArePolishWithTheNameAtakShows()
    {
        Assert.Equal("Niebieski (Blue)", AtakTeamSpec.Label("Blue", false));
        Assert.Equal("Granatowy (Dark Blue)", AtakTeamSpec.Label("dark blue", false));
        Assert.Equal("Dark Blue", AtakTeamSpec.Label("dark blue", true));
        Assert.Equal("w ATAK: Czerwony (Red)", AtakTeamSpec.ResultText("Red", false));
        Assert.Equal("ATAK: Red", AtakTeamSpec.ResultText("Red", true));
        Assert.StartsWith("brak", AtakTeamSpec.ResultText("", false));
        Assert.Equal("#0000FF", AtakTeamSpec.HexOf("blue"));
        Assert.Equal("", AtakTeamSpec.HexOf("Pink"));
    }

    [Fact]
    public void PackageBuildSnapshotCarriesTheChosenTeam()
    {
        var workspace = new JsonObject
        {
            ["factions"] = new JsonArray
            {
                new JsonObject { ["Name"] = "BLUFOR", ["ColorHex"] = "#2684FF", ["AtakTeam"] = "dark green" },
                new JsonObject { ["Name"] = "OPFOR", ["ColorHex"] = "#EB4034" }
            }
        };
        var snapshot = WorkspaceSnapshotSpec.FromWorkspaceJson(workspace, "Gra");

        Assert.Equal("Dark Green", snapshot.Factions[0].AtakTeam);
        Assert.Equal("", snapshot.Factions[1].AtakTeam);
        Assert.Equal("Red", AtakTeamSpec.Resolve(snapshot.Factions[1].AtakTeam, snapshot.Factions[1].ColorHex));
    }

    [Fact]
    public void OnlyAChosenTeamChangesTheBuildInput()
    {
        static JsonObject Side() => new JsonObject { ["Name"] = "BLUFOR", ["ColorHex"] = "#2684FF", ["Psk"] = "klucz" };

        string auto = PackageInputSpec.SettingsText(Side(), "Gra", 0);
        Assert.DoesNotContain("AtakTeam", auto);

        var empty = Side();
        empty["AtakTeam"] = "";
        Assert.Equal(auto, PackageInputSpec.SettingsText(empty, "Gra", 0));

        var unknown = Side();
        unknown["AtakTeam"] = "Pink";
        Assert.Equal(auto, PackageInputSpec.SettingsText(unknown, "Gra", 0));

        var chosen = Side();
        chosen["AtakTeam"] = "Dark Green";
        string withTeam = PackageInputSpec.SettingsText(chosen, "Gra", 0);
        Assert.Contains("AtakTeam=Dark Green\n", withTeam);
        Assert.NotEqual(auto, withTeam);
    }

    [Fact]
    public void ProjectPackageAndSideCardUseTheTeam()
    {
        string panel = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.cs")));
        Assert.Contains("public string AtakTeam { get; set; } = \"\";", panel);
        Assert.Contains("node[AtakTeamSpec.JsonKey] = atakTeam;", panel);
        Assert.Contains("AtakTeam = AtakTeamSpec.Normalize(GetStr(item, \"AtakTeam\", \"atakTeam\", \"\")),", panel);

        string engine = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderUiSimplifier.cs")));
        Assert.Contains("string atakTeam = Shell.AtakTeamSpec.Resolve(fac.AtakTeam, fac.ColorHex);", engine);
        // Strona w paczce (factions[0]) i pola na wierzchu config.json — telefon czyta oba.
        Assert.Equal(2, engine.Split("[\"AtakTeam\"] = atakTeam,").Length - 1);
        Assert.Contains("[\"AtakTeam\"] = Shell.AtakTeamSpec.Resolve(fac.AtakTeam, fac.ColorHex),", engine);

        string cards = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.FactionCards.cs")));
        Assert.Contains("CardCombo(win, AtakTeamSpec.Choices(english), AtakTeamSpec.ChoiceFor(fac.AtakTeam, english)", cards);
        Assert.Contains("fac.AtakTeam = AtakTeamSpec.FromChoice(v);", cards);
        Assert.Contains("BuilderI18n.T(\"Kolor w ATAK\", \"ATAK team colour\")", cards);
        // Zmiana koloru strony odświeża podpowiedź „w ATAK: …”.
        int colourClick = cards.IndexOf("colorBtn.Click += (_, __) =>", StringComparison.Ordinal);
        Assert.True(colourClick > 0);
        Assert.True(cards.IndexOf("UpdateAtakTeam();", colourClick, StringComparison.Ordinal) > colourClick);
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
