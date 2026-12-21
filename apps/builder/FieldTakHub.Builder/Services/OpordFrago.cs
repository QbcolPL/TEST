using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// FRAGO — zmiana rozkazu w trakcie gry (paczka 2.2). Builder porównuje rozkaz strony z ostatnio wydanym punkt po punkcie,
    /// dzień po dniu, i zapisuje w rozkazie (pole Frago w opord.json) numer, czas wydania, jedno zdanie organizatora i listę zmian.
    /// Punkty nazywają się jak na wydruku i w telefonie („A. Kanały łączności”), więc aplikacja 1.2.0 oznacza po nich zmienione
    /// miejsca. Ostatnio wydany rozkaz to kopia z <see cref="Snapshot"/> w pliku projektu (OpordProjectStore, pole „issued”):
    /// zapisuje ją budowa paczki strony, dopóki strona nie ma FRAGO, i każde wydane FRAGO. Format opisuje docs/FRAGO.md.
    /// </summary>
    internal static class OpordFrago
    {
        /// <summary>Najdłuższa wartość pokazywana jako „było → jest”. Dłuższy albo wielowierszowy tekst jest tylko oznaczony.</summary>
        public const int ShortValueMax = 60;

        /// <summary>Punkt „dzień dodany albo usunięty” (rozdział 0).</summary>
        public const string DayItem = "Dzień";

        /// <summary>Punkt rozkazu do porównania: rozdział (jak OpordSection), nazwa po polsku i po angielsku, tekst albo wiersze tabeli.</summary>
        internal sealed record Item(int Section, string Pl, string En, IReadOnlyList<string> Values, bool IsTable);

        private static readonly Lazy<Dictionary<string, string>> EnglishNames = new Lazy<Dictionary<string, string>>(() =>
            Items(new OpordDayPlanModel())
                .GroupBy(i => i.Pl, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().En, StringComparer.Ordinal));

        // ------------------------------------------------------------------ kopia wydanego rozkazu

        /// <summary>
        /// Kopia rozkazu do porównań: rozkaz przygotowany do wysłania (OpordExport.Prepare), w każdym dniu kanały wpisane
        /// do CustomChannels (własna tabela dnia albo kanały strony z karty generatora paczek), bez pola Frago.
        /// </summary>
        public static JsonObject Snapshot(OpordParagraphModel prepared, OpordSideInfo info)
        {
            var copy = JsonSerializer.Deserialize<OpordParagraphModel>(JsonSerializer.Serialize(prepared)) ?? new OpordParagraphModel();
            copy.Frago = null;
            copy.Days ??= new List<OpordDayPlanModel>();
            copy.Days.RemoveAll(d => d == null);
            // Kanały wyłączone ptaszkiem nie wracają z karty strony — w rozkazie ich nie ma.
            bool channelsOff = OpordElements.IsHidden(copy, OpordElements.Channels);
            foreach (var day in copy.Days)
                day.CustomChannels = channelsOff ? new List<OpordChannelRow>() : OpordExport.EffectiveChannels(day, info);
            return JsonSerializer.SerializeToNode(copy) as JsonObject ?? new JsonObject();
        }

        /// <summary>
        /// Budowa paczki strony: dopóki strona nie ma FRAGO, wydany rozkaz to ostatnio zbudowana paczka. Po pierwszym FRAGO
        /// wydany rozkaz zmieniają już tylko kolejne FRAGO — paczka zbudowana później nie ukrywa zmian przed następnym FRAGO.
        /// True — zapamiętana kopia się zmieniła (projekt trzeba zapisać).
        /// </summary>
        public static bool RememberBuilt(string? sideName, OpordParagraphModel? prepared)
        {
            string side = (sideName ?? "").Trim();
            if (side.Length == 0 || prepared == null) return false;
            var stored = OpordProjectStore.IssuedSnapshot(side);
            if (stored != null && prepared.Frago != null && prepared.Frago.Number > 0) return false;
            var snapshot = Snapshot(prepared, OpordExport.Side(side));
            if (stored != null && string.Equals(stored.ToJsonString(), snapshot.ToJsonString(), StringComparison.Ordinal)) return false;
            OpordProjectStore.SetIssued(side, snapshot);
            return true;
        }

        // ------------------------------------------------------------------ porównanie

        /// <summary>Zmiany między wydanym a bieżącym rozkazem (obie kopie z <see cref="Snapshot"/>): dni w rozkazie po kolei.</summary>
        public static List<OpordFragoChange> Compare(JsonObject? issued, JsonObject? current)
        {
            var before = Days(issued);
            var after = Days(current);
            var changes = new List<OpordFragoChange>();
            int common = Math.Min(before.Count, after.Count);
            for (int i = 0; i < common; i++)
            {
                var oldItems = Items(before[i]);
                var newItems = Items(after[i]);
                for (int k = 0; k < newItems.Count && k < oldItems.Count; k++)
                {
                    if (newItems[k].IsTable) CompareRows(changes, after[i], newItems[k], oldItems[k].Values, newItems[k].Values);
                    else CompareText(changes, after[i], newItems[k], First(oldItems[k].Values), First(newItems[k].Values));
                }
            }
            for (int i = common; i < after.Count; i++)
                changes.Add(Change(after[i], 0, DayItem, "", DayLabel(after[i])));
            for (int i = common; i < before.Count; i++)
                changes.Add(Change(before[i], 0, DayItem, DayLabel(before[i]), ""));
            return changes;
        }

        /// <summary>Punkty dnia w kolejności wydruku. Lista ma zawsze te same punkty (także puste), żeby porównać dwa dni pozycja po pozycji.</summary>
        public static List<Item> Items(OpordDayPlanModel d)
        {
            static Item TextItem(int section, string pl, string en, string? value) =>
                new Item(section, pl, en, new[] { Norm(value) }, false);
            static Item TableItem(int section, string pl, string en, IEnumerable<string> rows) =>
                new Item(section, pl, en, rows.Select(Norm).Where(r => r.Length > 0).ToList(), true);

            var roster = d.EnableSquadRosterTable
                ? (d.SquadRoster ?? new List<OpordRosterRow>()).Select(r => Join(r.OperatorOrTeam, r.PrimaryRole, r.SecondaryRole, r.WeaponAndGear))
                : Enumerable.Empty<string>();
            var channels = (d.CustomChannels ?? new List<OpordChannelRow>())
                .Select(c => Join(c.RoleName, c.BandType, c.FreqMhz, c.ToneOrCode));
            var codewords = (d.CodewordsTable ?? new List<OpordCodewordRow>())
                .Where(c => !string.IsNullOrWhiteSpace(c.CodeWord) || !string.IsNullOrWhiteSpace(c.DuressWord))
                .Select(c => Join(c.CodeWord, Prefixed("litera ", c.CodeLetter), Prefixed("cyfra ", c.CodeDigit), Prefixed("alarm: ", c.DuressWord)));
            var roles = d.EnableRolesAnnex
                ? (d.CustomRolesAnnex ?? new List<OpordRoleDefinitionRow>()).Where(r => !string.IsNullOrWhiteSpace(r.RoleName)).Select(r => Join(r.RoleName, r.DutyMode, r.Description))
                : Enumerable.Empty<string>();
            string mission = string.IsNullOrWhiteSpace(d.MissionFullStatement)
                ? OpordScreenSpec.MissionSentence(d.MissionWho, d.MissionWhat, d.MissionWhen, d.MissionWhere, d.MissionWhy)
                : d.MissionFullStatement;
            string coordination = string.IsNullOrWhiteSpace(d.CoordinatingAndRoe) ? d.CoordinationMeasures : d.CoordinatingAndRoe;
            string rules = OpordSamples.IsEmptyLink(d.GameRulesLink) ? "" : d.GameRulesLink;
            string annex3 = d.IncludeAnnex3Map
                ? string.Join("\n", new[] { d.Annex3MapTitle, d.Annex3MapNotes, d.Annex3MapImageId }.Select(Norm).Where(s => s.Length > 0))
                : "";

            return new List<Item>
            {
                TextItem(0, "Nazwa dnia", "Day name", d.DayTitle),
                TextItem(0, "Data", "Date", OpordScreenSpec.DateInputText(d.DateIso)),
                TextItem(0, "Klauzula", "Classification", d.Classification),
                TextItem(0, "Numer rozkazu", "Order number", d.OperationNumber),
                TextItem(0, "Sztab", "HQ", d.IssuingHq),
                TextItem(0, "DTG", "DTG", d.DtgIssued),
                TextItem(0, "Rejon", "Area", d.LocationName),
                TextItem(0, "Mapy", "Maps", d.MapReferences),
                TextItem(0, "Pogoda i światło", "Weather and light", Weather(d)),
                TextItem(0, "Harmonogram dnia", "Day schedule", d.DaySpecificTasks),
                TextItem(1, "A. Obszar zainteresowania", "A. Area of interest", d.AreaOfInterestPoiDesc),
                TextItem(1, "B. Teren i pogoda", "B. Terrain and weather", d.TerrainAndWeather),
                TextItem(1, "C. Siły przeciwnika", "C. Enemy forces", d.EnemyForces),
                TextItem(1, "D. Siły własne", "D. Friendly forces", d.FriendlyForces),
                TextItem(2, "A. Opis fabularny", "A. Story", d.MissionLoreDesc),
                TextItem(2, "B. Zadanie główne", "B. Main task", mission),
                TextItem(2, "C. Zadania dodatkowe", "C. Additional tasks", d.AdditionalTasksSummary),
                TextItem(3, "A. Zamiar dowódcy", "A. Commander's intent", d.CommandersIntent),
                TextItem(3, "B. Koncepcja działania", "B. Concept of operations", d.ConceptOfOperations),
                TextItem(3, "C. Zadania pododdziałów", "C. Tasks to sub-units", d.TasksToSubordinateUnits),
                TextItem(3, "D. Koordynacja i ROE", "D. Coordination and ROE", coordination),
                TextItem(3, "E. Łańcuch dowodzenia", "E. Chain of command", d.SuccessionOfCommand),
                TableItem(3, "F. Skład oddziału", "F. Squad roster", roster),
                TextItem(4, "A. Kanały łączności", "A. Radio channels", d.SyncedCommsMatrixSummary),
                TableItem(4, "A. Kanały łączności", "A. Radio channels", channels),
                TextItem(4, "B. Kryptonimy obiektów", "B. Code names", d.TargetCodeNames),
                TableItem(4, "C. Słowa kodowe", "C. Codewords", codewords),
                TextItem(4, "D. Klucz SARNEG", "D. SARNEG key", d.SarnegKeyWord10),
                TextItem(4, "E. Hasła rozpoznawcze", "E. Challenge and password", d.ChallengeAndPassword),
                TextItem(4, "F. Leczenie i respawn", "F. Medical and respawn", d.MedevacRules),
                TextItem(5, "A. Zaopatrzenie i styl wyposażenia", "A. Supply and loadout", d.RespawnAndSupply),
                TextItem(5, "B. Szpejlista", "B. Gear checklist", d.SquadGearChecklist),
                TextItem(5, "C. Wyposażenie specjalne", "C. Special equipment", d.SpecialEquipment),
                TextItem(5, "D. Dojazd i parking", "D. Travel and parking", d.TravelAndParking),
                TextItem(5, "E. Regulamin gry", "E. Game rules", rules),
                TableItem(6, "Załącznik 1. Role drużynowe", "Annex 1. Squad roles", roles),
                TextItem(6, "Załącznik 2. Opracowanie zadań", "Annex 2. Tasks breakdown", d.Annex2TasksAnalysis),
                TextItem(6, "Załącznik 3. Mapa", "Annex 3. Map", annex3),
            };
        }

        private static void CompareText(List<OpordFragoChange> changes, OpordDayPlanModel day, Item item, string old, string now)
        {
            if (string.Equals(old, now, StringComparison.Ordinal)) return;
            bool show = IsShort(old) && IsShort(now);
            changes.Add(Change(day, item.Section, item.Pl, show ? old : "", show ? now : ""));
        }

        /// <summary>
        /// Tabela: wiersze obecne w obu wersjach są bez zmian. Usunięte i dodane wiersze idą w pary „było → jest” w kolejności;
        /// sama zmiana kolejności wierszy to jedna zmiana bez wartości.
        /// </summary>
        private static void CompareRows(List<OpordFragoChange> changes, OpordDayPlanModel day, Item item, IReadOnlyList<string> old, IReadOnlyList<string> now)
        {
            if (old.SequenceEqual(now, StringComparer.Ordinal)) return;
            var removed = old.Where(r => !now.Contains(r, StringComparer.Ordinal)).ToList();
            var added = now.Where(r => !old.Contains(r, StringComparer.Ordinal)).ToList();
            int pairs = Math.Max(removed.Count, added.Count);
            if (pairs == 0)
            {
                changes.Add(Change(day, item.Section, item.Pl, "", ""));
                return;
            }
            for (int i = 0; i < pairs; i++)
            {
                string o = i < removed.Count ? removed[i] : "";
                string n = i < added.Count ? added[i] : "";
                bool show = IsShort(o) && IsShort(n);
                changes.Add(Change(day, item.Section, item.Pl, show ? o : "", show ? n : ""));
            }
        }

        private static List<OpordDayPlanModel> Days(JsonObject? snapshot)
        {
            if (snapshot == null) return new List<OpordDayPlanModel>();
            OpordParagraphModel? model;
            try { model = snapshot.Deserialize<OpordParagraphModel>(); }
            catch (Exception) { return new List<OpordDayPlanModel>(); }
            if (model == null || model.Days == null) return new List<OpordDayPlanModel>();
            model.Days.RemoveAll(d => d == null);
            if (model.Days.Count == 0) return new List<OpordDayPlanModel>();
            return OpordBuilderManager.GetSelectedDaysForExport(model);
        }

        private static OpordFragoChange Change(OpordDayPlanModel day, int section, string item, string old, string now) => new OpordFragoChange
        {
            Day = Norm(day.DayTitle),
            DateIso = (day.DateIso ?? "").Trim(),
            Section = section,
            Item = item,
            Old = old,
            New = now
        };

        private static string DayLabel(OpordDayPlanModel day)
        {
            string date = OpordScreenSpec.DateInputText(day.DateIso);
            string title = Norm(day.DayTitle);
            return date.Length == 0 ? title : (title.Length == 0 ? date : title + " · " + date);
        }

        private static string Weather(OpordDayPlanModel d) =>
            string.Join("\n", new[] { d.MetocCondition, d.MetocTemperature, d.MetocWind, d.MetocHumidityPrecip, d.MetocSunTimes, d.MetocMoonPhase }
                .Select(Norm).Where(s => s.Length > 0));

        private static string First(IReadOnlyList<string> values) => values.Count > 0 ? values[0] : "";

        private static bool IsShort(string value) => value.Length <= ShortValueMax && value.IndexOf('\n') < 0;

        /// <summary>Tekst do porównań: końce wierszy \n, bez spacji na końcach wierszy i całego tekstu.</summary>
        internal static string Norm(string? text)
        {
            var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.TrimEnd());
            return string.Join("\n", lines).Trim();
        }

        private static string Join(params string?[] parts) =>
            string.Join(" · ", parts.Select(p => Norm(p).Replace('\n', ' ')).Where(p => p.Length > 0));

        private static string Prefixed(string prefix, string? value) =>
            string.IsNullOrWhiteSpace(value) ? "" : prefix + value.Trim();

        // ------------------------------------------------------------------ wydanie

        /// <summary>Kolejne FRAGO strony: numer o jeden większy, czas wydania z przesunięciem strefy, zdanie w jednej linii.</summary>
        public static OpordFragoModel Next(OpordFragoModel? previous, string? summary, DateTimeOffset issuedAt, IEnumerable<OpordFragoChange> changes) => new OpordFragoModel
        {
            Number = Math.Max(0, previous?.Number ?? 0) + 1,
            IssuedAt = issuedAt.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
            Summary = Norm(summary).Replace('\n', ' '),
            Changes = (changes ?? Enumerable.Empty<OpordFragoChange>()).ToList()
        };

        /// <summary>Propozycja zdania podsumowania z nazw zmienionych punktów: „Zmiany: Kanały łączności, Harmonogram dnia”.</summary>
        public static string SuggestSummary(IEnumerable<OpordFragoChange> changes, bool english)
        {
            var names = (changes ?? Enumerable.Empty<OpordFragoChange>()).Select(c => ItemName(c.Item, english)).Where(n => n.Length > 0).Distinct().ToList();
            if (names.Count == 0) return "";
            string list = string.Join(", ", names.Take(3)) + (names.Count > 3 ? (english ? " and more" : " i inne") : "");
            return (english ? "Changes: " : "Zmiany: ") + list;
        }

        // ------------------------------------------------------------------ nazwy i teksty

        /// <summary>Nazwa punktu na wydruku: po polsku jak w telefonie, po angielsku z listy punktów.</summary>
        public static string Label(string? item, bool english)
        {
            string pl = (item ?? "").Trim();
            if (!english) return pl;
            if (pl == DayItem) return "Day";
            return EnglishNames.Value.TryGetValue(pl, out string? en) ? en : pl;
        }

        /// <summary>Nazwa punktu bez litery: „A. Kanały łączności” → „Kanały łączności”, „Załącznik 2. Opracowanie zadań” → „Opracowanie zadań”.</summary>
        public static string ItemName(string? item, bool english)
        {
            string name = Label(item, english);
            int dot = name.IndexOf(". ", StringComparison.Ordinal);
            return dot > 0 && dot <= 12 ? name.Substring(dot + 2) : name;
        }

        /// <summary>Rozdział zmiany: „4. Łączność i sygnały”, „Załączniki”, a dla 0 — „Nagłówek dnia”.</summary>
        public static string SectionName(int section, bool english)
        {
            if (section < 1 || section > 6) return english ? "Day header" : "Nagłówek dnia";
            var s = (OpordSection)section;
            return s == OpordSection.Annexes ? OpordScreenSpec.Title(s, english) : OpordScreenSpec.Number(s) + ". " + OpordScreenSpec.Title(s, english);
        }

        /// <summary>„FRAGO nr 2 · 14.02.2027 13:20”.</summary>
        public static string Title(OpordFragoModel frago, bool english)
        {
            string when = TimeText(frago.IssuedAt);
            return "FRAGO " + (english ? "no. " : "nr ") + frago.Number.ToString(CultureInfo.InvariantCulture) + (when.Length > 0 ? " · " + when : "");
        }

        /// <summary>Czas wydania jak w Builderze: „14.02.2027 13:20” (czas strefy, w której FRAGO wydano). Pusty, gdy nie da się odczytać.</summary>
        public static string TimeText(string? issuedAt) =>
            DateTimeOffset.TryParse((issuedAt ?? "").Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset when)
                ? when.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)
                : "";

        /// <summary>Ramka FRAGO na górze wydruku A4: numer, czas, zdanie organizatora i tabela zmian. Pusty tekst bez FRAGO.</summary>
        public static string Html(OpordFragoModel? frago, bool english)
        {
            if (frago == null || frago.Number <= 0) return "";
            static string E(string? s) => WebUtility.HtmlEncode(s ?? "").Replace("\n", "<br/>");
            string T(string pl, string en) => english ? en : pl;

            var html = new StringBuilder();
            html.AppendLine("<div class='frago-box'>");
            html.AppendLine("<div class='frago-title'>" + E(Title(frago, english)) + "</div>");
            if (!string.IsNullOrWhiteSpace(frago.Summary)) html.AppendLine("<div class='frago-summary'>" + E(frago.Summary) + "</div>");
            var changes = frago.Changes ?? new List<OpordFragoChange>();
            if (changes.Count > 0)
            {
                html.AppendLine("<table class='frago'><thead><tr><th>" + T("Dzień", "Day") + "</th><th>" + T("Punkt rozkazu", "Order item") +
                                "</th><th>" + T("Było", "Was") + "</th><th>" + T("Jest", "Now") + "</th></tr></thead><tbody>");
                foreach (var c in changes)
                {
                    string where = SectionName(c.Section, english) + " — " + Label(c.Item, english);
                    string cells = string.IsNullOrEmpty(c.Old) && string.IsNullOrEmpty(c.New)
                        ? "<td colspan='2'><i>" + T("zmieniona treść", "text changed") + "</i></td>"
                        : "<td>" + (string.IsNullOrEmpty(c.Old) ? "—" : E(c.Old)) + "</td><td><b>" + (string.IsNullOrEmpty(c.New) ? "—" : E(c.New)) + "</b></td>";
                    html.AppendLine("<tr><td>" + E(c.Day) + "</td><td>" + E(where) + "</td>" + cells + "</tr>");
                }
                html.AppendLine("</tbody></table>");
            }
            html.AppendLine("</div>");
            return html.ToString();
        }

        /// <summary>FRAGO w Markdownie Discorda: tytuł, zdanie organizatora i do 15 zmian. Pusty tekst bez FRAGO.</summary>
        public static string Discord(OpordFragoModel? frago, bool english)
        {
            if (frago == null || frago.Number <= 0) return "";
            var sb = new StringBuilder();
            sb.AppendLine("## ⚠️ " + Title(frago, english));
            if (!string.IsNullOrWhiteSpace(frago.Summary)) sb.AppendLine("> " + frago.Summary.Trim());
            var changes = frago.Changes ?? new List<OpordFragoChange>();
            foreach (var c in changes.Take(15))
            {
                string what = (c.Day ?? "") + " · " + Label(c.Item, english);
                sb.AppendLine(string.IsNullOrEmpty(c.Old) && string.IsNullOrEmpty(c.New)
                    ? "- " + what
                    : "- " + what + ": " + (string.IsNullOrEmpty(c.Old) ? "—" : c.Old) + " → " + (string.IsNullOrEmpty(c.New) ? "—" : c.New));
            }
            if (changes.Count > 15)
                sb.AppendLine("- … " + (english ? "and " + (changes.Count - 15).ToString(CultureInfo.InvariantCulture) + " more" : "i jeszcze " + (changes.Count - 15).ToString(CultureInfo.InvariantCulture)));
            return sb.ToString().TrimEnd();
        }
    }
}
