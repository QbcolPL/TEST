using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // ROZKAZY STRON: MODELE W PAMIĘCI, NOWE DNI I WZORY PL/EN
    //    Zapis do pliku projektu — OpordProjectStore, wydruk i Discord — OpordExport, Wi-Fi — OpordWifi, ekran — OpordView.
    // =========================================================================
    internal static partial class OpordBuilderManager
    {
        private static readonly Dictionary<string, OpordParagraphModel> ModelsByFaction = new Dictionary<string, OpordParagraphModel>(StringComparer.OrdinalIgnoreCase);
        private static string _activeOpordFaction = "BLUFOR";

        public static readonly (string RoleName, string Mode, string Description)[] DefaultMilsimRolesCatalog = new[]
        {
            ("Lider (Dowódca polowy)", "Full-time", "Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań."),
            ("Navi (Nawigator)", "Full-time", "Nadzoruje mapę, informacje o POI, wyznacza trasy, nadzoruje kierunek marszu."),
            ("RTO (Radiooperator)", "Full-time", "Odpowiada za kontakt ze sztabem, odbieranie rozkazów i podawanie kluczowych informacji, zna szyfrowanie."),
            ("Med (Medyk)", "Sytuacyjne", "Odpowiada za sprawy medyczne: leczenie, opatrunki, ilość dostępnych respów, karty ran itp."),
            ("Adiutant", "Sytuacyjne", "Szczegółowo analizuje treść zadań oraz dodatkowych informacji, spisuje kluczowe dane i punkty, przekazuje dowódcy."),
            ("LARP (Aktor)", "Sytuacyjne", "Osoba do larpowania, kontaktu z NPC oraz innymi osobami larpującymi, znająca fabułę gry."),
            ("Foto (Fotograf)", "Sytuacyjne", "Osoba odpowiedzialna za dokumentowanie działań (np. zdjęcia celów, kodów), wypełnianie dokumentów dot. misji."),
            ("Tragarz", "Sytuacyjne", "Osoba odpowiedzialna za przedmioty wymagane do zadań: transport i przygotowanie przedmiotów fabularnych."),
            ("O-O (Organizator Obrony)", "Sytuacyjne", "Odpowiada za ustanawianie obrony w trakcie postoju: rozstawienie na sektory, wysunięcie czujki, obstawianie wzgórz."),
            ("Czujka", "Przechodnie", "Przewodzi podczas marszu, koryguje trasę, szuka przejścia, wypatruje zagrożenia z przodu.")
        };

        /// <summary>Strona, której rozkaz jest na ekranie.</summary>
        internal static string ActiveOpordFactionName
        {
            get => _activeOpordFaction;
            set => _activeOpordFaction = string.IsNullOrWhiteSpace(value) ? "BLUFOR" : value.Trim();
        }

        /// <summary>Ekran „Rozkaz OPORD” — jeden na okno. Pasek boczny i dawny wtryskiwacz modułów pytają o niego przy przełączaniu.</summary>
        public static Border CreateOrGetOpordOverlayView(Window win) => OpordView.GetOrCreate(win);

        internal static IReadOnlyCollection<OpordParagraphModel> AllModels => ModelsByFaction.Values;

        /// <summary>Rozkazy z pliku projektu albo z autozapisu sesji — zastępują wszystkie dotychczasowe.</summary>
        internal static void ReplaceModels(IEnumerable<OpordParagraphModel?>? models)
        {
            ModelsByFaction.Clear();
            foreach (var model in models ?? Enumerable.Empty<OpordParagraphModel?>())
            {
                if (model == null) continue;
                string key = (model.TargetFaction ?? "").Trim();
                if (key.Length == 0 || ModelsByFaction.ContainsKey(key)) continue;
                model.TargetFaction = key;
                EnsureDefaultCollectionsInitialized(model);
                ModelsByFaction[key] = model;
            }
        }

        internal static void ClearModels() => ModelsByFaction.Clear();

        /// <summary>
        /// Zmiana nazwy strony w karcie generatora paczek: rozkaz idzie za stroną (wcześniej strona po zmianie nazwy dostawała
        /// nowy, pusty rozkaz, a stary zostawał pod dawną nazwą). Wywołujący sprawdza, że żadna inna strona nie nosi nowej nazwy.
        /// </summary>
        internal static bool RenameModel(string? oldName, string? newName)
        {
            string from = (oldName ?? "").Trim();
            string to = (newName ?? "").Trim();
            if (from.Length == 0 || to.Length == 0 || string.Equals(from, to, StringComparison.Ordinal)) return false;
            if (!ModelsByFaction.TryGetValue(from, out var model)) return false;

            ModelsByFaction.Remove(from);
            ModelsByFaction.Remove(to);
            foreach (var day in model.Days ?? new List<OpordDayPlanModel>())
            {
                string who = (day.MissionWho ?? "").Trim();
                if (string.Equals(who, "Drużyna " + from, StringComparison.OrdinalIgnoreCase)) day.MissionWho = "Drużyna " + to;
                else if (string.Equals(who, "Squad " + from, StringComparison.OrdinalIgnoreCase)) day.MissionWho = "Squad " + to;
                day.MissionFullStatement = MissionSentence(day);
            }
            model.TargetFaction = to;
            ModelsByFaction[to] = model;
            if (string.Equals(_activeOpordFaction, from, StringComparison.OrdinalIgnoreCase)) _activeOpordFaction = to;
            return true;
        }

        internal static readonly (string Pl, string En)[] OpordBilingualPairs = new (string Pl, string En)[]
        {
            // Nazwy ról drużynowych i trybów pracy
            ("Lider (Dowódca polowy)", "Leader (Field Commander)"),
            ("Navi (Nawigator)", "Navi (Navigator)"),
            ("RTO (Radiooperator)", "RTO (Radio Operator)"),
            ("Med (Medyk)", "Med (Medic)"),
            ("Adiutant", "Adjutant"),
            ("LARP (Aktor)", "LARP (Roleplayer)"),
            ("Foto (Fotograf)", "Photo (Photographer)"),
            ("Tragarz", "Carrier (Mission Props)"),
            ("O-O (Organizator Obrony)", "D-O (Defense Organizer)"),
            ("Czujka", "Pointman (Scout)"),
            ("Szturmowiec", "Rifleman (Assault)"),
            ("Strzelec wyborowy (DMR)", "Designated Marksman (DMR)"),
            ("Snajper", "Sniper"),
            ("Wsparcie (KM)", "Support (LMG)"),
            ("Brak", "None"),
            ("Sytuacyjne", "Situational"),
            ("Przechodnie", "Rotational"),

            // Opisy ról w Załączniku 1
            ("Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań.", "Commands the squad during operations, makes key tactical decisions, responsible for mission accomplishment."),
            ("Nadzoruje mapę, informacje o POI, wyznacza trasy, nadzoruje kierunek marszu.", "Monitors the map and POI data, plots routes, and maintains marching azimuth."),
            ("Odpowiada za kontakt ze sztabem, odbieranie rozkazów i podawanie kluczowych informacji, zna szyfrowanie.", "Maintains comms with HQ, receives orders, relays key sitreps, handles SARNEG encryption."),
            ("Odpowiada za sprawy medyczne: leczenie, opatrunki, ilość dostępnych respów, karty ran itp.", "Handles squad medical procedures: bandages, respawn counters, and MEDEVAC rules."),
            ("Szczegółowo analizuje treść zadań oraz dodatkowych informacji, spisuje kluczowe dane i punkty, przekazuje dowódcy.", "Analyzes mission briefs and intel, logs key points and time windows, advises the squad leader."),
            ("Osoba do larpowania, kontaktu z NPC oraz innymi osobami larpującymi, znająca fabułę gry.", "Handles in-character roleplay, interacts with NPCs, and tracks game lore."),
            ("Osoba odpowiedzialna za dokumentowanie działań (np. zdjęcia celów, kodów), wypełnianie dokumentów dot. misji.", "Documents mission objectives (photos of targets/codes) and completes field paperwork."),
            ("Osoba odpowiedzialna za przedmioty wymagane do zadań: transport i przygotowanie przedmiotów fabularnych.", "Carries, secures, and prepares mission props and special equipment."),
            ("Odpowiada za ustanawianie obrony w trakcie postoju: rozstawienie na sektory, wysunięcie czujki, obstawianie wzgórz.", "Establishes 360° perimeter defense during halts, assigns sectors and outposts."),
            ("Przewodzi podczas marszu, koryguje trasę, szuka przejścia, wypatruje zagrożenia z przodu.", "Leads the formation on the move, picks safe terrain paths, and spots forward threats."),

            // Domyślny sprzęt w tabeli składu
            ("Karabinek szturmowy + ATAK", "Assault Rifle + ATAK"),
            ("Karabinek szturmowy + Garmin/ATAK", "Assault Rifle + Garmin/ATAK"),
            ("Karabinek szturmowy + Radio DualBand + LoRa", "Assault Rifle + DualBand Radio + LoRa"),
            ("DMR / Wsparcie + Pakiet Medyczny", "DMR / Support + Medic Kit"),
            ("Karabinek szturmowy + Radio", "Assault Rifle + Radio"),

            // Wzory treści nowego rozkazu
            ("JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD", "UNCLASSIFIED / JAWNE — MILSIM SQUAD OPORD"),
            ("TOC / SZTAB DRUŻYNY", "TOC / SQUAD HQ"),
            ("Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)", "1:5000 MGRS Tactical Map (Attached in .FTAK / .KMZ / .GPX)"),
            ("Brak pobranego raportu (kliknij przycisk METOC dla tego dnia)", "No METOC report fetched yet (click METOC button for this day)"),
            ("• 08:30 — Odprawa sztabowa i sprawdzenie łączności\n• 09:00 — Wejście w rejon działań\n• 14:00 — Rotacja i realizacja zadań głównych", "• 08:30 — HQ briefing and radio check\n• 09:00 — Infiltration into AO\n• 14:00 — Rotation and primary mission execution"),
            ("Punkty kluczowe (FOB, Respawn, OBJ ALPHA, LZ) zdefiniowane w załączonym pliku .KMZ (ATAK) oraz .GPX (Garmin/Suunto).", "Key waypoints (FOB, Respawn, OBJ ALPHA, LZ) defined in the attached .KMZ (ATAK) and .GPX (Garmin/Suunto) files."),
            ("Wielkość AO: ok. 2x2 km. Rodzaj: las mieszany, polany, zabudowania leśne. Ukształtowanie: pagórkowate ze skarpami.", "AO Size: approx. 2x2 km. Terrain: mixed forest, clearings, forest structures. Relief: hilly with ridges."),
            ("1. Skład, dyspozycja i siła: Pluton lekki przeciwnika podzielony na patrole 4-6 osobowe.\n2. Lokalizacje i możliwości: Posterunki na skrzyżowaniach dróg.\n3. Kursy działań wroga (COA): Obrona rejonu centralnego i zasadzki.", "1. Composition & strength: Enemy light platoon split into 4-6 man patrols.\n2. Locations & capabilities: Outposts at road intersections.\n3. Enemy COA: Defense of central sector and ambushes."),
            ("1. Misja i zamiar wyższego dowództwa (HQ): Opanowanie i kontrola sektora przed zmrokiem.\n2. Misja sąsiednich jednostek: Wsparcie na skrzydłach.", "1. Higher HQ mission & intent: Secure and control the sector before nightfall.\n2. Adjacent units mission: Flank support."),
            ("Opis fabularny (opcjonalnie): Działania rozpoznawczo-dywersyjne na zapleczu ugrupowania przeciwnika.", "Story / Lore (optional): Reconnaissance and sabotage operations behind enemy lines."),
            ("zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA", "will locate and secure sector codes and hold OBJ ALPHA"),
            ("w godzinach operacyjnych 09:00 - 17:00", "during operational hours 09:00 - 17:00"),
            ("w wyznaczonym obszarze AO (siatka MGRS)", "within the designated AO (MGRS grid)"),
            ("w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.", "in order to gain tactical score superiority and cut off enemy supply lines."),
            ("• Zadanie poboczne 1: Rozpoznanie stanowisk dowodzenia wroga (Foto).\n• Zadanie poboczne 2: Przejęcie pojemnika fabularnego (szczegóły w Załączniku 2).", "• Secondary Task 1: Photographic recon of enemy command posts (Photo).\n• Secondary Task 2: Secure mission container (details in Annex 2)."),
            ("Jedziemy działać zespołowo, przećwiczyć nawigację MGRS/ATAK i zrealizować 100% zadań głównych bez zbędnych strat.", "Operate as a cohesive squad, practice MGRS/ATAK navigation, and accomplish 100% of primary objectives with minimal casualties."),
            ("Priorytety i styl działania: Skryte przemieszczanie czujką z przodu. Unikamy niepotrzebnego kontaktu ogniowego podczas marszu do celu.", "Priorities & style of action: Stealth movement with pointman ahead. Avoid unnecessary firefights while moving to the objective."),
            ("• Sekcja Szturmowa: Wejście na obiekt i czyszczenie przedpola.\n• Wsparcie / DMR: Osłona skrzydeł.", "• Assault section: Enter the objective and clear the approach.\n• Support / DMR: Cover the flanks."),
            ("• Obowiązkowa ochrona wzroku przez cały czas trwania gry.\n• Weryfikacja pozycji sojuszników w ATAK.", "• Eye protection at all times during the game.\n• Check friendly positions in ATAK."),
            ("Dowódca (Lider)  ->  1. Zastępca (Navi / RTO)  ->  2. Zastępca (Dowódca sekcji)", "Squad Leader  ->  1st Deputy (Navi / RTO)  ->  2nd Deputy (Fireteam Leader)"),
            ("• OBJ ALPHA = 'ZAMEK'   |   • Punkt Zbiórki (RP) = 'KUŹNIA'   |   • FOB / Respawn = 'BAZA'", "• OBJ ALPHA = 'CASTLE'   |   • Rally Point (RP) = 'FORGE'   |   • FOB / Respawn = 'BASE'"),
            ("a) Werbalne (Wywołanie - Odpowiedź - Potwierdzenie): GROM - BŁYSK - TARCZA (Suma cyfr: 7)\nb) Niewerbalne (Wywołanie - Odzew): 2 błyski czerwonym światłem - 1 błysk + podniesienie lewej ręki", "a) Verbal (Challenge - Reply - Confirm): THUNDER - FLASH - SHIELD (Running number: 7)\nb) Non-verbal (Challenge - Reply): 2 red light flashes - 1 flash + raised left hand"),
            ("Pierwsze trafienie: opatrunek przez medyka lub członka drużyny (czas 2 min). Drugie trafienie: odejście na Respawn. W razie wypadku: przycisk 🚨 SOS MGRS w Field TAK Hub.", "First hit: bandage applied by medic or teammate (2 min). Second hit: bleed out to Respawn. Real emergency: use 🚨 SOS MGRS button in Field TAK Hub."),
            ("Styl wyposażenia: Na 12h w terenie (woda min. 2L, racja żywnościowa, zapasowe baterie do radia i powerbank do ATAK).", "Loadout style: 12h self-sustained field gear (min. 2L water, field ration, spare radio batteries, powerbank for ATAK)."),
            ("SZPEJLISTA: Okulary ochronne, czerwona szmatka (dead-rag), latarka czerwona, radio PMR/VHF, telefon z Field TAK Hub & ATAK-CIV, kompas.", "GEAR CHECKLIST: Eyepro, red dead-rag, red flashlight, PMR/VHF radio, phone with Field TAK Hub & ATAK-CIV, compass."),
            ("Wyposażenie specjalne: Rekwizyty misyjne ze sztabu, znaczniki chemiczne (lightstick), aparat/telefon dla Fotografa.", "Special equipment: HQ mission props, chemlights, camera/phone for Photographer."),
            ("1. Parking: Zgodnie z pinezką zbiórki w paczce .GPX / .KMZ.\n2. Odległość z parkingu na miejsce gry: ok. 300 m.\n3. Transport: Auto 1, Auto 2.", "1. Parking: At the rally pin in the .GPX / .KMZ package.\n2. Distance from parking to AO: approx. 300 m.\n3. Vehicles: Car 1, Car 2."),
            ("ZAŁĄCZNIK 2 — OPRACOWANIE ZADAŃ:\n• Analiza priorytetów punktowych, okna czasowe na wykonanie misji specjalnych oraz podział zespołów na zadania równoległe.", "ANNEX 2 — TASKS BREAKDOWN:\n• Objective scoring priority analysis, time windows for special missions, and fireteam split for parallel tasks."),
            ("Mapa taktyczna rejonu działań (AO)", "Tactical map of the area of operations (AO)"),
            ("Mapa taktyczna z siatką współrzędnych i granicą AO.", "Tactical map with the coordinate grid and the AO boundary.")
        };

        /// <summary>Wzór treści w drugim języku (te same wzory co w nowym rozkazie); tekst organizatora zostaje bez zmian.</summary>
        internal static string MapBilingualString(string currentVal, bool toEn)
        {
            if (string.IsNullOrWhiteSpace(currentVal)) return currentVal;
            string trimmed = currentVal.Replace("\r\n", "\n").Trim();

            foreach (var pair in OpordBilingualPairs)
            {
                if (toEn && string.Equals(trimmed, pair.Pl, StringComparison.OrdinalIgnoreCase))
                    return pair.En;
                if (!toEn && string.Equals(trimmed, pair.En, StringComparison.OrdinalIgnoreCase))
                    return pair.Pl;
            }

            if (toEn && trimmed.StartsWith("Drużyna ", StringComparison.OrdinalIgnoreCase))
                return "Squad " + trimmed.Substring("Drużyna ".Length);
            if (!toEn && trimmed.StartsWith("Squad ", StringComparison.OrdinalIgnoreCase))
                return "Drużyna " + trimmed.Substring("Squad ".Length);

            if (toEn && Regex.IsMatch(trimmed, @"^Dzień\s+(\d+)$", RegexOptions.IgnoreCase))
                return Regex.Replace(trimmed, @"^Dzień\s+(\d+)$", "Day $1", RegexOptions.IgnoreCase);
            if (!toEn && Regex.IsMatch(trimmed, @"^Day\s+(\d+)$", RegexOptions.IgnoreCase))
                return Regex.Replace(trimmed, @"^Day\s+(\d+)$", "Dzień $1", RegexOptions.IgnoreCase);

            return currentVal;
        }

        /// <summary>
        /// Wzory treści w języku interfejsu (po przełączeniu PL/EN). Zmienia tylko teksty równe wzorom. Zwraca true, gdy coś
        /// się zmieniło — ekran zapisuje wtedy projekt. Zadanie główne powstaje zawsze z pól 5W (dawniej to pole nadpisywało
        /// tekst wpisany ręcznie w „B. Główne zadanie”).
        /// </summary>
        public static bool TranslateOpordModelToCurrentLanguage(OpordParagraphModel? m)
        {
            if (m == null || m.Days == null) return false;
            bool toEn = string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);
            bool changed = false;

            string Map(string value)
            {
                string mapped = MapBilingualString(value, toEn);
                if (!string.Equals(mapped, value, StringComparison.Ordinal)) changed = true;
                return mapped;
            }

            foreach (var d in m.Days)
            {
                d.DayTitle = Map(d.DayTitle);
                d.Classification = Map(d.Classification);
                d.IssuingHq = Map(d.IssuingHq);
                d.MapReferences = Map(d.MapReferences);
                d.DaySpecificTasks = Map(d.DaySpecificTasks);
                d.AreaOfInterestPoiDesc = Map(d.AreaOfInterestPoiDesc);
                d.TerrainAndWeather = Map(d.TerrainAndWeather);
                d.EnemyForces = Map(d.EnemyForces);
                d.FriendlyForces = Map(d.FriendlyForces);
                d.MissionLoreDesc = Map(d.MissionLoreDesc);
                d.MissionWho = Map(d.MissionWho);
                d.MissionWhat = Map(d.MissionWhat);
                d.MissionWhen = Map(d.MissionWhen);
                d.MissionWhere = Map(d.MissionWhere);
                d.MissionWhy = Map(d.MissionWhy);
                d.AdditionalTasksSummary = Map(d.AdditionalTasksSummary);
                d.CommandersIntent = Map(d.CommandersIntent);
                d.ConceptOfOperations = Map(d.ConceptOfOperations);
                d.TasksToSubordinateUnits = Map(d.TasksToSubordinateUnits);
                d.CoordinatingAndRoe = Map(d.CoordinatingAndRoe);
                d.SuccessionOfCommand = Map(d.SuccessionOfCommand);
                d.TargetCodeNames = Map(d.TargetCodeNames);
                d.ChallengeAndPassword = Map(d.ChallengeAndPassword);
                d.MedevacRules = Map(d.MedevacRules);
                d.RespawnAndSupply = Map(d.RespawnAndSupply);
                d.SquadGearChecklist = Map(d.SquadGearChecklist);
                d.SpecialEquipment = Map(d.SpecialEquipment);
                d.TravelAndParking = Map(d.TravelAndParking);
                d.Annex2TasksAnalysis = Map(d.Annex2TasksAnalysis);
                d.Annex3MapTitle = Map(d.Annex3MapTitle);
                d.Annex3MapNotes = Map(d.Annex3MapNotes);

                foreach (var r in d.SquadRoster ?? new List<OpordRosterRow>())
                {
                    r.PrimaryRole = Map(r.PrimaryRole);
                    r.SecondaryRole = Map(r.SecondaryRole);
                    r.WeaponAndGear = Map(r.WeaponAndGear);
                }

                foreach (var rd in d.CustomRolesAnnex ?? new List<OpordRoleDefinitionRow>())
                {
                    rd.RoleName = Map(rd.RoleName);
                    rd.Description = Map(rd.Description);
                    rd.DutyMode = Map(rd.DutyMode);
                }

                string sentence = MissionSentence(d);
                if (!string.Equals(sentence, d.MissionFullStatement, StringComparison.Ordinal))
                {
                    d.MissionFullStatement = sentence;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>Rozkaz strony; nowy dostaje pierwszy dzień ze wzorami treści (oznaczanymi na ekranie jako „tekst przykładowy”).</summary>
        public static OpordParagraphModel GetOrCreateModel(string? factionName)
        {
            string key = string.IsNullOrWhiteSpace(factionName) ? "BLUFOR" : factionName.Trim();
            if (!ModelsByFaction.TryGetValue(key, out var model))
            {
                model = new OpordParagraphModel
                {
                    TargetFaction = key,
                    MissionWho = SideTeamName(key)
                };
                EnsureDefaultCollectionsInitialized(model);
                ModelsByFaction[key] = model;
                OpordProjectStore.RefreshStamp(model);
            }
            return model;
        }

        internal static string SideTeamName(string? factionName) =>
            BuilderI18n.T("Drużyna ", "Squad ") + (string.IsNullOrWhiteSpace(factionName) ? "BLUFOR" : factionName.Trim());

        internal static void EnsureDefaultCollectionsInitialized(OpordParagraphModel? m)
        {
            if (m == null) return;
            m.Days ??= new List<OpordDayPlanModel>();
            if (m.Days.Count == 0)
            {
                var firstDay = new OpordDayPlanModel
                {
                    DayTitle = BuilderI18n.T("Dzień 1", "Day 1"),
                    IncludeInExport = true,
                    DateIso = OpordScreenSpec.TryIsoDate(m.OperationDateIso, out _)
                        ? m.OperationDateIso
                        : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    MissionWho = SideTeamName(m.TargetFaction)
                };
                ApplyNewDayDefaults(firstDay);
                m.Days.Add(firstDay);
                m.ActiveDayIndex = 0;
            }
            foreach (var d in m.Days) EnsureDayShape(d);
            m.ActiveDayIndex = Math.Clamp(m.ActiveDayIndex, 0, m.Days.Count - 1);
            OpordElements.Normalize(m);
        }

        /// <summary>
        /// Dzień z pliku: bez pustych referencji i z dawnymi znacznikami METOC („-”, „Brak pobranego raportu…”) jako puste pola.
        /// Tabel nie uzupełnia — wcześniej usunięte wiersze składu i słów kodowych wracały przy każdym otwarciu rozkazu.
        /// </summary>
        internal static void EnsureDayShape(OpordDayPlanModel? d)
        {
            if (d == null) return;
            foreach (var prop in typeof(OpordDayPlanModel).GetProperties())
            {
                if (prop.PropertyType == typeof(string) && prop.CanWrite && prop.GetValue(d) == null) prop.SetValue(d, "");
            }
            d.SquadRoster ??= new List<OpordRosterRow>();
            d.CustomRolesAnnex ??= new List<OpordRoleDefinitionRow>();
            d.CodewordsTable ??= new List<OpordCodewordRow>();
            d.CustomChannels ??= new List<OpordChannelRow>();

            // Data dnia: pusta albo nieczytelna — dzisiejsza data systemowa; zapis z kropkami (29.11.2026) — ta sama data.
            // Zapisany rozkaz z poprawną datą zostaje przy swojej dacie.
            if (!OpordScreenSpec.TryIsoDate(d.DateIso, out _))
                d.DateIso = OpordScreenSpec.TryParseDate(d.DateIso, out string iso)
                    ? iso
                    : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            static bool IsPlaceholder(string value) => value.Trim() is "-" or "--";
            if (d.MetocCondition.StartsWith("Brak pobranego raportu", StringComparison.OrdinalIgnoreCase) ||
                d.MetocCondition.StartsWith("No METOC report", StringComparison.OrdinalIgnoreCase) ||
                IsPlaceholder(d.MetocCondition))
                d.MetocCondition = "";
            if (IsPlaceholder(d.MetocTemperature)) d.MetocTemperature = "";
            if (IsPlaceholder(d.MetocWind)) d.MetocWind = "";
            if (IsPlaceholder(d.MetocHumidityPrecip)) d.MetocHumidityPrecip = "";
            if (IsPlaceholder(d.MetocSunTimes)) d.MetocSunTimes = "";
            if (IsPlaceholder(d.MetocMoonPhase)) d.MetocMoonPhase = "";

            // Dawne współrzędne domyślne (Bielsko-Biała) w dniu bez pogody i bez miejscowości nie są rejonem gry.
            if (string.IsNullOrWhiteSpace(d.LocationName) && d.MetocSunTimes.Length == 0 &&
                d.LocationLat == "49.8494" && d.LocationLon == "18.8127")
            {
                d.LocationLat = "";
                d.LocationLon = "";
            }

            d.MissionFullStatement = MissionSentence(d);
        }

        /// <summary>Tabele i klucz nowego dnia: skład, role, słowa kodowe (wzory) i losowy klucz SARNEG.</summary>
        internal static void ApplyNewDayDefaults(OpordDayPlanModel d)
        {
            d.SquadRoster = OpordSamples.DefaultRoster();
            d.CustomRolesAnnex = DefaultRolesAnnex();
            d.CodewordsTable = OpordSamples.DefaultCodewords();
            d.SarnegKeyWord10 = SarnegDictionaryService.DrawRandomSarnegWord();
            d.DtgIssued = DtgNow();
            d.MissionFullStatement = MissionSentence(d);
        }

        internal static List<OpordRoleDefinitionRow> DefaultRolesAnnex() =>
            DefaultMilsimRolesCatalog.Select(r => new OpordRoleDefinitionRow
            {
                RoleName = r.RoleName,
                DutyMode = r.Mode,
                Description = r.Description
            }).ToList();

        internal static string DtgNow() =>
            DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

        /// <summary>Zadanie główne dnia z pól kto, co, kiedy, gdzie, po co (ekran, wydruk, Discord i telefon).</summary>
        internal static string MissionSentence(OpordDayPlanModel? d) =>
            d == null ? "" : OpordScreenSpec.MissionSentence(d.MissionWho, d.MissionWhat, d.MissionWhen, d.MissionWhere, d.MissionWhy);

        internal static OpordDayPlanModel CloneDay(OpordDayPlanModel d)
        {
            var copy = JsonSerializer.Deserialize<OpordDayPlanModel>(JsonSerializer.Serialize(d)) ?? new OpordDayPlanModel();
            EnsureDayShape(copy);
            return copy;
        }

        /// <summary>
        /// „Nowy dzień”: kopia aktywnego dnia na dzień po ostatnim — te same teksty i tabele, nowy klucz SARNEG, bez pogody
        /// poprzedniego dnia. Wcześniej „+” wpisywał w nowy dzień wzory „…na Dzień 2” zamiast treści, którą już wpisano.
        /// </summary>
        internal static OpordDayPlanModel CreateNextDay(OpordParagraphModel? model, OpordDayPlanModel? source)
        {
            var day = CloneDay(source ?? new OpordDayPlanModel());
            int number = (model?.Days?.Count ?? 0) + 1;
            day.DayTitle = BuilderI18n.T("Dzień " + number, "Day " + number);
            // Dzień po ostatnim dniu rozkazu (bez dat w rozkazie — jutro).
            DateTime? last = null;
            foreach (var other in model?.Days ?? new List<OpordDayPlanModel>())
                if (OpordScreenSpec.TryIsoDate(other.DateIso, out DateTime date) && (last == null || date > last)) last = date;
            day.DateIso = (last ?? DateTime.Today).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            day.IncludeInExport = true;
            day.SarnegKeyWord10 = SarnegDictionaryService.DrawRandomSarnegWord(source?.SarnegKeyWord10);
            day.DtgIssued = DtgNow();
            ClearMetoc(day);
            return day;
        }

        /// <summary>„Duplikuj dzień”: dokładna kopia z dopiskiem „(kopia)” w nazwie.</summary>
        internal static OpordDayPlanModel DuplicateDay(OpordDayPlanModel? source)
        {
            var day = CloneDay(source ?? new OpordDayPlanModel());
            day.DayTitle = (source?.DayTitle ?? "").Trim() + BuilderI18n.T(" (kopia)", " (copy)");
            return day;
        }

        internal static void ClearMetoc(OpordDayPlanModel d)
        {
            d.MetocCondition = "";
            d.MetocTemperature = "";
            d.MetocWind = "";
            d.MetocHumidityPrecip = "";
            d.MetocSunTimes = "";
            d.MetocMoonPhase = "";
            d.MetocSource = "";
            d.MetocForDate = "";
            d.TerrainAndWeather = OpordScreenSpec.WithoutMetocParagraph(d.TerrainAndWeather);
        }

        /// <summary>Dni zaznaczone do rozkazu; bez zaznaczonych — dzień otwarty na ekranie (ten sam wybór w wydruku i paczce).</summary>
        public static List<OpordDayPlanModel> GetSelectedDaysForExport(OpordParagraphModel m)
        {
            EnsureDefaultCollectionsInitialized(m);
            var selected = m.Days.Where(d => d.IncludeInExport).ToList();
            if (selected.Count == 0 && m.Days.Count > 0)
            {
                selected.Add(m.Days[Math.Clamp(m.ActiveDayIndex, 0, m.Days.Count - 1)]);
            }
            return selected;
        }
    }
}
