using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>Strona z karty generatora paczek, jak trafia do rozkazu: kolor, kanał Meshtastic, serwer TAK, SOS i kanały głosowe.</summary>
    internal sealed record OpordSideInfo(
        string Name,
        string ColorHex,
        string ChannelName,
        string Region,
        string Preset,
        string Server,
        string Phone,
        IReadOnlyList<OpordChannelRow> Channels);

    /// <summary>
    /// Rozkaz do wysłania (etap 1 modułu OPORD): wydruk A4 / PDF, Discord, opord.json i opord.html w paczce strony oraz
    /// rozkaz przez Wi-Fi powstają z tej samej kopii rozkazu z ekranu. Kopia ma uzupełnione pola, które czyta telefon:
    /// kanały z tabeli łączności dnia, zdanie zadania głównego, rejon z obszaru AO, nazwę wydarzenia — i puste dawne pola
    /// ogólne rozkazu, z których telefon brał wzory, gdy pole dnia było puste. Wcześniej część tych pól była uzupełniana
    /// tylko dla dnia otwartego na ekranie, a część nigdy (telefon pokazywał przykładowe częstotliwości PMR).
    /// </summary>
    internal static class OpordExport
    {
        private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

        // ------------------------------------------------------------------ kopia do wysłania

        public static OpordParagraphModel Prepare(Window? win, string sideName)
        {
            string side = string.IsNullOrWhiteSpace(sideName) ? "BLUFOR" : sideName.Trim();
            var source = OpordBuilderManager.GetOrCreateModel(side);
            var model = JsonSerializer.Deserialize<OpordParagraphModel>(JsonSerializer.Serialize(source)) ?? new OpordParagraphModel();
            BlankGeneralFields(model);
            model.TargetFaction = side;
            model.EventName = TacticalConfigPanel.GetEventNameFromWindow(win);
            OpordBuilderManager.EnsureDefaultCollectionsInitialized(model);

            bool english = BuilderShell.IsEnglish;
            var info = Side(side);
            bool hasAo = TacticalMapGeneratorView.TryGetAoForOrder(out double aoLat, out double aoLon, out string aoMgrs);
            foreach (var day in model.Days)
            {
                var rows = EffectiveChannels(day, info);
                (day.PrimaryRadioFreq, day.PrimaryChannel) = Fields(rows, 0);
                (day.BackupRadioFreq, day.AlternateChannel) = Fields(rows, 1);
                (day.HqRadioFreq, day.HqChannel) = Fields(rows, 2);
                day.SyncedCommsMatrixSummary = OpordScreenSpec.MeshSummary(info.ChannelName, info.Region, info.Preset, info.Server, info.Phone, english);
                day.CustomChannelsTableText = day.IncludeCustomChannelsTable
                    ? OpordScreenSpec.ChannelsTableText(rows.Select(r => (r.RoleName, r.BandType, r.FreqMhz, r.ToneOrCode)))
                    : "";

                if (string.IsNullOrWhiteSpace(day.LocationName) && hasAo)
                {
                    day.LocationName = OpordScreenSpec.AoLocationName(aoMgrs, english);
                    day.LocationLat = aoLat.ToString("0.0000", CultureInfo.InvariantCulture);
                    day.LocationLon = aoLon.ToString("0.0000", CultureInfo.InvariantCulture);
                }
                if (!day.IncludeAnnex3Map)
                {
                    day.Annex3MapNotes = "";
                    day.Annex3MapTitle = "";
                }
                if (OpordSamples.IsEmptyLink(day.GameRulesLink)) day.GameRulesLink = "";

                // Dawne pola wiersza składu: telefon czyta „Callsign” przed „OperatorOrTeam”, a było w nim zawsze „ALFA-1”.
                foreach (var person in day.SquadRoster)
                {
                    person.Callsign = person.OperatorOrTeam;
                    person.GearAndTasks = person.WeaponAndGear;
                }
            }

            // Elementy wyłączone ptaszkiem: puste pola we wszystkich dniach kopii — znikają z wydruku, Discorda, paczki i FRAGO.
            OpordElements.ApplyHidden(model);

            // Bez zaznaczonych dni wydruk pokazuje dzień otwarty na ekranie — telefon dostaje ten sam dzień.
            if (!model.Days.Any(d => d.IncludeInExport) && model.Days.Count > 0)
                model.Days[Math.Clamp(model.ActiveDayIndex, 0, model.Days.Count - 1)].IncludeInExport = true;
            return model;
        }

        /// <summary>opord.json (paczka, Wi-Fi): pola rozkazu jak w Builderze, PascalCase (Opord.kt w telefonie).</summary>
        public static string Json(OpordParagraphModel prepared) => JsonSerializer.Serialize(prepared, Indented);

        /// <summary>Skrót rozkazu w config.json paczki (OpordSummary) — z pierwszego dnia w rozkazie, nie z dawnych pól ogólnych.</summary>
        public static JsonObject Summary(OpordParagraphModel prepared)
        {
            var d = OpordBuilderManager.GetSelectedDaysForExport(prepared).FirstOrDefault() ?? new OpordDayPlanModel();
            return new JsonObject
            {
                ["operationNumber"] = d.OperationNumber,
                ["operationDate"] = d.DateIso,
                ["locationName"] = d.LocationName,
                ["locationLat"] = d.LocationLat,
                ["locationLon"] = d.LocationLon,
                ["missionStatement"] = d.MissionFullStatement,
                ["weatherCondition"] = d.MetocCondition,
                ["temperature"] = d.MetocTemperature,
                ["wind"] = d.MetocWind,
                ["sunTimes"] = d.MetocSunTimes,
                ["moonPhase"] = d.MetocMoonPhase,
                ["sarnegKey"] = d.SarnegKeyWord10,
                ["challengePassword"] = d.ChallengeAndPassword
            };
        }

        public static OpordSideInfo Side(string sideName)
        {
            string name = (sideName ?? "").Trim();
            var fac = TacticalConfigPanel.GetInternalFactionsList()
                .FirstOrDefault(f => string.Equals((f?.Name ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (fac == null) return new OpordSideInfo(name, "#2684FF", "", "", "", "", "", Array.Empty<OpordChannelRow>());
            var channels = (fac.VoiceChannels ?? new List<VoiceChannelModel>())
                .Select(v => new OpordChannelRow
                {
                    RoleName = (v.RoleName ?? "").Trim(),
                    BandType = (v.BandType ?? "").Trim(),
                    FreqMhz = (v.FreqMhz ?? "").Trim(),
                    ToneOrCode = (v.ToneOrCode ?? "").Trim()
                })
                .Where(HasContent)
                .ToList();
            return new OpordSideInfo(
                name,
                string.IsNullOrWhiteSpace(fac.ColorHex) ? "#2684FF" : fac.ColorHex.Trim(),
                ChannelNameSpec.Effective(string.IsNullOrWhiteSpace(fac.ChannelName) ? fac.Name : fac.ChannelName),
                (fac.LoraRegion ?? "").Trim(),
                (fac.LoraModemPreset ?? "").Trim(),
                (fac.OtsHost ?? "").Trim(),
                (fac.EmergencyPhone ?? "").Trim(),
                channels);
        }

        /// <summary>Kanały dnia: własna tabela dnia („Własne kanały w tym rozkazie”) albo kanały z karty strony.</summary>
        public static List<OpordChannelRow> EffectiveChannels(OpordDayPlanModel day, OpordSideInfo info)
        {
            var rows = day.IncludeCustomChannelsTable ? (day.CustomChannels ?? new List<OpordChannelRow>()) : info.Channels.ToList();
            return rows.Where(HasContent).ToList();
        }

        private static bool HasContent(OpordChannelRow r) =>
            !string.IsNullOrWhiteSpace(r.RoleName) || !string.IsNullOrWhiteSpace(r.FreqMhz) ||
            !string.IsNullOrWhiteSpace(r.BandType) || !string.IsNullOrWhiteSpace(r.ToneOrCode);

        private static (string Frequency, string Channel) Fields(List<OpordChannelRow> rows, int index) =>
            index < rows.Count
                ? OpordScreenSpec.ChannelFields(rows[index].RoleName, rows[index].BandType, rows[index].FreqMhz, rows[index].ToneOrCode)
                : ("", "");

        /// <summary>Dawne pola ogólne rozkazu (sprzed dni) — puste, żeby telefon nie brał z nich wzorów za brakujące pola dnia.</summary>
        private static void BlankGeneralFields(OpordParagraphModel model)
        {
            foreach (var prop in typeof(OpordParagraphModel).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanWrite) continue;
                if (prop.Name is nameof(OpordParagraphModel.EventName) or nameof(OpordParagraphModel.TargetFaction)
                    or nameof(OpordParagraphModel.Days) or nameof(OpordParagraphModel.ActiveDayIndex)
                    or nameof(OpordParagraphModel.HiddenItems))
                    continue;
                if (prop.PropertyType == typeof(string)) prop.SetValue(model, "");
                else if (prop.PropertyType == typeof(bool)) prop.SetValue(model, false);
                else if (typeof(System.Collections.IList).IsAssignableFrom(prop.PropertyType) && !prop.PropertyType.IsArray)
                    prop.SetValue(model, Activator.CreateInstance(prop.PropertyType));
            }
        }

        // ------------------------------------------------------------------ wydruk A4 / PDF

        /// <summary>Wydruk A4 (HTML z przyciskiem „Drukuj / zapisz jako PDF”) — te same sekcje i litery co na ekranie.</summary>
        public static string Html(string sideName, OpordParagraphModel prepared)
        {
            var days = OpordBuilderManager.GetSelectedDaysForExport(prepared);
            var info = Side(sideName);
            bool en = BuilderShell.IsEnglish;
            string eventName = string.IsNullOrWhiteSpace(prepared.EventName) ? "OPERACJA" : prepared.EventName;
            string color = SafeColor(info.ColorHex);

            static string E(string? s) => WebUtility.HtmlEncode(s ?? "").Replace("\r\n", "\n").Replace("\n", "<br/>");
            string T(string pl, string english) => en ? english : pl;
            // Elementy wyłączone ptaszkiem: pola są już puste (Prepare), a tu znikają też nagłówki i stałe ramki.
            var hidden = OpordElements.Hidden(prepared);
            bool Off(string key) => hidden.Contains(key);

            var html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html><html lang='" + (en ? "en" : "pl") + "'><head><meta charset='utf-8'/>");
            html.AppendLine("<title>OPORD " + E(eventName) + " (" + E(info.Name) + ")</title>");
            html.AppendLine("<style>");
            html.AppendLine("@page { size: A4 portrait; margin: 10mm; }");
            html.AppendLine("body { font-family: 'Segoe UI', Arial, sans-serif; color: #111; background: #fff; margin: 0; padding: 14px; font-size: 11.5px; line-height: 1.4; }");
            html.AppendLine(".header-box { border: 2px solid #111; padding: 10px 14px; margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center; gap: 12px; }");
            html.AppendLine(".faction-badge { background: " + color + "; color: #fff; font-weight: bold; padding: 6px 14px; border-radius: 4px; font-size: 15px; text-align: center; }");
            html.AppendLine("h1 { margin: 0 0 4px 0; font-size: 17px; text-transform: uppercase; }");
            html.AppendLine("h2 { background: #102229; color: #fff; padding: 5px 10px; font-size: 12.5px; margin: 12px 0 6px 0; text-transform: uppercase; }");
            html.AppendLine("h3 { font-size: 12px; margin: 10px 0 4px 0; }");
            html.AppendLine(".sub-p { margin: 4px 0 6px 8px; }");
            html.AppendLine(".mission-box { border: 2px solid " + color + "; background: #f0f7ff; padding: 8px 12px; font-weight: bold; font-size: 12.5px; margin: 6px 0; }");
            html.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 5px; margin-bottom: 8px; font-size: 11px; }");
            html.AppendLine("th, td { border: 1px solid #333; padding: 4px 6px; text-align: left; vertical-align: top; }");
            html.AppendLine("th { background: #e6ecef; }");
            html.AppendLine(".sarneg th, .sarneg td { text-align: center; width: 10%; }");
            html.AppendLine(".day-page-break { page-break-before: always; margin-top: 24px; border-top: 3px dashed #666; padding-top: 16px; }");
            html.AppendLine(".annex-map { page-break-before: always; }");
            html.AppendLine(".no-print { margin-bottom: 12px; text-align: right; }");
            html.AppendLine(".btn-print { background: #102229; color: #1FE0C5; border: 2px solid #1FE0C5; padding: 8px 16px; font-weight: bold; cursor: pointer; border-radius: 6px; }");
            html.AppendLine(".frago-box { border: 2px solid #b26a00; background: #fff8e1; padding: 8px 12px; margin-bottom: 12px; }");
            html.AppendLine(".frago-title { font-weight: bold; font-size: 15px; color: #8a4b00; text-transform: uppercase; }");
            html.AppendLine(".frago-summary { font-weight: bold; margin: 4px 0 2px 0; }");
            html.AppendLine("table.frago th { background: #ffe9b3; }");
            html.AppendLine("@media print { .no-print { display: none; } .day-page-break { border-top: none; margin-top: 0; padding-top: 0; } }");
            html.AppendLine("</style></head><body>");
            html.AppendLine("<div class='no-print'><button class='btn-print' onclick='window.print()'>" + T("🖨️ Drukuj / zapisz jako PDF (A4)", "🖨️ Print / save as PDF (A4)") + "</button></div>");
            // FRAGO (paczka 2.2): numer, czas, zdanie organizatora i tabela zmian nad pierwszym dniem, także na wydruku.
            html.Append(OpordFrago.Html(prepared.Frago, en));

            for (int index = 0; index < days.Count; index++)
            {
                var d = days[index];
                if (index > 0) html.AppendLine("<div class='day-page-break'></div>");

                string bannerColor = d.IsSecretClassification ? "#b71c1c" : "#111";
                string bannerBorder = d.IsSecretClassification ? "#d32f2f" : "#111";
                string bannerBg = d.IsSecretClassification ? "#ffebee" : "#f4f6f8";
                string bannerStyle = "text-align:center;font-weight:bold;font-size:12px;letter-spacing:1.2px;border-top:2px solid " + bannerBorder +
                                     ";border-bottom:2px solid " + bannerBorder + ";color:" + bannerColor + ";padding:4px;margin-bottom:10px;background:" + bannerBg + ";";
                string date = OpordScreenSpec.DateInputText(d.DateIso);

                html.AppendLine("<div style='" + bannerStyle + "'>" + E(Joined(" — ", d.Classification, (d.DayTitle ?? "").ToUpperInvariant())) +
                                (date.Length == 0 ? "" : " (" + E(date) + ")") + "</div>");
                html.AppendLine("<div class='header-box'><div>");
                html.AppendLine("<h1>OPORD " + E(eventName) + (string.IsNullOrWhiteSpace(d.OperationNumber) ? "" : " — " + E(d.OperationNumber)) + "</h1>");
                html.AppendLine("<div><b>" + E(d.DayTitle) + "</b> · " + E(OpordScreenSpec.LongDate(d.DateIso, en)) + "</div>");
                var meta = new List<string>();
                if (!string.IsNullOrWhiteSpace(d.IssuingHq)) meta.Add("<b>" + T("Sztab:", "HQ:") + "</b> " + E(d.IssuingHq));
                if (!string.IsNullOrWhiteSpace(d.DtgIssued)) meta.Add("<b>DTG:</b> " + E(d.DtgIssued));
                if (meta.Count > 0) html.AppendLine("<div>" + string.Join(" &nbsp;|&nbsp; ", meta) + "</div>");
                if (!string.IsNullOrWhiteSpace(d.LocationName))
                {
                    string coords = !string.IsNullOrWhiteSpace(d.LocationLat) && !string.IsNullOrWhiteSpace(d.LocationLon)
                        ? " (" + E(d.LocationLat) + "°N, " + E(d.LocationLon) + "°E)" : "";
                    html.AppendLine("<div><b>" + T("Rejon:", "Area:") + "</b> " + E(d.LocationName) + coords + "</div>");
                }
                if (!string.IsNullOrWhiteSpace(d.MapReferences)) html.AppendLine("<div><b>" + T("Mapy:", "Maps:") + "</b> " + E(d.MapReferences) + "</div>");
                html.AppendLine("</div><div class='faction-badge'>" + E(info.Name) + "<br/><span style='font-size:11px;'>" + E(d.DayTitle) + "</span></div></div>");

                var weather = MetocLines(d, en);
                bool weatherOn = !Off(OpordElements.Weather);
                bool scheduleOn = !Off(OpordElements.Schedule);
                if (weatherOn && scheduleOn)
                {
                    if (weather.Count > 0 || !string.IsNullOrWhiteSpace(d.DaySpecificTasks))
                    {
                        html.AppendLine("<table><thead><tr><th style='width:45%'>" + T("Pogoda i światło", "Weather and light") + "</th><th>" + T("Harmonogram dnia", "Day schedule") + "</th></tr></thead><tbody>");
                        html.AppendLine("<tr><td>" + (weather.Count == 0 ? "—" : string.Join("<br/>", weather.Select(w => E(w)))) + "</td><td>" + (string.IsNullOrWhiteSpace(d.DaySpecificTasks) ? "—" : E(d.DaySpecificTasks)) + "</td></tr>");
                        html.AppendLine("</tbody></table>");
                    }
                }
                else if (weatherOn && weather.Count > 0)
                {
                    html.AppendLine("<table><thead><tr><th>" + T("Pogoda i światło", "Weather and light") + "</th></tr></thead><tbody>");
                    html.AppendLine("<tr><td>" + string.Join("<br/>", weather.Select(w => E(w))) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }
                else if (scheduleOn && !string.IsNullOrWhiteSpace(d.DaySpecificTasks))
                {
                    html.AppendLine("<table><thead><tr><th>" + T("Harmonogram dnia", "Day schedule") + "</th></tr></thead><tbody>");
                    html.AppendLine("<tr><td>" + E(d.DaySpecificTasks) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }

                // 1. Sytuacja
                Section(html, OpordSection.Situation, en, new[]
                {
                    (T("A. Obszar zainteresowania", "A. Area of interest"), d.AreaOfInterestPoiDesc),
                    (T("B. Teren i pogoda", "B. Terrain and weather"), d.TerrainAndWeather),
                    (T("C. Siły przeciwnika", "C. Enemy forces"), d.EnemyForces),
                    (T("D. Siły własne", "D. Friendly forces"), d.FriendlyForces)
                });

                // 2. Misja (bez zadania głównego w rozkazie — rozdział tylko z treścią A albo C)
                bool missionOn = !Off(OpordElements.MainTask);
                if (missionOn || !string.IsNullOrWhiteSpace(d.MissionLoreDesc) || !string.IsNullOrWhiteSpace(d.AdditionalTasksSummary))
                {
                    html.AppendLine("<h2>" + E(OpordScreenSpec.Heading(OpordSection.Mission, en)) + "</h2>");
                    Item(html, T("A. Opis fabularny", "A. Story"), d.MissionLoreDesc);
                    if (missionOn)
                        html.AppendLine("<div class='mission-box'>" + T("B. Zadanie główne: ", "B. Main task: ") +
                                        (string.IsNullOrWhiteSpace(d.MissionFullStatement) ? "—" : E(d.MissionFullStatement)) + "</div>");
                    Item(html, T("C. Zadania dodatkowe", "C. Additional tasks"), d.AdditionalTasksSummary);
                }

                // 3. Wykonanie
                if (!OpordElements.AllHidden(hidden, OpordSection.Execution))
                    html.AppendLine("<h2>" + E(OpordScreenSpec.Heading(OpordSection.Execution, en)) + "</h2>");
                Item(html, T("A. Zamiar dowódcy", "A. Commander's intent"), d.CommandersIntent);
                Item(html, T("B. Koncepcja działania", "B. Concept of operations"), d.ConceptOfOperations);
                Item(html, T("C. Zadania pododdziałów", "C. Tasks to sub-units"), d.TasksToSubordinateUnits);
                Item(html, T("D. Koordynacja i ROE", "D. Coordination and ROE"), d.CoordinatingAndRoe);
                Item(html, T("E. Łańcuch dowodzenia", "E. Chain of command"), d.SuccessionOfCommand);
                var roster = d.EnableSquadRosterTable ? (d.SquadRoster ?? new List<OpordRosterRow>()).Where(r =>
                    !string.IsNullOrWhiteSpace(r.OperatorOrTeam) || !string.IsNullOrWhiteSpace(r.PrimaryRole) ||
                    !string.IsNullOrWhiteSpace(r.SecondaryRole) || !string.IsNullOrWhiteSpace(r.WeaponAndGear)).ToList() : new List<OpordRosterRow>();
                if (roster.Count > 0)
                {
                    html.AppendLine("<h3>" + T("F. Skład oddziału", "F. Squad roster") + "</h3>");
                    html.AppendLine("<table><thead><tr><th>" + T("Operator / zespół", "Operator / team") + "</th><th>" + T("Rola 1", "Role 1") + "</th><th>" + T("Rola 2", "Role 2") + "</th><th>" + T("Broń i sprzęt", "Weapon and gear") + "</th></tr></thead><tbody>");
                    foreach (var r in roster)
                        html.AppendLine("<tr><td><b>" + E(r.OperatorOrTeam) + "</b></td><td>" + E(r.PrimaryRole) + "</td><td>" + E(r.SecondaryRole) + "</td><td>" + E(r.WeaponAndGear) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }

                // 4. Łączność i sygnały (kanały poza rozkazem — bez kanałów z karty strony)
                if (!OpordElements.AllHidden(hidden, OpordSection.Signals))
                    html.AppendLine("<h2>" + E(OpordScreenSpec.Heading(OpordSection.Signals, en)) + "</h2>");
                if (!Off(OpordElements.Channels))
                {
                    html.AppendLine("<h3>" + T("A. Kanały łączności", "A. Radio channels") + "</h3>");
                    html.AppendLine("<div class='sub-p'>" + E(d.SyncedCommsMatrixSummary) + "</div>");
                }
                var channels = Off(OpordElements.Channels) ? new List<OpordChannelRow>() : EffectiveChannels(d, info);
                if (channels.Count > 0)
                {
                    html.AppendLine("<table><thead><tr><th>" + T("Rola kanału", "Channel role") + "</th><th>" + T("Pasmo", "Band") + "</th><th>" + T("Częstotliwość / kanał", "Frequency / channel") + "</th><th>" + T("Ton / kod", "Tone / code") + "</th></tr></thead><tbody>");
                    foreach (var c in channels)
                        html.AppendLine("<tr><td><b>" + E(c.RoleName) + "</b></td><td>" + E(c.BandType) + "</td><td><b>" + E(c.FreqMhz) + "</b></td><td>" + E(c.ToneOrCode) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }
                Item(html, T("B. Kryptonimy obiektów", "B. Code names"), d.TargetCodeNames);
                var codewords = (d.CodewordsTable ?? new List<OpordCodewordRow>()).Where(c =>
                    !string.IsNullOrWhiteSpace(c.CodeWord) || !string.IsNullOrWhiteSpace(c.DuressWord)).ToList();
                if (codewords.Count > 0)
                {
                    html.AppendLine("<h3>" + T("C. Słowa kodowe", "C. Codewords") + "</h3>");
                    html.AppendLine("<table><thead><tr><th>" + T("Słowo kodowe", "Codeword") + "</th><th>" + T("Litera", "Letter") + "</th><th>" + T("Cyfra", "Digit") + "</th><th>" + T("Słowo alarmowe", "Duress word") + "</th></tr></thead><tbody>");
                    foreach (var c in codewords)
                        html.AppendLine("<tr><td><b>" + E(c.CodeWord) + "</b></td><td>" + E(c.CodeLetter) + "</td><td>" + E(c.CodeDigit) + "</td><td>" + E(c.DuressWord) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }
                var sarneg = OpordScreenSpec.Sarneg(d.SarnegKeyWord10, en);
                if (!string.IsNullOrWhiteSpace(d.SarnegKeyWord10))
                {
                    html.AppendLine("<h3>" + T("D. Klucz SARNEG", "D. SARNEG key") + (sarneg.Valid ? "" : " — " + E(sarneg.Text)) + "</h3>");
                    html.Append("<table class='sarneg'><tr>");
                    foreach (char letter in sarneg.Letters) html.Append("<th>").Append(E(letter.ToString())).Append("</th>");
                    html.Append("</tr><tr>");
                    for (int i = 0; i < 10; i++) html.Append("<td>").Append(i).Append("</td>");
                    html.AppendLine("</tr></table>");
                }
                Item(html, T("E. Hasła rozpoznawcze", "E. Challenge and password"), d.ChallengeAndPassword);
                Item(html, T("F. Leczenie i respawn", "F. Medical and respawn"), d.MedevacRules);

                // 5. Logistyka
                Section(html, OpordSection.Logistics, en, new[]
                {
                    (T("A. Zaopatrzenie i styl wyposażenia", "A. Supply and loadout"), d.RespawnAndSupply),
                    (T("B. Szpejlista", "B. Gear checklist"), d.SquadGearChecklist),
                    (T("C. Wyposażenie specjalne", "C. Special equipment"), d.SpecialEquipment),
                    (T("D. Dojazd i parking", "D. Travel and parking"), d.TravelAndParking),
                    (T("E. Regulamin gry", "E. Game rules"), d.GameRulesLink)
                });

                // Załączniki
                var roles = d.EnableRolesAnnex ? (d.CustomRolesAnnex ?? new List<OpordRoleDefinitionRow>()).Where(r => !string.IsNullOrWhiteSpace(r.RoleName)).ToList() : new List<OpordRoleDefinitionRow>();
                if (roles.Count > 0)
                {
                    html.AppendLine("<h2>" + T("Załącznik 1. Role drużynowe", "Annex 1. Squad roles") + "</h2>");
                    html.AppendLine("<table><thead><tr><th style='width:24%'>" + T("Rola", "Role") + "</th><th>" + T("Obowiązki", "Duties") + "</th><th style='width:15%'>" + T("Zajęcie", "Duty mode") + "</th></tr></thead><tbody>");
                    foreach (var r in roles)
                        html.AppendLine("<tr><td><b>" + E(r.RoleName) + "</b></td><td>" + E(r.Description) + "</td><td>" + E(r.DutyMode) + "</td></tr>");
                    html.AppendLine("</tbody></table>");
                }
                if (!string.IsNullOrWhiteSpace(d.Annex2TasksAnalysis))
                {
                    html.AppendLine("<h2>" + T("Załącznik 2. Opracowanie zadań", "Annex 2. Tasks breakdown") + "</h2>");
                    html.AppendLine("<div class='sub-p'>" + E(d.Annex2TasksAnalysis) + "</div>");
                }
                if (d.IncludeAnnex3Map)
                {
                    html.AppendLine("<div class='annex-map'><h2>" + T("Załącznik 3. Mapa", "Annex 3. Map") + "</h2>");
                    if (!string.IsNullOrWhiteSpace(d.Annex3MapTitle)) html.AppendLine("<div class='sub-p'><b>" + E(d.Annex3MapTitle) + "</b></div>");
                    if (OpordProjectStore.TryGetImage(d.Annex3MapImageId, out string mime, out string base64))
                        html.AppendLine("<div style='text-align:center;margin:10px 0;'><img src='data:" + E(mime) + ";base64," + base64 + "' style='max-width:100%;max-height:230mm;height:auto;border:2px solid #111;border-radius:4px;'/></div>");
                    if (!string.IsNullOrWhiteSpace(d.Annex3MapNotes)) html.AppendLine("<div class='sub-p'>" + E(d.Annex3MapNotes) + "</div>");
                    html.AppendLine("</div>");
                }

                html.AppendLine("<div style='" + bannerStyle + "margin-top:12px;'>" + E(Joined(" — ", d.Classification, d.DayTitle, "Field TAK Hub")) + "</div>");
            }

            html.AppendLine("</body></html>");
            return html.ToString();
        }

        private static void Section(StringBuilder html, OpordSection section, bool en, (string Label, string Text)[] items)
        {
            if (items.All(i => string.IsNullOrWhiteSpace(i.Text))) return;
            html.AppendLine("<h2>" + WebUtility.HtmlEncode(OpordScreenSpec.Heading(section, en)) + "</h2>");
            foreach (var (label, text) in items) Item(html, label, text);
        }

        private static void Item(StringBuilder html, string label, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string body = WebUtility.HtmlEncode(text).Replace("\r\n", "\n").Replace("\n", "<br/>");
            html.AppendLine("<div class='sub-p'><b>" + WebUtility.HtmlEncode(label) + ":</b><br/>" + body + "</div>");
        }

        /// <summary>Niepuste części rozdzielone separatorem („KLAUZULA — DZIEŃ 1”; bez klauzuli — samo „DZIEŃ 1”).</summary>
        private static string Joined(string separator, params string?[] parts) =>
            string.Join(separator, parts.Select(p => (p ?? "").Trim()).Where(p => p.Length > 0));

        private static List<string> MetocLines(OpordDayPlanModel d, bool en)
        {
            var lines = new List<string>();
            void Add(string label, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value)) lines.Add(label + ": " + value.Trim());
            }
            Add(en ? "Conditions" : "Warunki", d.MetocCondition);
            Add(en ? "Temperature" : "Temperatura", d.MetocTemperature);
            Add(en ? "Wind" : "Wiatr", d.MetocWind);
            Add(en ? "Humidity" : "Wilgotność", d.MetocHumidityPrecip);
            Add(en ? "Sun" : "Słońce", d.MetocSunTimes);
            Add(en ? "Moon" : "Księżyc", d.MetocMoonPhase);
            if (lines.Count > 0 && !string.IsNullOrWhiteSpace(d.MetocSource)) lines.Add(d.MetocSource.Trim());
            return lines;
        }

        private static string SafeColor(string hex)
        {
            string h = (hex ?? "").Trim();
            return h.Length == 7 && h[0] == '#' && h.Skip(1).All(Uri.IsHexDigit) ? h : "#2684FF";
        }

        // ------------------------------------------------------------------ Discord

        /// <summary>Rozkaz w Markdownie Discorda — te same sekcje co wydruk, bez pustych pól.</summary>
        public static string Discord(string sideName, OpordParagraphModel prepared)
        {
            var days = OpordBuilderManager.GetSelectedDaysForExport(prepared);
            var info = Side(sideName);
            bool en = BuilderShell.IsEnglish;
            string T(string pl, string english) => en ? english : pl;
            var sb = new StringBuilder();
            var hidden = OpordElements.Hidden(prepared);
            bool Off(string key) => hidden.Contains(key);
            string frago = OpordFrago.Discord(prepared.Frago, en);
            if (frago.Length > 0) sb.AppendLine(frago).AppendLine();

            void Line(string label, string? text)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                string value = text.Replace("\r\n", "\n").Trim();
                sb.AppendLine(value.Contains('\n') ? "- **" + label + ":**\n" + value : "- **" + label + ":** " + value);
            }

            for (int index = 0; index < days.Count; index++)
            {
                var d = days[index];
                if (index > 0) sb.AppendLine().AppendLine("========================================").AppendLine();

                sb.AppendLine("# 📋 " + (string.IsNullOrWhiteSpace(d.OperationNumber) ? "OPORD" : d.OperationNumber) + " — " + prepared.EventName +
                              " [" + info.Name + " — " + d.DayTitle + " (" + OpordScreenSpec.DateInputText(d.DateIso) + ")]");
                var tags = new List<string>();
                if (!string.IsNullOrWhiteSpace(d.Classification)) tags.Add("`" + d.Classification + "`");
                if (!string.IsNullOrWhiteSpace(d.DtgIssued)) tags.Add("**DTG:** `" + d.DtgIssued + "`");
                if (!string.IsNullOrWhiteSpace(d.IssuingHq)) tags.Add("**" + T("Sztab", "HQ") + ":** `" + d.IssuingHq + "`");
                if (tags.Count > 0) sb.AppendLine(string.Join(" | ", tags));
                Line(T("Rejon", "Area"), d.LocationName);
                Line(T("Mapy", "Maps"), d.MapReferences);
                Line(T("Harmonogram dnia", "Day schedule"), d.DaySpecificTasks);
                var weather = MetocLines(d, en);
                if (weather.Count > 0) sb.AppendLine("- **" + T("Pogoda i światło", "Weather and light") + ":** " + string.Join(" · ", weather));
                sb.AppendLine("---");

                // Rozdział bez żadnego elementu w rozkazie (wszystkie odznaczone) — bez nagłówka.
                if (!OpordElements.AllHidden(hidden, OpordElements.AreaOfInterest, OpordElements.Terrain, OpordElements.Enemy, OpordElements.Friendly))
                {
                    sb.AppendLine("## 1️⃣ " + OpordScreenSpec.Heading(OpordSection.Situation, en));
                    Line(T("A. Obszar zainteresowania", "A. Area of interest"), d.AreaOfInterestPoiDesc);
                    Line(T("B. Teren i pogoda", "B. Terrain and weather"), d.TerrainAndWeather);
                    Line(T("C. Siły przeciwnika", "C. Enemy forces"), d.EnemyForces);
                    Line(T("D. Siły własne", "D. Friendly forces"), d.FriendlyForces);
                    sb.AppendLine();
                }

                if (!OpordElements.AllHidden(hidden, OpordSection.Mission))
                {
                    sb.AppendLine("## 2️⃣ " + OpordScreenSpec.Heading(OpordSection.Mission, en));
                    Line(T("A. Opis fabularny", "A. Story"), d.MissionLoreDesc);
                    if (!string.IsNullOrWhiteSpace(d.MissionFullStatement))
                        sb.AppendLine("> 🎯 **" + T("B. Zadanie główne", "B. Main task") + ":** **" + d.MissionFullStatement + "**");
                    Line(T("C. Zadania dodatkowe", "C. Additional tasks"), d.AdditionalTasksSummary);
                    sb.AppendLine();
                }

                if (!OpordElements.AllHidden(hidden, OpordSection.Execution))
                    sb.AppendLine("## 3️⃣ " + OpordScreenSpec.Heading(OpordSection.Execution, en));
                Line(T("A. Zamiar dowódcy", "A. Commander's intent"), d.CommandersIntent);
                Line(T("B. Koncepcja działania", "B. Concept of operations"), d.ConceptOfOperations);
                Line(T("C. Zadania pododdziałów", "C. Tasks to sub-units"), d.TasksToSubordinateUnits);
                Line(T("D. Koordynacja i ROE", "D. Coordination and ROE"), d.CoordinatingAndRoe);
                Line(T("E. Łańcuch dowodzenia", "E. Chain of command"), d.SuccessionOfCommand);
                if (d.EnableSquadRosterTable && (d.SquadRoster?.Count ?? 0) > 0)
                {
                    sb.AppendLine("**" + T("F. Skład oddziału", "F. Squad roster") + ":**");
                    sb.AppendLine("```text");
                    foreach (var r in d.SquadRoster)
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-12} | {1,-24} | {2,-20} | {3}", r.OperatorOrTeam, r.PrimaryRole, r.SecondaryRole, r.WeaponAndGear));
                    sb.AppendLine("```");
                }
                sb.AppendLine();

                if (!OpordElements.AllHidden(hidden, OpordSection.Signals))
                    sb.AppendLine("## 4️⃣ " + OpordScreenSpec.Heading(OpordSection.Signals, en));
                if (!Off(OpordElements.Channels))
                    sb.AppendLine("**" + T("A. Kanały łączności", "A. Radio channels") + ":** " + d.SyncedCommsMatrixSummary);
                var channels = Off(OpordElements.Channels) ? new List<OpordChannelRow>() : EffectiveChannels(d, info);
                if (channels.Count > 0)
                {
                    sb.AppendLine("```text");
                    foreach (var c in channels)
                        sb.AppendLine(string.Join(" | ", new[] { c.RoleName, c.BandType, c.FreqMhz, c.ToneOrCode }.Where(x => !string.IsNullOrWhiteSpace(x))));
                    sb.AppendLine("```");
                }
                Line(T("B. Kryptonimy obiektów", "B. Code names"), d.TargetCodeNames);
                var codewords = (d.CodewordsTable ?? new List<OpordCodewordRow>()).Where(c => !string.IsNullOrWhiteSpace(c.CodeWord) || !string.IsNullOrWhiteSpace(c.DuressWord)).ToList();
                if (codewords.Count > 0)
                {
                    sb.AppendLine("**" + T("C. Słowa kodowe", "C. Codewords") + ":**");
                    foreach (var c in codewords)
                        sb.AppendLine("- " + string.Join(" · ", new[] { c.CodeWord, c.CodeLetter, c.CodeDigit, string.IsNullOrWhiteSpace(c.DuressWord) ? "" : T("alarm: ", "duress: ") + c.DuressWord }.Where(x => !string.IsNullOrWhiteSpace(x))));
                }
                if (!string.IsNullOrWhiteSpace(d.SarnegKeyWord10))
                {
                    var sarneg = OpordScreenSpec.Sarneg(d.SarnegKeyWord10, en);
                    sb.AppendLine("**" + T("D. Klucz SARNEG", "D. SARNEG key") + ":**");
                    sb.AppendLine("```text\n" + string.Join(" ", sarneg.Letters.Select(c => c.ToString())) + "\n" + string.Join(" ", Enumerable.Range(0, 10)) + "\n```");
                }
                Line(T("E. Hasła rozpoznawcze", "E. Challenge and password"), d.ChallengeAndPassword);
                Line(T("F. Leczenie i respawn", "F. Medical and respawn"), d.MedevacRules);
                sb.AppendLine();

                if (!OpordElements.AllHidden(hidden, OpordSection.Logistics))
                    sb.AppendLine("## 5️⃣ " + OpordScreenSpec.Heading(OpordSection.Logistics, en));
                Line(T("A. Zaopatrzenie i styl wyposażenia", "A. Supply and loadout"), d.RespawnAndSupply);
                Line(T("B. Szpejlista", "B. Gear checklist"), d.SquadGearChecklist);
                Line(T("C. Wyposażenie specjalne", "C. Special equipment"), d.SpecialEquipment);
                Line(T("D. Dojazd i parking", "D. Travel and parking"), d.TravelAndParking);
                Line(T("E. Regulamin gry", "E. Game rules"), d.GameRulesLink);

                if (d.EnableRolesAnnex && (d.CustomRolesAnnex?.Count ?? 0) > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("## 📎 " + T("Załącznik 1. Role drużynowe", "Annex 1. Squad roles"));
                    foreach (var r in d.CustomRolesAnnex.Where(role => !string.IsNullOrWhiteSpace(role.RoleName)))
                        sb.AppendLine("- **" + r.RoleName + "**" + (string.IsNullOrWhiteSpace(r.DutyMode) ? "" : " (`" + r.DutyMode + "`)") + ": " + r.Description);
                }
                if (!string.IsNullOrWhiteSpace(d.Annex2TasksAnalysis))
                {
                    sb.AppendLine();
                    sb.AppendLine("## 📎 " + T("Załącznik 2. Opracowanie zadań", "Annex 2. Tasks breakdown"));
                    sb.AppendLine(d.Annex2TasksAnalysis.Replace("\r\n", "\n").Trim());
                }
                if (d.IncludeAnnex3Map)
                {
                    sb.AppendLine();
                    sb.AppendLine("## 🗺️ " + T("Załącznik 3. Mapa", "Annex 3. Map"));
                    Line(T("Mapa", "Map"), d.Annex3MapTitle);
                    Line(T("Opis", "Notes"), d.Annex3MapNotes);
                }
            }
            return sb.ToString().TrimEnd();
        }
    }
}
