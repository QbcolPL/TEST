using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Element rozkazu, który organizator może wyłączyć ptaszkiem: klucz (zapisany w rozkazie strony i czytany przez telefon),
    /// rozdział ekranu, nazwa jak na ekranie i wydruku oraz pola dnia, które go niosą. Extra — dodatkowe czyszczenie przy
    /// wysyłce (akapit pogody dopisany do „B. Teren i pogoda”).
    /// </summary>
    internal sealed record OpordElement(
        string Key,
        OpordSection Section,
        string Pl,
        string En,
        IReadOnlyList<string> Fields,
        Action<OpordDayPlanModel>? Extra = null);

    /// <summary>
    /// Elementy rozkazu „na ptaszek”. Nie każdy scenariusz potrzebuje każdego punktu rozkazu — na grze drużynowej klucz
    /// SARNEG jest zbędny, na grze sztabowej już nie. Odznaczony element obowiązuje we wszystkich dniach rozkazu strony
    /// (<see cref="OpordParagraphModel.HiddenItems"/>): ekran zwija go do nagłówka z ptaszkiem, a wydruk A4, Discord, paczka
    /// strony, rozkaz przez Wi-Fi i FRAGO go pomijają. Treść zostaje w projekcie, więc ptaszek ją przywraca.
    /// Nowy rozkaz ma wszystkie elementy. Klucze czyta telefon (HiddenItems w opord.json) — nie zmieniać ich nazw.
    /// </summary>
    internal static class OpordElements
    {
        public const string Classification = "header.classification";
        public const string OrderNumber = "header.number";
        public const string Dtg = "header.dtg";
        public const string IssuingHq = "header.hq";
        public const string Maps = "header.maps";
        public const string Schedule = "header.schedule";

        public const string Weather = "situation.weather";
        public const string AreaOfInterest = "situation.area";
        public const string Terrain = "situation.terrain";
        public const string Enemy = "situation.enemy";
        public const string Friendly = "situation.friendly";

        public const string Story = "mission.story";
        public const string MainTask = "mission.main";
        public const string ExtraTasks = "mission.extra";

        public const string Intent = "execution.intent";
        public const string Concept = "execution.concept";
        public const string SubunitTasks = "execution.tasks";
        public const string Coordination = "execution.coordination";
        public const string ChainOfCommand = "execution.chain";
        public const string Roster = "execution.roster";

        public const string Channels = "signals.channels";
        public const string CodeNames = "signals.codenames";
        public const string Codewords = "signals.codewords";
        public const string Sarneg = "signals.sarneg";
        public const string Challenge = "signals.challenge";
        public const string Medical = "signals.medical";

        public const string Supply = "logistics.supply";
        public const string Gear = "logistics.gear";
        public const string SpecialEquipment = "logistics.special";
        public const string Travel = "logistics.travel";
        public const string Rules = "logistics.rules";

        public const string RolesAnnex = "annex.roles";
        public const string TasksAnnex = "annex.tasks";
        public const string MapAnnex = "annex.map";

        private static OpordElement E(string key, OpordSection section, string pl, string en, params string[] fields) =>
            new OpordElement(key, section, pl, en, fields);

        /// <summary>Wszystkie elementy w kolejności ekranu. Data dnia, nazwa dnia i rejon nie mają ptaszka — to tożsamość dnia.</summary>
        public static readonly IReadOnlyList<OpordElement> All = new[]
        {
            E(Classification, OpordSection.Header, "Klauzula", "Classification",
                nameof(OpordDayPlanModel.Classification), nameof(OpordDayPlanModel.IsSecretClassification)),
            E(OrderNumber, OpordSection.Header, "Numer rozkazu", "Order number", nameof(OpordDayPlanModel.OperationNumber)),
            E(Dtg, OpordSection.Header, "Wydano (DTG)", "Issued (DTG)", nameof(OpordDayPlanModel.DtgIssued)),
            E(IssuingHq, OpordSection.Header, "Sztab wydający", "Issuing HQ", nameof(OpordDayPlanModel.IssuingHq)),
            E(Maps, OpordSection.Header, "Mapy", "Maps", nameof(OpordDayPlanModel.MapReferences)),
            E(Schedule, OpordSection.Header, "Harmonogram dnia", "Day schedule", nameof(OpordDayPlanModel.DaySpecificTasks)),

            new OpordElement(Weather, OpordSection.Situation, "Pogoda i światło", "Weather and light", new[]
            {
                nameof(OpordDayPlanModel.MetocCondition), nameof(OpordDayPlanModel.MetocTemperature), nameof(OpordDayPlanModel.MetocWind),
                nameof(OpordDayPlanModel.MetocHumidityPrecip), nameof(OpordDayPlanModel.MetocSunTimes), nameof(OpordDayPlanModel.MetocMoonPhase),
                nameof(OpordDayPlanModel.MetocSource), nameof(OpordDayPlanModel.MetocQuickSummary)
            }, d => d.TerrainAndWeather = OpordScreenSpec.WithoutMetocParagraph(d.TerrainAndWeather)),
            E(AreaOfInterest, OpordSection.Situation, "A. Obszar zainteresowania", "A. Area of interest", nameof(OpordDayPlanModel.AreaOfInterestPoiDesc)),
            E(Terrain, OpordSection.Situation, "B. Teren i pogoda", "B. Terrain and weather", nameof(OpordDayPlanModel.TerrainAndWeather)),
            E(Enemy, OpordSection.Situation, "C. Siły przeciwnika", "C. Enemy forces", nameof(OpordDayPlanModel.EnemyForces)),
            E(Friendly, OpordSection.Situation, "D. Siły własne", "D. Friendly forces", nameof(OpordDayPlanModel.FriendlyForces)),

            E(Story, OpordSection.Mission, "A. Opis fabularny", "A. Story", nameof(OpordDayPlanModel.MissionLoreDesc)),
            E(MainTask, OpordSection.Mission, "B. Zadanie główne", "B. Main task",
                nameof(OpordDayPlanModel.MissionWho), nameof(OpordDayPlanModel.MissionWhat), nameof(OpordDayPlanModel.MissionWhen),
                nameof(OpordDayPlanModel.MissionWhere), nameof(OpordDayPlanModel.MissionWhy), nameof(OpordDayPlanModel.MissionFullStatement)),
            E(ExtraTasks, OpordSection.Mission, "C. Zadania dodatkowe", "C. Additional tasks", nameof(OpordDayPlanModel.AdditionalTasksSummary)),

            E(Intent, OpordSection.Execution, "A. Zamiar dowódcy", "A. Commander's intent", nameof(OpordDayPlanModel.CommandersIntent)),
            E(Concept, OpordSection.Execution, "B. Koncepcja działania", "B. Concept of operations", nameof(OpordDayPlanModel.ConceptOfOperations)),
            E(SubunitTasks, OpordSection.Execution, "C. Zadania pododdziałów", "C. Tasks to sub-units", nameof(OpordDayPlanModel.TasksToSubordinateUnits)),
            E(Coordination, OpordSection.Execution, "D. Koordynacja i ROE", "D. Coordination and ROE",
                nameof(OpordDayPlanModel.CoordinatingAndRoe), nameof(OpordDayPlanModel.CoordinationMeasures)),
            E(ChainOfCommand, OpordSection.Execution, "E. Łańcuch dowodzenia", "E. Chain of command", nameof(OpordDayPlanModel.SuccessionOfCommand)),
            E(Roster, OpordSection.Execution, "F. Skład oddziału", "F. Squad roster",
                nameof(OpordDayPlanModel.SquadRoster), nameof(OpordDayPlanModel.EnableSquadRosterTable)),

            E(Channels, OpordSection.Signals, "A. Kanały łączności", "A. Radio channels",
                nameof(OpordDayPlanModel.PrimaryChannel), nameof(OpordDayPlanModel.AlternateChannel), nameof(OpordDayPlanModel.HqChannel),
                nameof(OpordDayPlanModel.PrimaryRadioFreq), nameof(OpordDayPlanModel.BackupRadioFreq), nameof(OpordDayPlanModel.HqRadioFreq),
                nameof(OpordDayPlanModel.SyncedCommsMatrixSummary), nameof(OpordDayPlanModel.IncludeCustomChannelsTable),
                nameof(OpordDayPlanModel.CustomChannelsTableText), nameof(OpordDayPlanModel.CustomChannels)),
            E(CodeNames, OpordSection.Signals, "B. Kryptonimy obiektów", "B. Code names", nameof(OpordDayPlanModel.TargetCodeNames)),
            E(Codewords, OpordSection.Signals, "C. Słowa kodowe", "C. Codewords", nameof(OpordDayPlanModel.CodewordsTable)),
            E(Sarneg, OpordSection.Signals, "D. Klucz SARNEG", "D. SARNEG key", nameof(OpordDayPlanModel.SarnegKeyWord10)),
            E(Challenge, OpordSection.Signals, "E. Hasła rozpoznawcze", "E. Challenge and password", nameof(OpordDayPlanModel.ChallengeAndPassword)),
            E(Medical, OpordSection.Signals, "F. Leczenie i respawn", "F. Medical and respawn", nameof(OpordDayPlanModel.MedevacRules)),

            E(Supply, OpordSection.Logistics, "A. Zaopatrzenie i styl wyposażenia", "A. Supply and loadout", nameof(OpordDayPlanModel.RespawnAndSupply)),
            E(Gear, OpordSection.Logistics, "B. Szpejlista", "B. Gear checklist", nameof(OpordDayPlanModel.SquadGearChecklist)),
            E(SpecialEquipment, OpordSection.Logistics, "C. Wyposażenie specjalne", "C. Special equipment", nameof(OpordDayPlanModel.SpecialEquipment)),
            E(Travel, OpordSection.Logistics, "D. Dojazd i parking", "D. Travel and parking", nameof(OpordDayPlanModel.TravelAndParking)),
            E(Rules, OpordSection.Logistics, "E. Regulamin gry", "E. Game rules", nameof(OpordDayPlanModel.GameRulesLink)),

            E(RolesAnnex, OpordSection.Annexes, "Załącznik 1. Role drużynowe", "Annex 1. Squad roles",
                nameof(OpordDayPlanModel.EnableRolesAnnex), nameof(OpordDayPlanModel.CustomRolesAnnex)),
            E(TasksAnnex, OpordSection.Annexes, "Załącznik 2. Opracowanie zadań", "Annex 2. Tasks breakdown", nameof(OpordDayPlanModel.Annex2TasksAnalysis)),
            E(MapAnnex, OpordSection.Annexes, "Załącznik 3. Mapa", "Annex 3. Map",
                nameof(OpordDayPlanModel.IncludeAnnex3Map), nameof(OpordDayPlanModel.Annex3MapTitle), nameof(OpordDayPlanModel.Annex3MapNotes),
                nameof(OpordDayPlanModel.Annex3MapImageId), nameof(OpordDayPlanModel.Annex3MapSource)),
        };

        private static readonly Lazy<Dictionary<string, OpordElement>> ByKey = new Lazy<Dictionary<string, OpordElement>>(() =>
            All.ToDictionary(e => e.Key, StringComparer.Ordinal));

        private static readonly Lazy<Dictionary<string, string>> ByField = new Lazy<Dictionary<string, string>>(() =>
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var element in All)
                foreach (string field in element.Fields)
                    map.TryAdd(field, element.Key);
            return map;
        });

        public static OpordElement? Find(string? key) =>
            key != null && ByKey.Value.TryGetValue(key.Trim(), out var element) ? element : null;

        /// <summary>Element, który niesie pole dnia (nazwa właściwości OpordDayPlanModel); null — pole bez ptaszka.</summary>
        public static string? KeyOfField(string? field) =>
            field != null && ByField.Value.TryGetValue(field, out string? key) ? key : null;

        public static IEnumerable<OpordElement> InSection(OpordSection section) => All.Where(e => e.Section == section);

        // ------------------------------------------------------------------ stan w rozkazie strony

        /// <summary>Wyłączone elementy rozkazu strony (bez powtórzeń). Klucz nieznany tej wersji Buildera zostaje w rozkazie.</summary>
        public static HashSet<string> Hidden(OpordParagraphModel? model)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? key in model?.HiddenItems ?? new List<string>())
                if (!string.IsNullOrWhiteSpace(key)) set.Add(key.Trim());
            return set;
        }

        public static bool IsHidden(OpordParagraphModel? model, string key)
        {
            if (model?.HiddenItems == null || string.IsNullOrWhiteSpace(key)) return false;
            string wanted = key.Trim();
            return model.HiddenItems.Any(k => string.Equals((k ?? "").Trim(), wanted, StringComparison.Ordinal));
        }

        /// <summary>Ptaszek elementu: true — element poza rozkazem. Zwraca true, gdy stan się zmienił.</summary>
        public static bool SetHidden(OpordParagraphModel model, string key, bool hidden)
        {
            if (model == null || string.IsNullOrWhiteSpace(key)) return false;
            Normalize(model);
            string wanted = key.Trim();
            bool now = model.HiddenItems.Contains(wanted, StringComparer.Ordinal);
            if (now == hidden) return false;
            if (hidden) model.HiddenItems.Add(wanted);
            else model.HiddenItems.RemoveAll(k => string.Equals(k, wanted, StringComparison.Ordinal));
            // Kolejność ekranu, potem klucze innych wersji — ta sama lista daje ten sam zapis projektu.
            var order = All.Select((e, i) => (e.Key, i)).ToDictionary(p => p.Key, p => p.i, StringComparer.Ordinal);
            model.HiddenItems = model.HiddenItems
                .OrderBy(k => order.TryGetValue(k, out int i) ? i : int.MaxValue)
                .ThenBy(k => k, StringComparer.Ordinal)
                .ToList();
            return true;
        }

        /// <summary>Lista bez pustych i powtórzonych kluczy (plik projektu albo starszy Builder bez tego pola).</summary>
        public static void Normalize(OpordParagraphModel? model)
        {
            if (model == null) return;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var clean = new List<string>();
            foreach (string? key in model.HiddenItems ?? new List<string>())
            {
                string k = (key ?? "").Trim();
                if (k.Length > 0 && seen.Add(k)) clean.Add(k);
            }
            model.HiddenItems = clean;
        }

        /// <summary>Wszystkie elementy rozdziału poza rozkazem — rozdział nie ma czego pokazać (spis rozkazu, nagłówki wydruku).</summary>
        public static bool AllHidden(ISet<string> hidden, OpordSection section)
        {
            var keys = InSection(section).Select(e => e.Key).ToList();
            return keys.Count > 0 && keys.All(hidden.Contains);
        }

        /// <summary>Każdy z podanych elementów poza rozkazem.</summary>
        public static bool AllHidden(ISet<string> hidden, params string[] keys) => keys.Length > 0 && keys.All(hidden.Contains);

        // ------------------------------------------------------------------ wysyłka

        private static readonly Lazy<Dictionary<string, PropertyInfo>> DayProperties = new Lazy<Dictionary<string, PropertyInfo>>(() =>
            typeof(OpordDayPlanModel).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite)
                .ToDictionary(p => p.Name, StringComparer.Ordinal));

        /// <summary>
        /// Rozkaz do wysłania (kopia z OpordExport.Prepare): pola wyłączonych elementów puste w każdym dniu — tekst "",
        /// przełącznik false, tabela pusta. Wydruk, Discord, opord.json i FRAGO pomijają puste pola, więc element znika
        /// wszędzie naraz. Zwraca liczbę wyczyszczonych elementów.
        /// </summary>
        public static int ApplyHidden(OpordParagraphModel? prepared)
        {
            if (prepared?.Days == null) return 0;
            var hidden = Hidden(prepared);
            int count = 0;
            foreach (var element in All)
            {
                if (!hidden.Contains(element.Key)) continue;
                count++;
                foreach (var day in prepared.Days)
                    if (day != null) Blank(day, element);
            }
            return count;
        }

        /// <summary>Czyści pola elementu w jednym dniu (kopia do wysłania — nigdy rozkaz na ekranie).</summary>
        public static void Blank(OpordDayPlanModel day, OpordElement element)
        {
            if (day == null || element == null) return;
            element.Extra?.Invoke(day);
            foreach (string field in element.Fields)
            {
                if (!DayProperties.Value.TryGetValue(field, out var prop)) continue;
                if (prop.PropertyType == typeof(string)) prop.SetValue(day, "");
                else if (prop.PropertyType == typeof(bool)) prop.SetValue(day, false);
                else if (typeof(IList).IsAssignableFrom(prop.PropertyType) && !prop.PropertyType.IsArray)
                    prop.SetValue(day, Activator.CreateInstance(prop.PropertyType));
            }
        }

        /// <summary>„Poza rozkazem: D. Klucz SARNEG, Załącznik 3. Mapa” — podpowiedź pod spisem rozkazu.</summary>
        public static string HiddenSummary(ISet<string> hidden, bool english)
        {
            var names = All.Where(e => hidden.Contains(e.Key)).Select(e => english ? e.En : e.Pl).ToList();
            if (names.Count == 0) return "";
            return (english ? "Not in the order: " : "Poza rozkazem: ") + string.Join(", ", names);
        }
    }
}
