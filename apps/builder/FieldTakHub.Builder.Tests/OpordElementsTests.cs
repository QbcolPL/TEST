using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Generator OPORD, grudzień 2026: elementy rozkazu „na ptaszek” (wspólne dla wszystkich dni rozkazu strony) i data dnia
/// — DD-MM-RRRR, kalendarz po kliknięciu, dzisiejsza data dla nowego rozkazu i pustego pola.
/// </summary>
[Collection("OPORD")]
public class OpordElementsTests
{
    private static OpordDayPlanModel Day(string title, string date)
    {
        var day = new OpordDayPlanModel { DayTitle = title, DateIso = date, IncludeInExport = true, MissionWho = "Drużyna TEST" };
        OpordBuilderManager.ApplyNewDayDefaults(day);
        day.SarnegKeyWord10 = "PRZEDMIOTY";
        day.CommandersIntent = "Działamy zespołowo.";
        day.ChallengeAndPassword = "GROM - BŁYSK";
        day.DaySpecificTasks = "09:00 — start";
        day.MetocCondition = "pochmurno";
        day.MetocTemperature = "4 °C";
        day.TerrainAndWeather = "Las mieszany.\nPogoda (METOC) 13.02.2027: pochmurno.";
        day.IncludeCustomChannelsTable = true;
        day.CustomChannels = new List<OpordChannelRow> { new OpordChannelRow { RoleName = "Dowodzenie", BandType = "PMR", FreqMhz = "446.00625 MHz" } };
        day.PrimaryChannel = "Dowodzenie · PMR";
        day.PrimaryRadioFreq = "446.00625 MHz";
        day.SyncedCommsMatrixSummary = "Meshtastic TEST-MESH";
        day.IncludeAnnex3Map = true;
        day.Annex3MapTitle = "Mapa AO";
        return day;
    }

    private static OpordParagraphModel Order(params string[] hidden)
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-ELEMENTY", EventName = "Operacja Test" };
        model.Days.Add(Day("Dzien 1", "2027-02-13"));
        model.Days.Add(Day("Dzien 2", "2027-02-14"));
        foreach (string key in hidden) OpordElements.SetHidden(model, key, true);
        return model;
    }

    /// <summary>Kopia jak z OpordExport.Prepare: pola wyłączonych elementów puste.</summary>
    private static OpordParagraphModel Prepared(params string[] hidden)
    {
        var model = Order(hidden);
        OpordElements.ApplyHidden(model);
        return model;
    }

    // ── Katalog ──

    [Fact]
    public void EveryElementHasAUniqueKeyAndRealDayFields()
    {
        var keys = OpordElements.All.Select(e => e.Key).ToList();
        Assert.Equal(34, keys.Count);
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
        var props = typeof(OpordDayPlanModel).GetProperties(BindingFlags.Public | BindingFlags.Instance).ToDictionary(p => p.Name);
        foreach (var element in OpordElements.All)
        {
            Assert.NotEmpty(element.Fields);
            foreach (string field in element.Fields)
            {
                Assert.True(props.TryGetValue(field, out var prop), element.Key + ": " + field);
                Assert.True(prop!.PropertyType == typeof(string) || prop.PropertyType == typeof(bool) || typeof(IList).IsAssignableFrom(prop.PropertyType),
                    element.Key + ": " + field);
            }
        }
        // Data, nazwa dnia i rejon są tożsamością dnia — bez ptaszka.
        foreach (string identity in new[] { nameof(OpordDayPlanModel.DateIso), nameof(OpordDayPlanModel.DayTitle), nameof(OpordDayPlanModel.LocationName) })
            Assert.Null(OpordElements.KeyOfField(identity));
        Assert.Equal(OpordElements.Sarneg, OpordElements.KeyOfField(nameof(OpordDayPlanModel.SarnegKeyWord10)));
    }

    [Fact]
    public void EveryElementHasItsCheckboxOnTheScreen()
    {
        string sections = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordView.Sections.cs")));
        foreach (var constant in typeof(OpordElements).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral))
            Assert.True(sections.Contains("OpordElements." + constant.Name, StringComparison.Ordinal), constant.Name);
        foreach (var element in OpordElements.All)
            Assert.True(sections.Contains("T(\"" + element.Pl + "\"", StringComparison.Ordinal), element.Pl);
        // Data dnia nie ma ptaszka.
        Assert.DoesNotContain("OpordElements.DateIso", sections);

        string view = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordView.cs")));
        Assert.Contains("private static FrameworkElement ElementCheck(", view);
        Assert.Contains("OpordElements.SetHidden(Model, element, !on)", view);
        Assert.Contains("OpordSamples.Count(day, _section, hidden)", view);
        Assert.Contains("OpordElements.HiddenSummary(hidden, En)", view);
    }

    // ── Stan w rozkazie strony ──

    [Fact]
    public void ANewOrderHasEveryElement()
    {
        var model = new OpordParagraphModel();
        Assert.Empty(model.HiddenItems);
        Assert.All(OpordElements.All, e => Assert.False(OpordElements.IsHidden(model, e.Key)));
        Assert.Equal("", OpordElements.HiddenSummary(OpordElements.Hidden(model), false));
    }

    [Fact]
    public void TheCheckboxIsSavedInScreenOrder()
    {
        var model = new OpordParagraphModel();
        Assert.True(OpordElements.SetHidden(model, OpordElements.MapAnnex, true));
        Assert.True(OpordElements.SetHidden(model, OpordElements.Sarneg, true));
        Assert.False(OpordElements.SetHidden(model, OpordElements.Sarneg, true));
        Assert.Equal(new[] { OpordElements.Sarneg, OpordElements.MapAnnex }, model.HiddenItems);
        Assert.True(OpordElements.IsHidden(model, OpordElements.Sarneg));
        Assert.Equal("Poza rozkazem: D. Klucz SARNEG, Załącznik 3. Mapa", OpordElements.HiddenSummary(OpordElements.Hidden(model), false));

        Assert.True(OpordElements.SetHidden(model, OpordElements.Sarneg, false));
        Assert.Equal(new[] { OpordElements.MapAnnex }, model.HiddenItems);
    }

    [Fact]
    public void TheListIsCleanedAndKeepsKeysOfOtherVersions()
    {
        var model = new OpordParagraphModel { HiddenItems = new List<string> { "future.element", " signals.sarneg ", "signals.sarneg", "", null! } };
        OpordElements.Normalize(model);
        Assert.Equal(new[] { "future.element", "signals.sarneg" }, model.HiddenItems);

        var old = JsonSerializer.Deserialize<OpordParagraphModel>("{\"HiddenItems\":null,\"Days\":[]}")!;
        OpordBuilderManager.EnsureDefaultCollectionsInitialized(old);
        Assert.NotNull(old.HiddenItems);
        Assert.Empty(old.HiddenItems);
    }

    [Fact]
    public void TheListTravelsInTheProjectAndInOpordJson()
    {
        var model = Order(OpordElements.Sarneg, OpordElements.Channels);
        string json = OpordExport.Json(model);
        Assert.Contains("\"HiddenItems\"", json);
        var back = JsonSerializer.Deserialize<OpordParagraphModel>(json)!;
        Assert.Equal(model.HiddenItems, back.HiddenItems);
        // Odznaczenie zmienia rozkaz — paczka strony staje się nieaktualna.
        Assert.NotEqual(OpordProjectStore.StampOf(Order()), OpordProjectStore.StampOf(model));
    }

    [Fact]
    public void AnOrderWithoutFragoAndCheckboxesKeepsTheStampOfAnOlderBuilder()
    {
        // Builder sprzed FRAGO i ptaszków liczył znacznik z rozkazu bez tych pól — paczka z tego samego rozkazu
        // zostaje po aktualizacji aktualna.
        var model = Order();
        var node = JsonSerializer.SerializeToNode(model)!.AsObject();
        node.Remove(nameof(OpordParagraphModel.ActiveDayIndex));
        node.Remove(nameof(OpordParagraphModel.Frago));
        node.Remove(nameof(OpordParagraphModel.HiddenItems));
        string older = "sha256:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(node.ToJsonString()))).ToLowerInvariant();
        Assert.Equal(older, OpordProjectStore.StampOf(model));

        model.Frago = new OpordFragoModel { Number = 1, Summary = "Zmiana" };
        Assert.NotEqual(older, OpordProjectStore.StampOf(model));
    }

    // ── Wysyłka: wydruk, Discord, opord.json, FRAGO ──

    [Fact]
    public void HiddenElementsAreEmptyInEveryDayAndTheRestStays()
    {
        var model = Prepared(OpordElements.Sarneg, OpordElements.Roster, OpordElements.Weather, OpordElements.Channels,
            OpordElements.MapAnnex, OpordElements.MainTask, OpordElements.Classification);
        foreach (var day in model.Days)
        {
            Assert.Equal("", day.SarnegKeyWord10);
            Assert.Empty(day.SquadRoster);
            Assert.False(day.EnableSquadRosterTable);
            Assert.Equal("", day.MetocCondition);
            Assert.Equal("", day.MetocTemperature);
            Assert.Equal("Las mieszany.", day.TerrainAndWeather);
            Assert.Equal("", day.PrimaryChannel);
            Assert.Equal("", day.PrimaryRadioFreq);
            Assert.Equal("", day.SyncedCommsMatrixSummary);
            Assert.False(day.IncludeCustomChannelsTable);
            Assert.Empty(day.CustomChannels);
            Assert.False(day.IncludeAnnex3Map);
            Assert.Equal("", day.Annex3MapTitle);
            Assert.Equal("", day.MissionWho);
            Assert.Equal("", day.MissionFullStatement);
            Assert.Equal("", day.Classification);
            Assert.False(day.IsSecretClassification);

            Assert.Equal("Działamy zespołowo.", day.CommandersIntent);
            Assert.Equal("GROM - BŁYSK", day.ChallengeAndPassword);
            Assert.Equal("09:00 — start", day.DaySpecificTasks);
            Assert.NotEmpty(day.CodewordsTable);
        }
    }

    [Fact]
    public void TheScreenOrderKeepsItsTextWhenAnElementIsOff()
    {
        var model = Order(OpordElements.Sarneg);
        var copy = JsonSerializer.Deserialize<OpordParagraphModel>(JsonSerializer.Serialize(model))!;
        OpordElements.ApplyHidden(copy);
        Assert.Equal("", copy.Days[0].SarnegKeyWord10);
        Assert.Equal("PRZEDMIOTY", model.Days[0].SarnegKeyWord10);
    }

    [Fact]
    public void PrepareKeepsTheListAndClearsTheElements()
    {
        string export = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordExport.cs")));
        Assert.Contains("or nameof(OpordParagraphModel.HiddenItems))", export);
        int apply = export.IndexOf("OpordElements.ApplyHidden(model);", StringComparison.Ordinal);
        int channels = export.IndexOf("var rows = EffectiveChannels(day, info);", StringComparison.Ordinal);
        Assert.True(channels > 0 && apply > channels, "kanały dnia wpisane przed czyszczeniem elementów");
    }

    [Fact]
    public void ThePrintoutSkipsHiddenElements()
    {
        string all = OpordExport.Html("TEST-ELEMENTY", Prepared());
        Assert.Contains("D. Klucz SARNEG", all);
        Assert.Contains("A. Kanały łączności", all);
        Assert.Contains("<div class='mission-box'>", all);
        Assert.Contains("JAWNE", all);
        Assert.Contains("Pogoda i światło", all);

        string html = OpordExport.Html("TEST-ELEMENTY", Prepared(OpordElements.Sarneg, OpordElements.Channels, OpordElements.MainTask,
            OpordElements.Classification, OpordElements.Weather));
        Assert.DoesNotContain("D. Klucz SARNEG", html);
        Assert.DoesNotContain("A. Kanały łączności", html);
        Assert.DoesNotContain("446.00625", html);
        Assert.DoesNotContain("<div class='mission-box'>", html);
        Assert.DoesNotContain("JAWNE", html);
        Assert.DoesNotContain("Pogoda i światło", html);
        Assert.Contains("Harmonogram dnia", html);
        Assert.Contains("'>DZIEN 1 (13.02.2027)</div>", html);
        Assert.Contains(">Dzien 1 — Field TAK Hub</div>", html);
        Assert.Contains("GROM - BŁYSK", html);
    }

    [Fact]
    public void ASectionWithEverythingHiddenHasNoHeading()
    {
        var signals = OpordElements.InSection(OpordSection.Signals).Select(e => e.Key).ToArray();
        var mission = OpordElements.InSection(OpordSection.Mission).Select(e => e.Key).ToArray();
        string html = OpordExport.Html("TEST-ELEMENTY", Prepared(signals.Concat(mission).ToArray()));
        Assert.DoesNotContain(WebUtility.HtmlEncode(OpordScreenSpec.Heading(OpordSection.Signals, false)), html);
        Assert.DoesNotContain(WebUtility.HtmlEncode(OpordScreenSpec.Heading(OpordSection.Mission, false)), html);
        Assert.Contains(WebUtility.HtmlEncode(OpordScreenSpec.Heading(OpordSection.Execution, false)), html);

        string discord = OpordExport.Discord("TEST-ELEMENTY", Prepared(signals.Concat(mission).ToArray()));
        Assert.DoesNotContain("## 4️⃣", discord);
        Assert.DoesNotContain("## 2️⃣", discord);
        Assert.Contains("## 3️⃣", discord);
    }

    [Fact]
    public void DiscordSkipsHiddenElements()
    {
        string all = OpordExport.Discord("TEST-ELEMENTY", Prepared());
        Assert.Contains("`JAWNE", all);
        Assert.Contains("A. Kanały łączności", all);
        Assert.Contains("D. Klucz SARNEG", all);

        string discord = OpordExport.Discord("TEST-ELEMENTY", Prepared(OpordElements.Classification, OpordElements.Channels, OpordElements.Sarneg));
        Assert.DoesNotContain("JAWNE", discord);
        Assert.DoesNotContain("A. Kanały łączności", discord);
        Assert.DoesNotContain("446.00625", discord);
        Assert.DoesNotContain("D. Klucz SARNEG", discord);
        Assert.Contains("GROM - BŁYSK", discord);
    }

    [Fact]
    public void FragoSeesAHiddenElementAsAChangeAndNoSideChannels()
    {
        var side = new OpordSideInfo("TEST-ELEMENTY", "#2684FF", "TEST-MESH", "EU_868", "LONG_FAST", "", "112",
            new List<OpordChannelRow> { new OpordChannelRow { RoleName = "Ratunkowy", BandType = "PMR", FreqMhz = "446.09375 MHz" } });
        var hidden = Prepared(OpordElements.Channels);
        var snapshot = OpordFrago.Snapshot(hidden, side);
        foreach (var day in snapshot["Days"]!.AsArray())
            Assert.Empty(day!["CustomChannels"]!.AsArray());

        var changes = OpordFrago.Compare(OpordFrago.Snapshot(Prepared(), side), snapshot);
        Assert.Contains(changes, c => c.Item == "A. Kanały łączności" && c.Day == "Dzien 1");
        Assert.DoesNotContain(changes, c => c.Item == "D. Klucz SARNEG");
    }

    [Fact]
    public void SampleTextsOfHiddenElementsDoNotCount()
    {
        var day = Day("Dzien 1", "2027-02-13");
        day.TargetCodeNames = OpordBuilderManagerSample(d => d.TargetCodeNames);
        day.MedevacRules = OpordBuilderManagerSample(d => d.MedevacRules);
        day.ChallengeAndPassword = OpordBuilderManagerSample(d => d.ChallengeAndPassword);
        Assert.Equal(4, OpordSamples.Count(day, OpordSection.Signals));

        var hidden = new HashSet<string> { OpordElements.CodeNames, OpordElements.Codewords, OpordElements.Challenge, OpordElements.Medical };
        Assert.Equal(0, OpordSamples.Count(day, OpordSection.Signals, hidden));
        Assert.Equal(0, OpordSamples.Clear(day, OpordSection.Signals, hidden));
        Assert.NotEmpty(day.CodewordsTable);

        var logistics = OpordElements.InSection(OpordSection.Logistics).Select(e => e.Key).ToHashSet();
        Assert.True(OpordSamples.IsEmpty(day, OpordSection.Logistics, logistics));
        Assert.True(OpordElements.AllHidden(logistics, OpordSection.Logistics));
        Assert.False(OpordElements.AllHidden(hidden, OpordSection.Signals));
    }

    /// <summary>Wzór treści nowego rozkazu dla pola (domyślna wartość modelu dnia).</summary>
    private static string OpordBuilderManagerSample(Func<OpordDayPlanModel, string> field) => field(new OpordDayPlanModel());

    // ── Data dnia ──

    [Theory]
    [InlineData("21-12-2026", "2026-12-21")]
    [InlineData("1-2-2027", "2027-02-01")]
    [InlineData("01-02-2027", "2027-02-01")]
    [InlineData("21122026", "2026-12-21")]
    [InlineData("21-12-26", "2026-12-21")]
    [InlineData(" 21.12.2026 ", "2026-12-21")]
    [InlineData("2026-12-21", "2026-12-21")]
    public void TheDateFieldReadsDdMmYyyy(string text, string iso)
    {
        Assert.True(OpordScreenSpec.TryParseDate(text, out string parsed));
        Assert.Equal(iso, parsed);
    }

    [Theory]
    [InlineData("31-02-2026")]
    [InlineData("2026-21-12")]
    [InlineData("21-12-1890")]
    [InlineData("21-12")]
    [InlineData("20261221")]
    public void WrongDatesInTheFieldAreRejected(string text)
    {
        Assert.False(OpordScreenSpec.TryParseDate(text, out _));
    }

    [Fact]
    public void TheFieldShowsDdMmYyyyAndThePrintoutKeepsDots()
    {
        Assert.Equal("dd-MM-yyyy", OpordScreenSpec.DateFieldPattern);
        Assert.Equal("21-12-2026", OpordScreenSpec.DateFieldText("2026-12-21"));
        Assert.Equal("01-02-2027", OpordScreenSpec.DateFieldText(new DateTime(2027, 2, 1)));
        Assert.Equal("", OpordScreenSpec.DateFieldText(""));
        Assert.Equal("21.12.2026", OpordScreenSpec.DateInputText("2026-12-21"));
    }

    [Fact]
    public void ANewOrderAndAnEmptyDateGetToday()
    {
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var model = new OpordParagraphModel { TargetFaction = "TEST-DATA" };
        OpordBuilderManager.EnsureDefaultCollectionsInitialized(model);
        Assert.Equal(today, model.Days[0].DateIso);

        var empty = new OpordDayPlanModel { DateIso = "" };
        OpordBuilderManager.EnsureDayShape(empty);
        Assert.Equal(today, empty.DateIso);

        var nonsense = new OpordDayPlanModel { DateIso = "jutro" };
        OpordBuilderManager.EnsureDayShape(nonsense);
        Assert.Equal(today, nonsense.DateIso);

        var dotted = new OpordDayPlanModel { DateIso = "29.11.2026" };
        OpordBuilderManager.EnsureDayShape(dotted);
        Assert.Equal("2026-11-29", dotted.DateIso);

        // Zapisany rozkaz zostaje przy swojej dacie.
        var saved = new OpordDayPlanModel { DateIso = "2026-11-29" };
        OpordBuilderManager.EnsureDayShape(saved);
        Assert.Equal("2026-11-29", saved.DateIso);
    }

    [Fact]
    public void TheDateFieldOpensACalendar()
    {
        string sections = File.ReadAllText(BuilderPath(Path.Combine("Services", "OpordView.Sections.cs")));
        int start = sections.IndexOf("private static TextBox DateBox(", StringComparison.Ordinal);
        int end = sections.IndexOf("private static bool IsInside<TAncestor>", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        string box = sections.Substring(start, end - start);
        Assert.Contains("OpordScreenSpec.DateFieldText(day.DateIso)", box);
        Assert.Contains("new System.Windows.Controls.Calendar", box);
        Assert.Contains("FirstDayOfWeek = DayOfWeek.Monday", box);
        Assert.Contains("new Popup", box);
        Assert.Contains("StaysOpen = false", box);
        Assert.Contains("box.PreviewMouseLeftButtonUp +=", box);
        Assert.Contains("T(\"Dziś\", \"Today\")", box);
        Assert.Contains("Apply(DateTime.Today)", box);
        Assert.Contains("Mouse.Capture(null)", box);
        // Obie daty dnia (nagłówek i pogoda) to to samo pole z kalendarzem.
        Assert.Equal(2, CountOf(sections, "DateBox(day, "));
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal)) count++;
        return count;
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
