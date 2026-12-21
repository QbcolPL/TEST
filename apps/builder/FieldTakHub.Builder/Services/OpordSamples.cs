using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>Pole tekstowe rozkazu dnia: sekcja ekranu, odczyt i zapis. Applies — pole liczy się tylko, gdy trafia do rozkazu.</summary>
    internal sealed record OpordTextField(
        OpordSection Section,
        string Key,
        Func<OpordDayPlanModel, string> Get,
        Action<OpordDayPlanModel, string> Set,
        Func<OpordDayPlanModel, bool>? Applies = null)
    {
        public bool IsUsed(OpordDayPlanModel day) => Applies == null || Applies(day);
    }

    /// <summary>
    /// Teksty przykładowe rozkazu (etap 1 modułu OPORD). Nowy rozkaz dostaje wzory treści, żeby było widać, co wpisać.
    /// Ekran oznacza pola, w których wzór został („tekst przykładowy”), i liczy je w spisie sekcji — bez tego wzory
    /// trafiały niezauważone na wydruk, do paczki i na telefon.
    /// </summary>
    internal static class OpordSamples
    {
        public static readonly IReadOnlyList<OpordTextField> TextFields = new[]
        {
            new OpordTextField(OpordSection.Header, nameof(OpordDayPlanModel.MapReferences), d => d.MapReferences, (d, v) => d.MapReferences = v),
            new OpordTextField(OpordSection.Header, nameof(OpordDayPlanModel.DaySpecificTasks), d => d.DaySpecificTasks, (d, v) => d.DaySpecificTasks = v),

            new OpordTextField(OpordSection.Situation, nameof(OpordDayPlanModel.AreaOfInterestPoiDesc), d => d.AreaOfInterestPoiDesc, (d, v) => d.AreaOfInterestPoiDesc = v),
            new OpordTextField(OpordSection.Situation, nameof(OpordDayPlanModel.TerrainAndWeather), d => d.TerrainAndWeather, (d, v) => d.TerrainAndWeather = v),
            new OpordTextField(OpordSection.Situation, nameof(OpordDayPlanModel.EnemyForces), d => d.EnemyForces, (d, v) => d.EnemyForces = v),
            new OpordTextField(OpordSection.Situation, nameof(OpordDayPlanModel.FriendlyForces), d => d.FriendlyForces, (d, v) => d.FriendlyForces = v),

            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionLoreDesc), d => d.MissionLoreDesc, (d, v) => d.MissionLoreDesc = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionWho), d => d.MissionWho, (d, v) => d.MissionWho = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionWhat), d => d.MissionWhat, (d, v) => d.MissionWhat = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionWhen), d => d.MissionWhen, (d, v) => d.MissionWhen = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionWhere), d => d.MissionWhere, (d, v) => d.MissionWhere = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.MissionWhy), d => d.MissionWhy, (d, v) => d.MissionWhy = v),
            new OpordTextField(OpordSection.Mission, nameof(OpordDayPlanModel.AdditionalTasksSummary), d => d.AdditionalTasksSummary, (d, v) => d.AdditionalTasksSummary = v),

            new OpordTextField(OpordSection.Execution, nameof(OpordDayPlanModel.CommandersIntent), d => d.CommandersIntent, (d, v) => d.CommandersIntent = v),
            new OpordTextField(OpordSection.Execution, nameof(OpordDayPlanModel.ConceptOfOperations), d => d.ConceptOfOperations, (d, v) => d.ConceptOfOperations = v),
            new OpordTextField(OpordSection.Execution, nameof(OpordDayPlanModel.TasksToSubordinateUnits), d => d.TasksToSubordinateUnits, (d, v) => d.TasksToSubordinateUnits = v),
            new OpordTextField(OpordSection.Execution, nameof(OpordDayPlanModel.CoordinatingAndRoe), d => d.CoordinatingAndRoe, (d, v) => d.CoordinatingAndRoe = v),
            new OpordTextField(OpordSection.Execution, nameof(OpordDayPlanModel.SuccessionOfCommand), d => d.SuccessionOfCommand, (d, v) => d.SuccessionOfCommand = v),

            new OpordTextField(OpordSection.Signals, nameof(OpordDayPlanModel.TargetCodeNames), d => d.TargetCodeNames, (d, v) => d.TargetCodeNames = v),
            new OpordTextField(OpordSection.Signals, nameof(OpordDayPlanModel.ChallengeAndPassword), d => d.ChallengeAndPassword, (d, v) => d.ChallengeAndPassword = v),
            new OpordTextField(OpordSection.Signals, nameof(OpordDayPlanModel.MedevacRules), d => d.MedevacRules, (d, v) => d.MedevacRules = v),

            new OpordTextField(OpordSection.Logistics, nameof(OpordDayPlanModel.RespawnAndSupply), d => d.RespawnAndSupply, (d, v) => d.RespawnAndSupply = v),
            new OpordTextField(OpordSection.Logistics, nameof(OpordDayPlanModel.SquadGearChecklist), d => d.SquadGearChecklist, (d, v) => d.SquadGearChecklist = v),
            new OpordTextField(OpordSection.Logistics, nameof(OpordDayPlanModel.SpecialEquipment), d => d.SpecialEquipment, (d, v) => d.SpecialEquipment = v),
            new OpordTextField(OpordSection.Logistics, nameof(OpordDayPlanModel.TravelAndParking), d => d.TravelAndParking, (d, v) => d.TravelAndParking = v),

            new OpordTextField(OpordSection.Annexes, nameof(OpordDayPlanModel.Annex2TasksAnalysis), d => d.Annex2TasksAnalysis, (d, v) => d.Annex2TasksAnalysis = v),
            new OpordTextField(OpordSection.Annexes, nameof(OpordDayPlanModel.Annex3MapTitle), d => d.Annex3MapTitle, (d, v) => d.Annex3MapTitle = v, d => d.IncludeAnnex3Map),
            new OpordTextField(OpordSection.Annexes, nameof(OpordDayPlanModel.Annex3MapNotes), d => d.Annex3MapNotes, (d, v) => d.Annex3MapNotes = v, d => d.IncludeAnnex3Map),
        };

        /// <summary>Pola, które ekran pokazuje jako puste sekcje („do uzupełnienia”) — tylko te z samymi polami tekstowymi.</summary>
        private static readonly OpordSection[] SectionsWithTextOnly =
        {
            OpordSection.Situation, OpordSection.Mission, OpordSection.Execution, OpordSection.Logistics
        };

        private static readonly Lazy<HashSet<string>> Texts = new Lazy<HashSet<string>>(BuildTexts);
        private static readonly Lazy<Regex[]> LegacyDayTemplates = new Lazy<Regex[]>(BuildLegacyTemplates);

        /// <summary>Tekst jest wzorem z nowego rozkazu (po polsku albo po angielsku) albo wzorem dnia z dawnego „+”.</summary>
        public static bool IsSample(string? value)
        {
            string text = Normalize(value);
            if (text.Length == 0) return false;
            return Texts.Value.Contains(text) || LegacyDayTemplates.Value.Any(r => r.IsMatch(text));
        }

        /// <summary>Pole należy do elementu wyłączonego ptaszkiem (OpordElements) — nie trafia do rozkazu, więc się nie liczy.</summary>
        private static bool Off(ISet<string>? hidden, string field)
        {
            if (hidden == null || hidden.Count == 0) return false;
            string? key = OpordElements.KeyOfField(field);
            return key != null && hidden.Contains(key);
        }

        private static bool On(OpordTextField field, OpordDayPlanModel day, ISet<string>? hidden) =>
            field.IsUsed(day) && !Off(hidden, field.Key);

        /// <summary>Teksty przykładowe w sekcji; hidden — elementy wyłączone ptaszkiem w rozkazie strony (nie liczą się).</summary>
        public static int Count(OpordDayPlanModel day, OpordSection section, ISet<string>? hidden = null)
        {
            if (day == null) return 0;
            int count = TextFields.Count(f => f.Section == section && On(f, day, hidden) && IsSample(f.Get(day)));
            if (section == OpordSection.Execution && day.EnableSquadRosterTable && !Off(hidden, nameof(OpordDayPlanModel.SquadRoster)) &&
                IsDefaultRoster(day.SquadRoster)) count++;
            if (section == OpordSection.Signals && !Off(hidden, nameof(OpordDayPlanModel.CodewordsTable)) && IsDefaultCodewords(day.CodewordsTable)) count++;
            return count;
        }

        /// <summary>„Wyczyść teksty przykładowe” w sekcji: wzory znikają, tekst organizatora zostaje. Zwraca liczbę wyczyszczonych pól.</summary>
        public static int Clear(OpordDayPlanModel day, OpordSection section, ISet<string>? hidden = null)
        {
            if (day == null) return 0;
            int cleared = 0;
            foreach (var field in TextFields.Where(f => f.Section == section && On(f, day, hidden)))
            {
                if (!IsSample(field.Get(day))) continue;
                field.Set(day, "");
                cleared++;
            }
            if (section == OpordSection.Execution && day.EnableSquadRosterTable && !Off(hidden, nameof(OpordDayPlanModel.SquadRoster)) &&
                IsDefaultRoster(day.SquadRoster))
            {
                day.SquadRoster = new List<OpordRosterRow>();
                cleared++;
            }
            if (section == OpordSection.Signals && !Off(hidden, nameof(OpordDayPlanModel.CodewordsTable)) && IsDefaultCodewords(day.CodewordsTable))
            {
                day.CodewordsTable = new List<OpordCodewordRow>();
                cleared++;
            }
            if (section == OpordSection.Mission && cleared > 0)
                day.MissionFullStatement = OpordBuilderManager.MissionSentence(day);
            return cleared;
        }

        /// <summary>Sekcja bez żadnej treści — w spisie „do uzupełnienia” zamiast ✓.</summary>
        public static bool IsEmpty(OpordDayPlanModel day, OpordSection section, ISet<string>? hidden = null)
        {
            if (day == null || !SectionsWithTextOnly.Contains(section)) return false;
            bool anyText = TextFields.Any(f => f.Section == section && On(f, day, hidden) && Normalize(f.Get(day)).Length > 0);
            if (anyText) return false;
            if (section == OpordSection.Execution && day.EnableSquadRosterTable && !Off(hidden, nameof(OpordDayPlanModel.SquadRoster)) &&
                (day.SquadRoster?.Count ?? 0) > 0) return false;
            if (section == OpordSection.Logistics && !Off(hidden, nameof(OpordDayPlanModel.GameRulesLink)) && !IsEmptyLink(day.GameRulesLink)) return false;
            return true;
        }

        public static bool IsEmptyLink(string? link)
        {
            string t = (link ?? "").Trim();
            return t.Length == 0 || t == "https://" || t == "http://";
        }

        // ------------------------------------------------------------------ tabele z nowego rozkazu

        public static List<OpordRosterRow> DefaultRoster() => new List<OpordRosterRow>
        {
            new OpordRosterRow { OperatorOrTeam = "ALFA-1", PrimaryRole = "Lider (Dowódca polowy)", SecondaryRole = "Adiutant", WeaponAndGear = "Karabinek szturmowy + ATAK" },
            new OpordRosterRow { OperatorOrTeam = "ALFA-2", PrimaryRole = "Navi (Nawigator)", SecondaryRole = "Czujka", WeaponAndGear = "Karabinek szturmowy + Garmin/ATAK" },
            new OpordRosterRow { OperatorOrTeam = "ALFA-3", PrimaryRole = "RTO (Radiooperator)", SecondaryRole = "Foto (Fotograf)", WeaponAndGear = "Karabinek szturmowy + Radio DualBand + LoRa" },
            new OpordRosterRow { OperatorOrTeam = "ALFA-4", PrimaryRole = "Med (Medyk)", SecondaryRole = "O-O (Organizator Obrony)", WeaponAndGear = "DMR / Wsparcie + Pakiet Medyczny" }
        };

        public static List<OpordCodewordRow> DefaultCodewords() => new List<OpordCodewordRow>
        {
            new OpordCodewordRow { CodeWord = "KONTAKT / WRÓG", CodeLetter = "K", CodeDigit = "1", DuressWord = "CZERWONY" },
            new OpordCodewordRow { CodeWord = "ODWRÓT / ZERWANIE", CodeLetter = "Z", CodeDigit = "2", DuressWord = "MGŁA" },
            new OpordCodewordRow { CodeWord = "ZBIÓRKA NA FOB", CodeLetter = "B", CodeDigit = "5", DuressWord = "BURZA" }
        };

        public static bool IsDefaultRoster(List<OpordRosterRow>? rows)
        {
            var defaults = DefaultRoster();
            if (rows == null || rows.Count != defaults.Count) return false;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var d = defaults[i];
                if (!Same(r.OperatorOrTeam, d.OperatorOrTeam) || !Same(r.PrimaryRole, d.PrimaryRole) ||
                    !Same(r.SecondaryRole, d.SecondaryRole) || !Same(r.WeaponAndGear, d.WeaponAndGear))
                    return false;
            }
            return true;
        }

        public static bool IsDefaultCodewords(List<OpordCodewordRow>? rows)
        {
            var defaults = DefaultCodewords();
            if (rows == null || rows.Count != defaults.Count) return false;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var d = defaults[i];
                if (!Same(r.CodeWord, d.CodeWord) || !Same(r.CodeLetter, d.CodeLetter) ||
                    !Same(r.CodeDigit, d.CodeDigit) || !Same(r.DuressWord, d.DuressWord))
                    return false;
            }
            return true;
        }

        /// <summary>Wartość z tabeli wzorów, po polsku albo w angielskim tłumaczeniu wzoru.</summary>
        private static bool Same(string? value, string polishDefault)
        {
            string v = Normalize(value);
            return v == polishDefault || v == OpordBuilderManager.MapBilingualString(polishDefault, true);
        }

        private static string Normalize(string? value) => (value ?? "").Replace("\r\n", "\n").Trim();

        private static HashSet<string> BuildTexts()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            var fresh = new OpordDayPlanModel();
            var polish = TextFields.Select(f => f.Get(fresh)).ToList();
            // Wzory dawnych rozkazów, których nowy rozkaz już nie wpisuje.
            polish.Add("Drużyna zadaniowa BLUFOR");
            polish.Add("Brak pobranego raportu (kliknij przycisk METOC dla tego dnia)");
            polish.Add("Mapa taktyczna rejonu działań (AO) — Arkusz sztabowy");
            polish.Add("Siatka współrzędnych, granica terenu gry (AO) oraz punkty charakterystyczne zgodnie z legendą mapy.");
            foreach (string text in polish)
            {
                string pl = Normalize(text);
                if (pl.Length == 0) continue;
                set.Add(pl);
                set.Add(Normalize(OpordBuilderManager.MapBilingualString(pl, true)));
            }
            set.Remove("");
            return set;
        }

        /// <summary>Wzory, które dawny przycisk „+” wpisywał w kolejny dzień (z jego numerem), po polsku i po angielsku.</summary>
        private static Regex[] BuildLegacyTemplates()
        {
            string[] templates =
            {
                "• 08:30 — Odprawa sztabowa na Dzień {N}\n• 09:00 — Wyjście w rejon działań (Dzień {N})\n• 14:00 — Realizacja zadań głównych Dnia {N}",
                "• 08:30 — HQ Briefing for Day {N}\n• 09:00 — Deploy to AO (Day {N})\n• 14:00 — Primary tasks for Day {N}",
                "Analiza terenu i pogody dla Dnia {N} (kliknij przycisk METOC, aby pobrać prognozę na ten dzień).",
                "Terrain & weather analysis for Day {N} (click METOC button to fetch forecast for this day).",
                "Brak pobranego raportu dla Dnia {N}",
                "No METOC report fetched for Day {N}",
                "1. Misja wyższego dowództwa (HQ): Kontrola sektora w Dniu {N}.",
                "zrealizuje zadania operacyjne wyznaczone na Dzień {N}",
                "will execute operational tasks assigned for Day {N}",
                "w godzinach operacyjnych Dnia {N}",
                "during operational hours of Day {N}",
                "• Zadania dodatkowe wyznaczone na Dzień {N}...",
                "• Additional tasks assigned for Day {N}...",
                "Skuteczna realizacja zadań Dnia {N} z zachowaniem pełnej łączności.",
                "Priorytety i styl działania na Dzień {N}.",
                "• Kryptonimy celów na Dzień {N}: OBJ ALPHA = 'ZAMEK-{N}' | FOB = 'BAZA-{N}'",
                "• Target Code Names for Day {N}: OBJ ALPHA = 'CASTLE-{N}' | FOB = 'BASE-{N}'",
                "a) Werbalne (Dzień {N} — Wywołanie - Odpowiedź - Potwierdzenie): WILK - KIEŁ - WATAHA\nb) Niewerbalne: 2 błyski czerwonym światłem - 1 błysk",
                "a) Verbal (Day {N} — Challenge - Reply - Confirm): WOLF - FANG - PACK\nb) Non-verbal: 2 red flashes - 1 flash",
                "Wyposażenie specjalne na Dzień {N}.",
                "ZAŁĄCZNIK 2 — OPRACOWANIE ZADAŃ (DZIEŃ {N}):\n• Analiza priorytetów i podział zespołów na zadania w Dniu {N}.",
                "ANNEX 2 — TASKS BREAKDOWN (DAY {N}):\n• Priority analysis and team assignments for Day {N}.",
                "1. Skład, dyspozycja i siła: Patrole przeciwnika w sektorze.\n2. Kursy działań wroga (COA): Kontratak i zasadzki.",
                "Pierwsze trafienie: opatrunek (2 min). Drugie trafienie: odejście na Respawn.",
                "Styl wyposażenia: Na 12h w terenie.",
                "SZPEJLISTA: Okulary ochronne, czerwona szmatka (dead-rag), latarka czerwona, radio PMR/VHF, telefon z Field TAK Hub & ATAK-CIV.",
                "1. Parking: Zgodnie z pinezką zbiórki w paczce .GPX / .KMZ.",
                "w celu utrzymania inicjatywy taktycznej."
            };
            return templates
                .Select(t => new Regex("^" + Regex.Escape(t).Replace("\\{N}", "\\d+") + "$", RegexOptions.CultureInvariant))
                .ToArray();
        }
    }
}
