using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Moduł OPORD, etap 1: nowy ekran (sekcje, dni, teksty przykładowe, zdanie zadania, SARNEG, pogoda), rozkazy w pliku
/// projektu .fthproj (OpordProjectStore) i rozkaz do wysłania z tej samej kopii co ekran (OpordExport).
/// </summary>
[Collection("OPORD")]
public class OpordStage1Tests
{
    // ── Sekcje i teksty ekranu ──

    [Fact]
    public void SectionsAreNumberedLikeThePrintout()
    {
        Assert.Equal(7, OpordScreenSpec.Sections.Length);
        Assert.Equal("0", OpordScreenSpec.Number(OpordSection.Header));
        Assert.Equal("Z", OpordScreenSpec.Number(OpordSection.Annexes));
        Assert.Equal("1. SYTUACJA", OpordScreenSpec.Heading(OpordSection.Situation, false));
        Assert.Equal("4. ŁĄCZNOŚĆ I SYGNAŁY", OpordScreenSpec.Heading(OpordSection.Signals, false));
        Assert.Equal("ZAŁĄCZNIKI", OpordScreenSpec.Heading(OpordSection.Annexes, false));
        Assert.Equal("3. EXECUTION", OpordScreenSpec.Heading(OpordSection.Execution, true));
        Assert.Null(OpordScreenSpec.Previous(OpordSection.Header));
        Assert.Equal(OpordSection.Mission, OpordScreenSpec.Next(OpordSection.Situation));
        Assert.Null(OpordScreenSpec.Next(OpordSection.Annexes));
    }

    [Theory]
    [InlineData(1, false, "1 przykład")]
    [InlineData(3, false, "3 przykłady")]
    [InlineData(5, false, "5 przykładów")]
    [InlineData(12, false, "12 przykładów")]
    [InlineData(22, false, "22 przykłady")]
    [InlineData(1, true, "1 sample")]
    [InlineData(4, true, "4 samples")]
    public void SampleBadgeCountsInPolishAndEnglish(int count, bool english, string expected)
    {
        Assert.Equal(expected, OpordScreenSpec.SamplesBadge(count, english));
    }

    [Fact]
    public void InOrderTextCountsTheDaysMarkedForTheOrder()
    {
        Assert.Equal("W rozkazie: 2 z 3 dni", OpordScreenSpec.InOrderText(2, 3, false));
        Assert.Equal("W rozkazie: 1 z 1 dnia", OpordScreenSpec.InOrderText(1, 1, false));
        Assert.Equal("In the order: 1 of 2 days", OpordScreenSpec.InOrderText(1, 2, true));
    }

    [Fact]
    public void AnnexesSummaryNamesTheIncludedAnnexes()
    {
        Assert.Equal("role · zadania · mapa", OpordScreenSpec.AnnexesSummary(true, true, true, false));
        Assert.Equal("mapa", OpordScreenSpec.AnnexesSummary(false, false, true, false));
        Assert.Equal("brak", OpordScreenSpec.AnnexesSummary(false, false, false, false));
        Assert.Equal("roles · tasks", OpordScreenSpec.AnnexesSummary(true, true, false, true));
    }

    // ── Daty dni ──

    [Theory]
    [InlineData("29.11.2026", "2026-11-29")]
    [InlineData("2026-11-29", "2026-11-29")]
    [InlineData("1.2.2027", "2027-02-01")]
    [InlineData(" 29.11.26 ", "2026-11-29")]
    public void DayDatesAreReadInTheUsualForms(string text, string iso)
    {
        Assert.True(OpordScreenSpec.TryParseDate(text, out string parsed));
        Assert.Equal(iso, parsed);
    }

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("jutro")]
    [InlineData("")]
    [InlineData("29.11.1890")]
    public void WrongDatesAreRejected(string text)
    {
        Assert.False(OpordScreenSpec.TryParseDate(text, out _));
    }

    [Fact]
    public void DayLabelsShowTheWeekday()
    {
        Assert.Equal("Dzień 1 · ndz 29.11", OpordScreenSpec.DayChip("Dzień 1", "2026-11-29", false));
        Assert.Equal("Day 2 · Mon 30.11", OpordScreenSpec.DayChip("Day 2", "2026-11-30", true));
        Assert.Equal("Dzień 3", OpordScreenSpec.DayChip("Dzień 3", "", false));
        Assert.Equal("sobota 28.11.2026", OpordScreenSpec.LongDate("2026-11-28", false));
        Assert.Equal("29.11.2026", OpordScreenSpec.DateInputText("2026-11-29"));
    }

    // ── Zadanie główne z pól 5W ──

    [Fact]
    public void MissionSentenceJoinsTheFiveFieldsWithACommaBeforeThePurpose()
    {
        Assert.Equal(
            "Drużyna BLUFOR zlokalizuje kody w godzinach 09:00–17:00 na wzgórzu 412, w celu odcięcia łączności.",
            OpordScreenSpec.MissionSentence("Drużyna BLUFOR", "zlokalizuje kody", "w godzinach 09:00–17:00", "na wzgórzu 412", "w celu odcięcia łączności."));
        Assert.Equal("Drużyna BLUFOR utrzyma OBJ ALPHA.", OpordScreenSpec.MissionSentence("Drużyna BLUFOR", "utrzyma\nOBJ  ALPHA", "", " ", null));
        Assert.Equal("Squad BLUFOR holds OBJ ALPHA, to cut the supply line.", OpordScreenSpec.MissionSentence("Squad BLUFOR", "holds OBJ ALPHA,", "", "", ", to cut the supply line"));
        Assert.Equal("", OpordScreenSpec.MissionSentence("", null, " ", "", ""));
    }

    [Fact]
    public void TheMissionStatementAlwaysFollowsTheFiveFields()
    {
        var day = new OpordDayPlanModel { MissionWho = "Drużyna BLUFOR", MissionFullStatement = "stary tekst wpisany ręcznie" };
        OpordBuilderManager.EnsureDayShape(day);
        Assert.Equal(OpordBuilderManager.MissionSentence(day), day.MissionFullStatement);
        Assert.StartsWith("Drużyna BLUFOR ", day.MissionFullStatement);
    }

    // ── Klucz SARNEG ──

    [Fact]
    public void SarnegKeyNeedsTenDifferentLetters()
    {
        Assert.True(OpordScreenSpec.Sarneg("PRZEDMIOTY", false).Valid);
        Assert.True(OpordScreenSpec.Sarneg("przedmioty", false).Valid);
        Assert.Equal("PRZEDMIOTY", OpordScreenSpec.Sarneg("przedmioty", false).Letters);

        var shortKey = OpordScreenSpec.Sarneg("Łączność", false);
        Assert.False(shortKey.Valid);
        Assert.Equal("wpisano 8 z 10 liter", shortKey.Text);
        Assert.Equal("LACZNOSC··", shortKey.Letters);

        var repeated = OpordScreenSpec.Sarneg("AABBCCDDEE", false);
        Assert.False(repeated.Valid);
        Assert.Equal("litery się powtarzają: A, B, C, D, E", repeated.Text);

        Assert.Equal("same litery, bez spacji i cyfr", OpordScreenSpec.Sarneg("ABC DEFGHI", false).Text);
        Assert.Equal("wpisz 10 różnych liter albo wylosuj klucz", OpordScreenSpec.Sarneg("", false).Text);
        Assert.Equal("10 different letters", OpordScreenSpec.Sarneg("PRZEDMIOTY", true).Text);
    }

    [Fact]
    public void EveryDrawnSarnegKeyIsValid()
    {
        foreach (string word in SarnegDictionaryService.AttachedSarnegWordsList)
            Assert.True(OpordScreenSpec.Sarneg(word, false).Valid, word);
    }

    // ── Łączność ──

    [Fact]
    public void ChannelsGoToThePhoneFieldsWithBandAndTone()
    {
        Assert.Equal(("CH 1 (446.00625) · PMR", "Dowodzenie HQ · CTCSS 67.0 Hz"),
            OpordScreenSpec.ChannelFields("Dowodzenie HQ", "PMR", "CH 1 (446.00625)", "CTCSS 67.0 Hz"));
        Assert.Equal(("145.550 MHz", "Medevac"), OpordScreenSpec.ChannelFields("Medevac", "", "145.550 MHz", " "));
        Assert.Equal("Dowodzenie — PMR — CH 1 — CTCSS 67.0 Hz\nMedevac — 145.550",
            OpordScreenSpec.ChannelsTableText(new[] { ("Dowodzenie", "PMR", "CH 1", "CTCSS 67.0 Hz"), ("Medevac", "", "145.550", ""), ("", "", "", "") }));
    }

    [Fact]
    public void MeshSummarySaysWhenThereIsNoServerOrSosNumber()
    {
        Assert.Equal("Meshtastic BLUE-MESH · EU_868 · SHORT_FAST · Serwer TAK 10.0.0.5:8089 · SOS +48 600 100 200",
            OpordScreenSpec.MeshSummary("BLUE-MESH", "EU_868", "SHORT_FAST", "10.0.0.5:8089", "+48 600 100 200", false));
        Assert.Equal("Meshtastic BLUE-MESH · EU_868 · Serwer TAK: brak (tylko mesh) · SOS: brak numeru",
            OpordScreenSpec.MeshSummary("BLUE-MESH", "EU_868", "", "", " ", false));
    }

    [Fact]
    public void ChannelsOfTheDayComeFromTheCardUnlessTheDayHasItsOwn()
    {
        var card = new OpordSideInfo("BLUFOR", "#2684FF", "BLUE", "EU_868", "SHORT_FAST", "", "",
            new[] { new OpordChannelRow { RoleName = "Dowodzenie", FreqMhz = "CH 1" } });
        var day = new OpordDayPlanModel();
        Assert.Equal("Dowodzenie", Assert.Single(OpordExport.EffectiveChannels(day, card)).RoleName);

        day.IncludeCustomChannelsTable = true;
        day.CustomChannels = new List<OpordChannelRow> { new OpordChannelRow { RoleName = "Zespół ALFA", FreqMhz = "CH 3" }, new OpordChannelRow() };
        Assert.Equal("Zespół ALFA", Assert.Single(OpordExport.EffectiveChannels(day, card)).RoleName);
    }

    // ── Znacznik zapisu projektu ──

    [Fact]
    public void SavedBadgeTellsWhetherTheOrderIsInTheProjectFile()
    {
        Assert.Equal((StatusLevel.Warning, "Projekt bez pliku · Ctrl+S"), OpordScreenSpec.SavedBadge(false, false, null, false));
        Assert.Equal((StatusLevel.Warning, "Niezapisane zmiany · Ctrl+S"), OpordScreenSpec.SavedBadge(true, true, DateTime.Now, false));
        Assert.Equal((StatusLevel.Ok, "Zapisano w projekcie · 14:32"), OpordScreenSpec.SavedBadge(true, false, new DateTime(2026, 11, 29, 14, 32, 0), false));
        Assert.Equal((StatusLevel.Ok, "Saved in the project · 09:05"), OpordScreenSpec.SavedBadge(true, false, new DateTime(2026, 11, 29, 9, 5, 0), true));
    }

    // ── Pogoda i światło ──

    [Fact]
    public void WeatherTilesSplitTheValueFromTheDetails()
    {
        Assert.Equal(("07:12 – 15:48", "BMNT 06:38 · EENT 16:22"), OpordScreenSpec.Tile("07:12 – 15:48 · BMNT 06:38 · EENT 16:22"));
        Assert.Equal(("SW 3 m/s", ""), OpordScreenSpec.Tile("SW 3 m/s"));
        Assert.Equal(("—", ""), OpordScreenSpec.Tile("-"));
        Assert.Equal(("—", ""), OpordScreenSpec.Tile(null));
    }

    [Fact]
    public void MoonPhaseIsCalculatedFromTheDate()
    {
        Assert.Equal((0, 0), OpordScreenSpec.Moon(new DateTime(2000, 1, 6)));
        Assert.Equal((4, 100), OpordScreenSpec.Moon(new DateTime(2000, 1, 21)));
        Assert.Equal(2, OpordScreenSpec.Moon(new DateTime(2000, 1, 13)).Phase);
        Assert.Equal("Pełnia", OpordScreenSpec.MoonName(4, false));
        Assert.Equal("jasna noc", OpordScreenSpec.NightLight(98, false));
        Assert.Equal("ciemna noc (zalecana podczerwień)", OpordScreenSpec.NightLight(5, false));
        Assert.Equal("SW", OpordScreenSpec.Cardinal(225));
        Assert.Equal("N", OpordScreenSpec.Cardinal(350));
    }

    private static MetocValues Forecast(bool ok) => new MetocValues(
        ok, 2, 63, 1013.4, -2.4, 4.2, -5.1, 1.8, 86, 0.4, 10, 225, 3.2, 7.0,
        "07:12", "15:48", "06:38", "16:22", 4, 98);

    [Fact]
    public void ForecastBecomesShortTextsForTheScreenPrintoutAndPhone()
    {
        var texts = OpordScreenSpec.ComposeMetoc(Forecast(true), "2026-11-29", false);
        Assert.Equal("Częściowe zachmurzenie · zachmurzenie 63% · widoczność dobra · 1013 hPa", texts.Condition);
        Assert.Equal("−2 … 4 °C · odczuwalna −5 … 2 °C", texts.Temperature);
        Assert.Equal("SW 3 m/s · porywy 7 m/s", texts.Wind);
        Assert.Equal("wilgotność 86% · opady 0,4 mm (10%)", texts.HumidityPrecip);
        Assert.Equal("07:12 – 15:48 · BMNT 06:38 · EENT 16:22", texts.SunTimes);
        Assert.Equal("Pełnia · 98% · jasna noc", texts.MoonPhase);
        Assert.Equal(
            "Pogoda (METOC) 29.11.2026: częściowe zachmurzenie, −2 … 4 °C, wiatr SW 3 m/s (porywy 7 m/s), wilgotność 86%, opady 0,4 mm (10%). " +
            "Słońce 07:12–15:48 (BMNT 06:38, EENT 16:22). Księżyc: pełnia, 98% — jasna noc.",
            texts.Paragraph);
    }

    [Fact]
    public void WithoutAForecastTheOrderGetsOnlyTheSunAndTheMoon()
    {
        var texts = OpordScreenSpec.ComposeMetoc(Forecast(false), "2026-11-29", false);
        Assert.Equal("", texts.Condition);
        Assert.Equal("", texts.Temperature);
        Assert.Equal("", texts.Wind);
        Assert.Equal("07:12 – 15:48 · BMNT 06:38 · EENT 16:22", texts.SunTimes);
        Assert.Equal("Pogoda (METOC) 29.11.2026: brak prognozy. Słońce 07:12–15:48 (BMNT 06:38, EENT 16:22). Księżyc: pełnia, 98% — jasna noc.", texts.Paragraph);
    }

    [Fact]
    public void NewForecastReplacesOnlyThePreviousWeatherParagraph()
    {
        string fresh = "Pogoda (METOC) 29.11.2026: nowa.";
        Assert.Equal("AO 2 × 2 km.\n" + fresh,
            OpordScreenSpec.WithMetocParagraph("AO 2 × 2 km.\r\nPogoda (METOC) 28.11.2026: stara.", fresh));
        Assert.Equal("Teren leśny.\n" + fresh,
            OpordScreenSpec.WithMetocParagraph("Teren leśny.\n\n🌦️ [PROGNOZA POGODY I DANE ŚWIETLNE METOC — 2026-11-29]\n• Rejon AO: Wisła\n• Wiatr: 3 m/s", fresh));
        Assert.Equal(fresh, OpordScreenSpec.WithMetocParagraph("", fresh));
        Assert.Equal("Las.", OpordScreenSpec.WithoutMetocParagraph("Las.\nPogoda (METOC) 29.11.2026: x."));
    }

    // ── Teksty przykładowe ──

    private static OpordDayPlanModel NewDay()
    {
        var day = new OpordDayPlanModel { MissionWho = "Drużyna BLUFOR", DateIso = "2026-11-29" };
        OpordBuilderManager.ApplyNewDayDefaults(day);
        return day;
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    [InlineData(2, 6)]
    [InlineData(3, 6)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    [InlineData(6, 1)]
    public void ANewDayShowsHowManySampleTextsEachSectionHas(int section, int expected)
    {
        Assert.Equal(expected, OpordSamples.Count(NewDay(), (OpordSection)section));
    }

    [Fact]
    public void SampleTextsAreRecognisedInBothLanguages()
    {
        var day = NewDay();
        Assert.True(OpordSamples.IsSample(day.EnemyForces));
        Assert.True(OpordSamples.IsSample(OpordBuilderManager.MapBilingualString(day.EnemyForces, true)));
        Assert.True(OpordSamples.IsSample(day.EnemyForces.Replace("\n", "\r\n") + "  "));
        Assert.True(OpordSamples.IsSample("• Zadania dodatkowe wyznaczone na Dzień 3..."));
        Assert.False(OpordSamples.IsSample(day.EnemyForces + " Uwaga: dwa patrole z psami."));
        Assert.False(OpordSamples.IsSample("Drużyna BLUFOR"));
        Assert.False(OpordSamples.IsSample(""));
        Assert.True(OpordSamples.IsDefaultRoster(day.SquadRoster));
        Assert.True(OpordSamples.IsDefaultCodewords(day.CodewordsTable));

        day.SquadRoster[0].OperatorOrTeam = "KRUK";
        Assert.False(OpordSamples.IsDefaultRoster(day.SquadRoster));
    }

    [Fact]
    public void ClearingSampleTextsKeepsWhatTheOrganiserTyped()
    {
        var day = NewDay();
        day.FriendlyForces = "Drużyna ZIELONA osłania lewe skrzydło.";
        Assert.Equal(3, OpordSamples.Clear(day, OpordSection.Situation));
        Assert.Equal(0, OpordSamples.Count(day, OpordSection.Situation));
        Assert.Equal("", day.EnemyForces);
        Assert.Equal("Drużyna ZIELONA osłania lewe skrzydło.", day.FriendlyForces);
        Assert.False(OpordSamples.IsEmpty(day, OpordSection.Situation));

        Assert.Equal(4, OpordSamples.Clear(day, OpordSection.Logistics));
        Assert.True(OpordSamples.IsEmpty(day, OpordSection.Logistics));

        Assert.Equal(6, OpordSamples.Clear(day, OpordSection.Mission));
        Assert.Equal("Drużyna BLUFOR.", day.MissionFullStatement);

        // Tabela słów kodowych równa wzorowi też jest tekstem przykładowym.
        Assert.Equal(4, OpordSamples.Clear(day, OpordSection.Signals));
        Assert.Empty(day.CodewordsTable);
    }

    [Fact]
    public void TheMapAnnexCountsOnlyWhenItIsInTheOrder()
    {
        var day = NewDay();
        Assert.Equal(1, OpordSamples.Count(day, OpordSection.Annexes));
        day.IncludeAnnex3Map = true;
        Assert.Equal(3, OpordSamples.Count(day, OpordSection.Annexes));
    }

    // ── Dni ──

    [Fact]
    public void NewDayCopiesTheOpenDayWithANewKeyAndWithoutItsWeather()
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-DNI" };
        var first = NewDay();
        first.EnemyForces = "Dwa patrole.";
        first.MetocSunTimes = "07:12 – 15:48";
        first.MetocForDate = "2026-11-29";
        first.TerrainAndWeather = "Las mieszany.\nPogoda (METOC) 29.11.2026: deszcz.";
        model.Days.Add(first);

        var next = OpordBuilderManager.CreateNextDay(model, first);
        Assert.Equal("2026-11-30", next.DateIso);
        Assert.True(next.IncludeInExport);
        Assert.EndsWith("2", next.DayTitle);
        Assert.Equal("Dwa patrole.", next.EnemyForces);
        Assert.Equal("", next.MetocSunTimes);
        Assert.Equal("", next.MetocForDate);
        Assert.Equal("Las mieszany.", next.TerrainAndWeather);
        Assert.NotEqual(first.SarnegKeyWord10, next.SarnegKeyWord10);

        next.SquadRoster[0].OperatorOrTeam = "ZMIANA";
        Assert.NotEqual("ZMIANA", first.SquadRoster[0].OperatorOrTeam);

        var copy = OpordBuilderManager.DuplicateDay(first);
        Assert.Equal(first.DateIso, copy.DateIso);
        Assert.Equal(first.SarnegKeyWord10, copy.SarnegKeyWord10);
        Assert.True(copy.DayTitle.EndsWith("(kopia)", StringComparison.Ordinal) || copy.DayTitle.EndsWith("(copy)", StringComparison.Ordinal));
    }

    [Fact]
    public void OldPlaceholdersAreReadAsEmptyFields()
    {
        var day = new OpordDayPlanModel
        {
            MetocCondition = "Brak pobranego raportu (kliknij przycisk METOC dla tego dnia)",
            MetocTemperature = "-",
            MetocSunTimes = "-",
            LocationLat = "49.8494",
            LocationLon = "18.8127",
            ChallengeAndPassword = null!,
            CustomChannels = null!
        };
        OpordBuilderManager.EnsureDayShape(day);
        Assert.Equal("", day.MetocCondition);
        Assert.Equal("", day.MetocTemperature);
        Assert.Equal("", day.MetocSunTimes);
        Assert.Equal("", day.LocationLat);
        Assert.Equal("", day.LocationLon);
        Assert.Equal("", day.ChallengeAndPassword);
        Assert.NotNull(day.CustomChannels);
    }

    [Fact]
    public void RenamedSideKeepsItsOrder()
    {
        var model = OpordBuilderManager.GetOrCreateModel("TEST-NAZWA-A");
        model.Days[0].EnemyForces = "Patrol przy moście.";
        Assert.True(OpordBuilderManager.RenameModel("TEST-NAZWA-A", "TEST-NAZWA-B"));
        var renamed = OpordBuilderManager.GetOrCreateModel("TEST-NAZWA-B");
        Assert.Same(model, renamed);
        Assert.Equal("TEST-NAZWA-B", renamed.TargetFaction);
        Assert.EndsWith("TEST-NAZWA-B", renamed.Days[0].MissionWho);
        Assert.DoesNotContain(OpordBuilderManager.AllModels, m => m.TargetFaction == "TEST-NAZWA-A");
        Assert.False(OpordBuilderManager.RenameModel("TEST-NAZWA-NIE-MA", "TEST-NAZWA-C"));
    }

    // ── Plik projektu ──

    [Fact]
    public void OrderReadFromTheProjectKeepsEmptyTablesAndFillsMissingOnes()
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-PLIK" };
        var day = NewDay();
        day.CodewordsTable = new List<OpordCodewordRow>();
        model.Days.Add(day);
        var node = (JsonObject)JsonSerializer.SerializeToNode(model)!;
        ((JsonObject)((JsonArray)node["Days"]!)[0]!).Remove("SquadRoster");

        var read = OpordProjectStore.ReadSide(node);
        Assert.NotNull(read);
        Assert.Equal("TEST-PLIK", read!.TargetFaction);
        Assert.True(OpordSamples.IsDefaultRoster(read.Days[0].SquadRoster));
        Assert.Empty(read.Days[0].CodewordsTable);
        Assert.Equal(day.SarnegKeyWord10, read.Days[0].SarnegKeyWord10);
        Assert.Null(OpordProjectStore.ReadSide(new JsonObject { ["TargetFaction"] = "" }));
    }

    [Fact]
    public void OrderStampFollowsTheContentNotTheOpenDay()
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-ZNACZNIK" };
        model.Days.Add(NewDay());
        model.Days.Add(NewDay());
        string stamp = OpordProjectStore.StampOf(model);
        Assert.StartsWith("sha256:", stamp);
        Assert.Equal(stamp, OpordProjectStore.StampOf(model));

        model.ActiveDayIndex = 1;
        Assert.Equal(stamp, OpordProjectStore.StampOf(model));

        model.Days[1].EnemyForces = "Inny przeciwnik.";
        Assert.NotEqual(stamp, OpordProjectStore.StampOf(model));
    }

    [Fact]
    public void MapImagesAreStoredOnceUnderTheirContentHash()
    {
        byte[] bytes = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        string id = OpordProjectStore.AddImage(bytes, "image/png");
        Assert.Equal(64, id.Length);
        Assert.Equal(id, OpordProjectStore.AddImage(bytes.ToArray(), "image/png"));
        Assert.True(OpordProjectStore.TryGetImage(id, out string mime, out string base64));
        Assert.Equal("image/png", mime);
        Assert.Equal(bytes, Convert.FromBase64String(base64));
        Assert.False(OpordProjectStore.TryGetImage("", out _, out _));
    }

    private static JsonObject WorkspaceWithOrder(string enemy, int activeDay, string imageData) => new JsonObject
    {
        ["eventName"] = "OPERACJA",
        ["factions"] = new JsonArray(new JsonObject { ["Name"] = "BLUFOR" }),
        [OpordProjectStore.JsonKey] = new JsonObject
        {
            ["format"] = 1,
            ["sides"] = new JsonArray(new JsonObject
            {
                ["TargetFaction"] = "BLUFOR",
                ["ActiveDayIndex"] = activeDay,
                ["Days"] = new JsonArray(new JsonObject { ["EnemyForces"] = enemy, ["Annex3MapImageId"] = "ab" }, new JsonObject { ["EnemyForces"] = "" })
            }),
            ["images"] = new JsonObject { ["ab"] = new JsonObject { ["mime"] = "image/png", ["data"] = imageData } }
        }
    };

    [Fact]
    public void ProjectSignatureSeesOrderChangesButNotTheOpenDayOrImageCopies()
    {
        string baseline = ProjectSignature.Compute(WorkspaceWithOrder("Patrol.", 0, "AAAA"));
        Assert.Equal(baseline, ProjectSignature.Compute(WorkspaceWithOrder("Patrol.", 1, "AAAA")));
        Assert.Equal(baseline, ProjectSignature.Compute(WorkspaceWithOrder("Patrol.", 0, "BBBB")));
        Assert.NotEqual(baseline, ProjectSignature.Compute(WorkspaceWithOrder("Dwa patrole.", 0, "AAAA")));

        var withoutOrder = WorkspaceWithOrder("Patrol.", 0, "AAAA");
        withoutOrder.Remove(OpordProjectStore.JsonKey);
        Assert.NotEqual(baseline, ProjectSignature.Compute(withoutOrder));
    }

    // ── Rozkaz do wysłania ──

    private static OpordParagraphModel PreparedOrder()
    {
        var model = new OpordParagraphModel { TargetFaction = "TEST-WYDRUK", EventName = "Manewry <2026>" };
        var day = NewDay();
        day.DayTitle = "Dzien 1";
        day.EnemyForces = "Patrol <b>4</b> osobowy";
        day.TasksToSubordinateUnits = "Sekcja A: szturm na OBJ";
        day.CoordinatingAndRoe = "ROE: ogien tylko po potwierdzeniu";
        day.CodewordsTable = new List<OpordCodewordRow> { new OpordCodewordRow { CodeWord = "BURZA", CodeLetter = "B", CodeDigit = "5", DuressWord = "CISZA" } };
        day.SarnegKeyWord10 = "PRZEDMIOTY";
        day.MapReferences = "Arkusz 1:10000";
        day.FriendlyForces = "";
        model.Days.Add(day);
        var hidden = NewDay();
        hidden.IncludeInExport = false;
        hidden.EnemyForces = "Dzien ukryty";
        model.Days.Add(hidden);
        return model;
    }

    [Fact]
    public void PrintoutShowsTheNewlyVisibleFieldsAndOnlyTheDaysInTheOrder()
    {
        string html = OpordExport.Html("TEST-WYDRUK", PreparedOrder());
        Assert.Contains("Manewry &lt;2026&gt;", html);
        Assert.Contains("Patrol &lt;b&gt;4&lt;/b&gt; osobowy", html);
        Assert.Contains("Sekcja A: szturm na OBJ", html);
        Assert.Contains("ROE: ogien tylko po potwierdzeniu", html);
        Assert.Contains("BURZA", html);
        Assert.Contains("CISZA", html);
        Assert.Contains("Arkusz 1:10000", html);
        Assert.Contains("<th>P</th><th>R</th><th>Z</th>", html);
        Assert.DoesNotContain("Dzien ukryty", html);
        // Przykładowe częstotliwości PMR z dawnych pól dnia nie trafiają na wydruk.
        Assert.DoesNotContain("446.00625", html);
    }

    [Fact]
    public void DiscordAndPackageSummaryUseTheSameDays()
    {
        var order = PreparedOrder();
        string markdown = OpordExport.Discord("TEST-WYDRUK", order);
        Assert.Contains("Sekcja A: szturm na OBJ", markdown);
        Assert.Contains("ROE: ogien tylko po potwierdzeniu", markdown);
        Assert.DoesNotContain("Dzien ukryty", markdown);

        var summary = OpordExport.Summary(order);
        Assert.Equal("2026-11-29", summary["operationDate"]!.GetValue<string>());
        Assert.Equal("PRZEDMIOTY", summary["sarnegKey"]!.GetValue<string>());
        Assert.Equal(OpordBuilderManager.MissionSentence(order.Days[0]), summary["missionStatement"]!.GetValue<string>());
    }

    // ── Kod: bez warstw łatających, rozkaz w projekcie ──

    [Fact]
    public void OldPatchLayersAndCopiesAreGone()
    {
        Assert.False(File.Exists(BuilderPath(Path.Combine("Services", "BuilderLocalizationAndOpordEngine.UiPart.cs"))));
        foreach (string file in Directory.EnumerateFiles(BuilderPath("Services"), "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);
            foreach (string gone in new[] { "V34CleanOpordUiTransformer", "V34CleanOpordCommsStore", "V34CleanAnnex3AndDiscordEngine", "SaveAllOpordsToDisk", "Zapisz w .FTAK", "PersistModelToAppData" })
                Assert.False(code.Contains(gone, StringComparison.Ordinal), gone + " w " + Path.GetFileName(file));
        }
    }

    [Fact]
    public void ProjectFileCarriesTheOrders()
    {
        string panel = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.cs")));
        int build = panel.IndexOf("public static JsonObject BuildFullWorkspaceStateJson", StringComparison.Ordinal);
        int apply = panel.IndexOf("public static void ApplyFullWorkspaceStateJson", StringComparison.Ordinal);
        Assert.True(build > 0 && apply > build);
        Assert.Contains("OpordProjectStore.ToProjectJson()", panel.Substring(build, apply - build));
        Assert.Contains("OpordProjectStore.ReadFrom(root)", panel.Substring(apply));

        string engine = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderCoreSidebarAndProjectEngine.cs")));
        Assert.Contains("OpordProjectStore.EmptyProjectJson()", engine);
        Assert.Contains("OpordProjectStore.Reset(win)", engine);
    }

    [Fact]
    public void PackagesGetTheOrderPreparedBeforeTheBackgroundStep()
    {
        string simplifier = File.ReadAllText(BuilderPath(Path.Combine("Services", "BuilderUiSimplifier.cs")));
        int prepare = simplifier.IndexOf("OpordExport.Prepare(win, fac.Name)", StringComparison.Ordinal);
        int background = simplifier.IndexOf("await Task.Run(", StringComparison.Ordinal);
        Assert.True(prepare > 0 && background > prepare, "Rozkaz do paczki musi powstać przed Task.Run");
        Assert.Contains("OpordExport.Summary(opordModel)", simplifier);
        Assert.DoesNotContain("GeneratePrintableOpordHtml", simplifier);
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
