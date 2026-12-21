using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// FRAGO (paczka 2.2): porównanie rozkazu strony z ostatnio wydanym, numeracja, ramka na wydruku A4 i na Discordzie oraz
/// wydany rozkaz zapisany w projekcie. Punkty zmian nazywają się jak na wydruku, bo po tych nazwach telefon oznacza zmiany.
/// </summary>
[Collection("OPORD")]
public class OpordFragoTests
{
    private static readonly OpordSideInfo Blufor = new OpordSideInfo("BLUFOR", "#2684FF", "BLUFOR-MESH", "EU_868", "LONG_FAST", "", "112",
        new List<OpordChannelRow>
        {
            new OpordChannelRow { RoleName = "Dowodzenie", BandType = "PMR", FreqMhz = "446.00625 MHz" },
            new OpordChannelRow { RoleName = "Ratunkowy", BandType = "PMR", FreqMhz = "446.09375 MHz" },
        });

    private static OpordDayPlanModel Day(string title, string date) => new OpordDayPlanModel
    {
        DayTitle = title,
        DateIso = date,
        IncludeInExport = true,
        DtgIssued = "130800Z FEB 2027",
        LocationName = "Poligon Wilk",
        DaySpecificTasks = "09:00 — start\n17:00 — koniec gry",
        CommandersIntent = "Działamy zespołowo."
    };

    private static OpordParagraphModel Order()
    {
        var model = new OpordParagraphModel { TargetFaction = "BLUFOR", EventName = "Operacja Wilk" };
        model.Days.Add(Day("Dzień 1", "2027-02-13"));
        model.Days.Add(Day("Dzień 2", "2027-02-14"));
        return model;
    }

    private static List<OpordFragoChange> Changes(OpordParagraphModel before, OpordParagraphModel after, OpordSideInfo? sideAfter = null) =>
        OpordFrago.Compare(OpordFrago.Snapshot(before, Blufor), OpordFrago.Snapshot(after, sideAfter ?? Blufor));

    [Fact]
    public void TheSameOrderHasNoChanges()
    {
        Assert.Empty(Changes(Order(), Order()));
        Assert.Empty(OpordFrago.Compare(null, null));
    }

    [Fact]
    public void AShortChangeKeepsTheOldAndTheNewValue()
    {
        var after = Order();
        after.Days[0].LocationName = "Las Kabacki";

        var change = Assert.Single(Changes(Order(), after));
        Assert.Equal("Dzień 1", change.Day);
        Assert.Equal("2027-02-13", change.DateIso);
        Assert.Equal(0, change.Section);
        Assert.Equal("Rejon", change.Item);
        Assert.Equal("Poligon Wilk", change.Old);
        Assert.Equal("Las Kabacki", change.New);
    }

    [Fact]
    public void ALongOrMultilineChangeIsOnlyMarked()
    {
        var after = Order();
        after.Days[1].DaySpecificTasks = "09:00 — start\n18:00 — koniec gry";
        after.Days[1].CommandersIntent = new string('x', OpordFrago.ShortValueMax + 1);

        var changes = Changes(Order(), after);
        Assert.Equal(new[] { "Harmonogram dnia", "A. Zamiar dowódcy" }, changes.Select(c => c.Item));
        Assert.All(changes, c => Assert.Equal("Dzień 2", c.Day));
        Assert.All(changes, c => Assert.True(c.Old.Length == 0 && c.New.Length == 0));
        Assert.Equal(3, changes[1].Section);
    }

    [Fact]
    public void AChangedChannelOfTheSideIsOneChangeWithBothRows()
    {
        var moved = Blufor with
        {
            Channels = new List<OpordChannelRow>
            {
                new OpordChannelRow { RoleName = "Dowodzenie", BandType = "PMR", FreqMhz = "446.03125 MHz" },
                new OpordChannelRow { RoleName = "Ratunkowy", BandType = "PMR", FreqMhz = "446.09375 MHz" },
            }
        };
        var changes = Changes(Order(), Order(), moved);

        Assert.Equal(2, changes.Count); // ten sam kanał w obu dniach rozkazu
        Assert.All(changes, c =>
        {
            Assert.Equal(4, c.Section);
            Assert.Equal("A. Kanały łączności", c.Item);
            Assert.Equal("Dowodzenie · PMR · 446.00625 MHz", c.Old);
            Assert.Equal("Dowodzenie · PMR · 446.03125 MHz", c.New);
        });
    }

    [Fact]
    public void RowsInADifferentOrderAreOneMarkedChange()
    {
        var swapped = Blufor with { Channels = Blufor.Channels.Reverse().ToList() };
        var before = Order();
        before.Days.RemoveAt(1);
        var after = Order();
        after.Days.RemoveAt(1);

        var change = Assert.Single(Changes(before, after, swapped));
        Assert.Equal("A. Kanały łączności", change.Item);
        Assert.Equal("", change.Old);
        Assert.Equal("", change.New);
    }

    [Fact]
    public void AddedAndRemovedDaysAreChangesOfTheDayItem()
    {
        var added = Order();
        added.Days.Add(Day("Dzień 3", "2027-02-15"));
        var change = Assert.Single(Changes(Order(), added));
        Assert.Equal(OpordFrago.DayItem, change.Item);
        Assert.Equal("", change.Old);
        Assert.Equal("Dzień 3 · 15.02.2027", change.New);

        // Dzień bez ✓ nie jest w rozkazie: dla graczy znika, zmiana w nim się nie liczy.
        var hidden = Order();
        hidden.Days[1].IncludeInExport = false;
        hidden.Days[1].LocationName = "Inny rejon";
        change = Assert.Single(Changes(Order(), hidden));
        Assert.Equal("Dzień 2 · 14.02.2027", change.Old);
        Assert.Equal("", change.New);
    }

    [Fact]
    public void NumbersGrowAndTheTimeKeepsItsZone()
    {
        var at = new DateTimeOffset(2027, 2, 14, 13, 20, 0, TimeSpan.FromHours(1));
        var first = OpordFrago.Next(null, "  Zmiana kanału\n2  ", at, Array.Empty<OpordFragoChange>());
        Assert.Equal(1, first.Number);
        Assert.Equal("2027-02-14T13:20:00+01:00", first.IssuedAt);
        Assert.Equal("Zmiana kanału 2", first.Summary);

        var second = OpordFrago.Next(first, "", at.AddMinutes(45), new[] { new OpordFragoChange { Item = "Rejon" } });
        Assert.Equal(2, second.Number);
        Assert.Single(second.Changes);
        Assert.Equal("FRAGO nr 2 · 14.02.2027 14:05", OpordFrago.Title(second, false));
        Assert.Equal("FRAGO no. 2 · 14.02.2027 14:05", OpordFrago.Title(second, true));
        Assert.Equal("", OpordFrago.TimeText("wczoraj"));
    }

    [Fact]
    public void TheSuggestedSentenceNamesTheChangedItems()
    {
        var changes = new[]
        {
            new OpordFragoChange { Item = "A. Kanały łączności" },
            new OpordFragoChange { Item = "A. Kanały łączności" },
            new OpordFragoChange { Item = "Harmonogram dnia" },
        };
        Assert.Equal("Zmiany: Kanały łączności, Harmonogram dnia", OpordFrago.SuggestSummary(changes, false));
        Assert.Equal("Changes: Radio channels, Day schedule", OpordFrago.SuggestSummary(changes, true));
        Assert.Equal("Opracowanie zadań", OpordFrago.ItemName("Załącznik 2. Opracowanie zadań", false));
        Assert.Equal("", OpordFrago.SuggestSummary(Array.Empty<OpordFragoChange>(), false));
    }

    [Fact]
    public void ThePrintoutAndDiscordShowTheFrago()
    {
        Assert.Equal("", OpordFrago.Html(null, false));
        Assert.Equal("", OpordFrago.Discord(new OpordFragoModel(), false));

        var frago = OpordFrago.Next(null, "Kanał dowodzenia zmieniony", new DateTimeOffset(2027, 2, 14, 13, 20, 0, TimeSpan.FromHours(1)),
            new[]
            {
                new OpordFragoChange { Day = "Dzień 2", Section = 4, Item = "A. Kanały łączności", Old = "446.00625 MHz", New = "446.03125 MHz" },
                new OpordFragoChange { Day = "Dzień 2", Section = 0, Item = "Harmonogram dnia" },
            });
        string html = OpordFrago.Html(frago, false);
        Assert.Contains("class='frago-box'", html);
        Assert.Contains("FRAGO nr 1", html);
        Assert.Contains("14.02.2027 13:20", html);
        Assert.Contains("4. Łączność i sygnały — A. Kanały łączności", html);
        Assert.Contains("<td>446.00625 MHz</td><td><b>446.03125 MHz</b></td>", html);
        Assert.Contains("colspan='2'", html);

        string discord = OpordFrago.Discord(frago, false);
        Assert.StartsWith("## ⚠️ FRAGO nr 1 · 14.02.2027 13:20", discord);
        Assert.Contains("> Kanał dowodzenia zmieniony", discord);
        Assert.Contains("- Dzień 2 · A. Kanały łączności: 446.00625 MHz → 446.03125 MHz", discord);
        Assert.Contains("- Dzień 2 · Harmonogram dnia", discord);
    }

    [Fact]
    public void TheSnapshotHasTheDayChannelsAndNoFrago()
    {
        var order = Order();
        order.Frago = OpordFrago.Next(null, "x", DateTimeOffset.Now, Array.Empty<OpordFragoChange>());
        var snapshot = OpordFrago.Snapshot(order, Blufor);

        Assert.Null(snapshot["Frago"]);
        Assert.NotNull(order.Frago);
        var channels = snapshot["Days"]![0]!["CustomChannels"]!.AsArray();
        Assert.Equal(2, channels.Count);
        Assert.Equal("Dowodzenie", channels[0]!["RoleName"]!.GetValue<string>());
    }

    [Fact]
    public void TheProjectKeepsTheIssuedOrderOfEachSide()
    {
        var before = OpordBuilderManager.AllModels.ToList();
        try
        {
            var snapshot = OpordFrago.Snapshot(Order(), Blufor);
            var root = new JsonObject
            {
                ["opord"] = new JsonObject
                {
                    ["format"] = 1,
                    ["sides"] = new JsonArray(),
                    ["images"] = new JsonObject(),
                    ["issued"] = new JsonObject { ["BLUFOR"] = snapshot.DeepClone() }
                }
            };
            OpordProjectStore.ReadFrom(root);

            var read = OpordProjectStore.IssuedSnapshot("blufor");
            Assert.NotNull(read);
            Assert.Empty(OpordFrago.Compare(read, snapshot));

            OpordProjectStore.SetIssued("BLUFOR", null);
            Assert.Null(OpordProjectStore.IssuedSnapshot("BLUFOR"));
            Assert.True(OpordProjectStore.EmptyProjectJson()["issued"] is JsonObject);
        }
        finally
        {
            OpordProjectStore.SetIssued("BLUFOR", null);
            OpordBuilderManager.ReplaceModels(before);
        }
    }

    [Fact]
    public void ItemsAreNamedLikeThePrintout()
    {
        string export = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordExport.cs")));
        var items = OpordFrago.Items(new OpordDayPlanModel());
        Assert.Equal(items.Count, OpordFrago.Items(Day("Dzień 1", "2027-02-13")).Count);
        foreach (var item in items.Where(i => i.Section >= 1))
            Assert.True(export.Contains("\"" + item.Pl, StringComparison.Ordinal), "Nie ma na wydruku: " + item.Pl);
        foreach (string header in new[] { "Rejon", "Mapy", "Sztab", "Pogoda i światło", "Harmonogram dnia" })
            Assert.Contains(items, i => i.Section == 0 && i.Pl == header);
    }

    [Fact]
    public void TheOrderScreenAndThePackageBuildUseTheFrago()
    {
        string view = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordView.cs")));
        Assert.Contains("FragoButton()", view);
        string simplifier = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderUiSimplifier.cs")));
        Assert.Contains("OpordFrago.RememberBuilt(fac.Name, prepared)", simplifier);
        string export = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordExport.cs")));
        Assert.Contains("OpordFrago.Html(prepared.Frago, en)", export);
        Assert.Contains("OpordFrago.Discord(prepared.Frago, en)", export);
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
