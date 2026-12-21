using System;
using System.Collections.Generic;
using System.Globalization;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // MODELE ROZKAZU OPORD: każdy dzień operacji ma własny komplet sekcji rozkazu
    // =========================================================================
    internal sealed class OpordRosterRow
    {
        public string Callsign { get; set; } = "ALFA-1";
        public string GearAndTasks { get; set; } = "Radio + ATAK";

        public string OperatorOrTeam { get; set; } = "ALFA-1";
        public string PrimaryRole { get; set; } = "Lider (Dowódca polowy)";
        public string SecondaryRole { get; set; } = "RTO (Radiooperator)";
        public string WeaponAndGear { get; set; } = "Szturm (Karabinek) + ATAK + Radio VHF";
    }

    internal sealed class OpordRoleDefinitionRow
    {
        public string RoleName { get; set; } = "Lider (Dowódca polowy)";
        public string Description { get; set; } = "Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań.";
        public string DutyMode { get; set; } = "Full-time";
    }

    internal sealed class OpordCodewordRow
    {
        public string CodeWord { get; set; } = "";
        public string CodeLetter { get; set; } = "";
        public string CodeDigit { get; set; } = "";
        public string DuressWord { get; set; } = "";
    }

    /// <summary>Kanał łączności z własnej tabeli dnia („Własne kanały w tym rozkazie”) — te same pola co kanał w karcie strony.</summary>
    internal sealed class OpordChannelRow
    {
        public string RoleName { get; set; } = "";
        public string BandType { get; set; } = "";
        public string FreqMhz { get; set; } = "";
        public string ToneOrCode { get; set; } = "";
    }

    // Każdy dzień operacji posiada własny, w 100% niezależny zestaw wszystkich sekcji rozkazu OPORD.
    // Pola z komentarzem „telefon” czyta aplikacja Android z opord.json (Opord.kt) — nazw nie zmieniać.
    internal sealed class OpordDayPlanModel
    {
        public string MetocQuickSummary { get; set; } = "";
        public string CoordinationMeasures { get; set; } = "";

        // Telefon: kanały dnia. Builder wypełnia je przy eksporcie z tabeli kanałów (karta strony albo własne kanały dnia).
        public string PrimaryChannel { get; set; } = "";
        public string AlternateChannel { get; set; } = "";
        public string HqChannel { get; set; } = "";
        public string SyncedCommsMatrixSummary { get; set; } = "";
        public bool IncludeCustomChannelsTable { get; set; } = false;
        public string CustomChannelsTableText { get; set; } = "";
        public List<OpordChannelRow> CustomChannels { get; set; } = new List<OpordChannelRow>();

        // Załącznik 3 (mapa) dnia. Obraz leży w pliku projektu raz (OpordProjectStore), dzień trzyma tylko jego skrót.
        public bool IncludeAnnex3Map { get; set; } = false;
        public string Annex3MapTitle { get; set; } = "Mapa taktyczna rejonu działań (AO)";
        public string Annex3MapNotes { get; set; } = "Mapa taktyczna z siatką współrzędnych i granicą AO.";
        public string Annex3MapImageId { get; set; } = "";
        public string Annex3MapSource { get; set; } = "";

        public string DayTitle { get; set; } = "Dzień 1";
        public bool IncludeInExport { get; set; } = true;
        public string DateIso { get; set; } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // 0. Nagłówek i klauzula dnia
        public bool IsSecretClassification { get; set; } = false;
        public string Classification { get; set; } = "JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD";
        public string OperationNumber { get; set; } = "OPORD 01-2026";
        public string DtgIssued { get; set; } = DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        public string IssuingHq { get; set; } = "TOC / SZTAB DRUŻYNY";
        public string MapReferences { get; set; } = "Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)";
        public string DaySpecificTasks { get; set; } = "• 08:30 — Odprawa sztabowa i sprawdzenie łączności\n• 09:00 — Wejście w rejon działań\n• 14:00 — Rotacja i realizacja zadań głównych";

        // I. Sytuacja i METOC dnia. Pusta miejscowość = rejon to obszar AO zaznaczony w generatorze map.
        public string LocationName { get; set; } = "";
        public string LocationLat { get; set; } = "";
        public string LocationLon { get; set; } = "";
        public string AreaOfInterestPoiDesc { get; set; } = "Punkty kluczowe (FOB, Respawn, OBJ ALPHA, LZ) zdefiniowane w załączonym pliku .KMZ (ATAK) oraz .GPX (Garmin/Suunto).";
        public string TerrainAndWeather { get; set; } = "Wielkość AO: ok. 2x2 km. Rodzaj: las mieszany, polany, zabudowania leśne. Ukształtowanie: pagórkowate ze skarpami.";
        public string MetocCondition { get; set; } = "";
        public string MetocTemperature { get; set; } = "";
        public string MetocWind { get; set; } = "";
        public string MetocHumidityPrecip { get; set; } = "";
        public string MetocSunTimes { get; set; } = "";
        public string MetocMoonPhase { get; set; } = "";
        /// <summary>Skąd i kiedy jest pogoda dnia („Open-Meteo · pobrano 29.11 14:31”).</summary>
        public string MetocSource { get; set; } = "";
        /// <summary>Dzień, na który pobrano pogodę — po zmianie daty dnia ekran prosi o nową prognozę.</summary>
        public string MetocForDate { get; set; } = "";
        public string EnemyForces { get; set; } = "1. Skład, dyspozycja i siła: Pluton lekki przeciwnika podzielony na patrole 4-6 osobowe.\n2. Lokalizacje i możliwości: Posterunki na skrzyżowaniach dróg.\n3. Kursy działań wroga (COA): Obrona rejonu centralnego i zasadzki.";
        public string FriendlyForces { get; set; } = "1. Misja i zamiar wyższego dowództwa (HQ): Opanowanie i kontrola sektora przed zmrokiem.\n2. Misja sąsiednich jednostek: Wsparcie na skrzydłach.";

        // II. Misja (5W) dnia
        public string MissionLoreDesc { get; set; } = "Opis fabularny (opcjonalnie): Działania rozpoznawczo-dywersyjne na zapleczu ugrupowania przeciwnika.";
        public string MissionWho { get; set; } = "Drużyna zadaniowa BLUFOR";
        public string MissionWhat { get; set; } = "zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA";
        public string MissionWhen { get; set; } = "w godzinach operacyjnych 09:00 - 17:00";
        public string MissionWhere { get; set; } = "w wyznaczonym obszarze AO (siatka MGRS)";
        public string MissionWhy { get; set; } = "w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.";
        public string MissionFullStatement { get; set; } = "";
        public string AdditionalTasksSummary { get; set; } = "• Zadanie poboczne 1: Rozpoznanie stanowisk dowodzenia wroga (Foto).\n• Zadanie poboczne 2: Przejęcie pojemnika fabularnego (szczegóły w Załączniku 2).";

        // III. Wykonanie, Skład, Łączność, SARNEG i Hasła dnia
        public string CommandersIntent { get; set; } = "Jedziemy działać zespołowo, przećwiczyć nawigację MGRS/ATAK i zrealizować 100% zadań głównych bez zbędnych strat.";
        public string ConceptOfOperations { get; set; } = "Priorytety i styl działania: Skryte przemieszczanie czujką z przodu. Unikamy niepotrzebnego kontaktu ogniowego podczas marszu do celu.";
        public string TasksToSubordinateUnits { get; set; } = "• Sekcja Szturmowa: Wejście na obiekt i czyszczenie przedpola.\n• Wsparcie / DMR: Osłona skrzydeł.";
        public string CoordinatingAndRoe { get; set; } = "• Obowiązkowa ochrona wzroku przez cały czas trwania gry.\n• Weryfikacja pozycji sojuszników w ATAK.";
        public string SuccessionOfCommand { get; set; } = "Dowódca (Lider)  ->  1. Zastępca (Navi / RTO)  ->  2. Zastępca (Dowódca sekcji)";

        public bool EnableSquadRosterTable { get; set; } = true;
        public List<OpordRosterRow> SquadRoster { get; set; } = new List<OpordRosterRow>();

        public string PrimaryRadioFreq { get; set; } = "446.00625 MHz (PMR CH 1)";
        public string BackupRadioFreq { get; set; } = "446.03125 MHz (PMR CH 3)";
        public string HqRadioFreq { get; set; } = "446.09375 MHz (PMR CH 8)";

        public string TargetCodeNames { get; set; } = "• OBJ ALPHA = 'ZAMEK'   |   • Punkt Zbiórki (RP) = 'KUŹNIA'   |   • FOB / Respawn = 'BAZA'";
        public string SarnegKeyWord10 { get; set; } = "PRZEDMIOTY";
        public List<OpordCodewordRow> CodewordsTable { get; set; } = new List<OpordCodewordRow>();
        public string ChallengeAndPassword { get; set; } = "a) Werbalne (Wywołanie - Odpowiedź - Potwierdzenie): GROM - BŁYSK - TARCZA (Suma cyfr: 7)\nb) Niewerbalne (Wywołanie - Odzew): 2 błyski czerwonym światłem - 1 błysk + podniesienie lewej ręki";
        public string MedevacRules { get; set; } = "Pierwsze trafienie: opatrunek przez medyka lub członka drużyny (czas 2 min). Drugie trafienie: odejście na Respawn. W razie wypadku: przycisk 🚨 SOS MGRS w Field TAK Hub.";

        // IV. Logistyka i Załączniki dnia
        public string RespawnAndSupply { get; set; } = "Styl wyposażenia: Na 12h w terenie (woda min. 2L, racja żywnościowa, zapasowe baterie do radia i powerbank do ATAK).";
        public string SquadGearChecklist { get; set; } = "SZPEJLISTA: Okulary ochronne, czerwona szmatka (dead-rag), latarka czerwona, radio PMR/VHF, telefon z Field TAK Hub & ATAK-CIV, kompas.";
        public string SpecialEquipment { get; set; } = "Wyposażenie specjalne: Rekwizyty misyjne ze sztabu, znaczniki chemiczne (lightstick), aparat/telefon dla Fotografa.";
        public string TravelAndParking { get; set; } = "1. Parking: Zgodnie z pinezką zbiórki w paczce .GPX / .KMZ.\n2. Odległość z parkingu na miejsce gry: ok. 300 m.\n3. Transport: Auto 1, Auto 2.";
        public string GameRulesLink { get; set; } = "https://";

        public bool EnableRolesAnnex { get; set; } = false;
        public List<OpordRoleDefinitionRow> CustomRolesAnnex { get; set; } = new List<OpordRoleDefinitionRow>();
        public string Annex2TasksAnalysis { get; set; } = "ZAŁĄCZNIK 2 — OPRACOWANIE ZADAŃ:\n• Analiza priorytetów punktowych, okna czasowe na wykonanie misji specjalnych oraz podział zespołów na zadania równoległe.";
    }

    /// <summary>
    /// Jedna zmiana FRAGO (paczka 2.2): dzień, rozdział i punkt rozkazu jak na wydruku i w telefonie, stara i nowa wartość.
    /// Telefon (Opord.kt) czyta te pola z opord.json — nazw nie zmieniać. Format: docs/FRAGO.md.
    /// </summary>
    internal sealed class OpordFragoChange
    {
        /// <summary>Nazwa dnia („Dzień 1”) i jego data — po nich telefon znajduje dzień.</summary>
        public string Day { get; set; } = "";
        public string DateIso { get; set; } = "";
        /// <summary>Rozdział jak OpordSection: 0 nagłówek dnia, 1–5 rozdziały rozkazu, 6 załączniki.</summary>
        public int Section { get; set; }
        /// <summary>Punkt rozkazu po polsku, tak jak na wydruku i w telefonie („A. Kanały łączności”, „Rejon”).</summary>
        public string Item { get; set; } = "";
        /// <summary>Stara i nowa wartość, gdy obie są krótkie (jedna linia, do 60 znaków); dłuższy tekst — oba pola puste.</summary>
        public string Old { get; set; } = "";
        public string New { get; set; } = "";
    }

    /// <summary>FRAGO — zmiana rozkazu w trakcie gry: kolejny numer, czas wydania, jedno zdanie organizatora i lista zmian.</summary>
    internal sealed class OpordFragoModel
    {
        public int Number { get; set; }
        /// <summary>Czas wydania z przesunięciem strefy, np. „2027-02-14T13:20:00+01:00”.</summary>
        public string IssuedAt { get; set; } = "";
        public string Summary { get; set; } = "";
        public List<OpordFragoChange> Changes { get; set; } = new List<OpordFragoChange>();
    }

    internal sealed class OpordParagraphModel
    {
        public string EventName { get; set; } = "Operacja Taktyczna";

        public string TargetFaction { get; set; } = "BLUFOR";
        public List<OpordDayPlanModel> Days { get; set; } = new List<OpordDayPlanModel>();
        public int ActiveDayIndex { get; set; } = 0;

        /// <summary>Telefon: ostatnie FRAGO strony (null — rozkaz bez zmian od wydania). Nie jest polem dnia ani dawnym polem ogólnym.</summary>
        public OpordFragoModel? Frago { get; set; }

        /// <summary>
        /// Elementy rozkazu wyłączone ptaszkiem (klucze OpordElements, np. „signals.sarneg”) — wspólne dla wszystkich dni
        /// rozkazu strony. Pusta lista: wszystkie elementy w rozkazie. Telefon czyta to pole z opord.json — nazwy nie zmieniać.
        /// </summary>
        public List<string> HiddenItems { get; set; } = new List<string>();
        public string MetocCondition { get; set; } = "-";
        public string MetocTemperature { get; set; } = "-";
        public string MetocWind { get; set; } = "-";
        public string MetocHumidityPrecip { get; set; } = "-";
        public string MetocSunTimes { get; set; } = "-";
        public string MetocMoonPhase { get; set; } = "-";
        public string TasksToSubordinateUnits { get; set; } = "";
        public string CoordinatingAndRoe { get; set; } = "";
        public List<OpordCodewordRow> CodewordsTable { get; set; } = new List<OpordCodewordRow>();

        // Pola zachowane dla kompatybilności wstecznej przy odczycie starszych plików JSON
        public bool IsSecretClassification { get; set; } = false;
        public string Classification { get; set; } = "JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD";
        public string OperationNumber { get; set; } = "OPORD 01-2026";
        public string OperationDateIso { get; set; } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public string LocationName { get; set; } = "";
        public string LocationLat { get; set; } = "49.8494";
        public string LocationLon { get; set; } = "18.8127";
        public string DtgIssued { get; set; } = DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        public string IssuingHq { get; set; } = "TOC / SZTAB DRUŻYNY";
        public string MapReferences { get; set; } = "Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)";
        public string AreaOfInterestPoiDesc { get; set; } = "";
        public string TerrainAndWeather { get; set; } = "";
        public string EnemyForces { get; set; } = "";
        public string FriendlyForces { get; set; } = "";
        public string MissionLoreDesc { get; set; } = "";
        public string MissionWho { get; set; } = "Drużyna zadaniowa BLUFOR";
        public string MissionWhat { get; set; } = "zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA";
        public string MissionWhen { get; set; } = "w godzinach operacyjnych 09:00 - 17:00";
        public string MissionWhere { get; set; } = "w wyznaczonym obszarze AO (siatka MGRS)";
        public string MissionWhy { get; set; } = "w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.";
        public string MissionFullStatement { get; set; } = "";
        public string AdditionalTasksSummary { get; set; } = "";
        public string CommandersIntent { get; set; } = "";
        public string ConceptOfOperations { get; set; } = "";
        public string SuccessionOfCommand { get; set; } = "";
        public bool EnableSquadRosterTable { get; set; } = true;
        public List<OpordRosterRow> SquadRoster { get; set; } = new List<OpordRosterRow>();
        public string PrimaryRadioFreq { get; set; } = "446.00625 MHz (PMR CH 1)";
        public string BackupRadioFreq { get; set; } = "446.03125 MHz (PMR CH 3)";
        public string HqRadioFreq { get; set; } = "446.09375 MHz (PMR CH 8)";
        public string TargetCodeNames { get; set; } = "";
        public string SarnegKeyWord10 { get; set; } = "PRZEDMIOTY";
        public string ChallengeAndPassword { get; set; } = "";
        public string MedevacRules { get; set; } = "";
        public string RespawnAndSupply { get; set; } = "";
        public string SquadGearChecklist { get; set; } = "";
        public string SpecialEquipment { get; set; } = "";
        public string TravelAndParking { get; set; } = "";
        public string GameRulesLink { get; set; } = "https://";
        public bool EnableRolesAnnex { get; set; } = false;
        public List<OpordRoleDefinitionRow> CustomRolesAnnex { get; set; } = new List<OpordRoleDefinitionRow>();
        public string Annex2TasksAnalysis { get; set; } = "";
    }
}
