package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.io.File
import java.time.LocalDate

/** The phone reads opord.json the way Builder prints opord.html (OPORD stages 1–4 of Builder). */
class OpordTest {

    /** Shape of Builder's export: general fields blanked, everything per day. */
    private val builderJson = """
        {
          "EventName": "Operacja Wilk", "TargetFaction": "BLUFOR", "Classification": "", "CommandersIntent": "",
          "MissionWho": "", "OperationNumber": "", "SarnegKeyWord10": "", "GameRulesLink": "https://",
          "Days": [
            {
              "DayTitle": "Dzień 1", "IncludeInExport": true, "DateIso": "2026-11-28",
              "Classification": "JAWNE", "IsSecretClassification": false, "OperationNumber": "OPORD 01-2026",
              "DtgIssued": "280600ZNOV26", "IssuingHq": "Sztab BLUFOR", "LocationName": "Poligon Wilk",
              "LocationLat": 52.1, "LocationLon": 21.2, "MapReferences": "Mapa 1:25 000, arkusz 3",
              "MetocCondition": "Bezchmurnie", "MetocTemperature": "4 °C", "MetocWind": "", "MetocHumidityPrecip": "",
              "MetocSunTimes": "07:12 – 15:30", "MetocMoonPhase": "pełnia", "MetocSource": "Prognoza: Open-Meteo",
              "AreaOfInterestPoiDesc": "Wzgórze 404", "TerrainAndWeather": "Las mieszany", "EnemyForces": "Pluton OPFOR",
              "FriendlyForces": "", "MissionLoreDesc": "Wioska prosi o pomoc.",
              "MissionWho": "Drużyna BLUFOR", "MissionWhat": "zdobywa wzgórze 404", "MissionFullStatement": "",
              "AdditionalTasksSummary": "", "CommandersIntent": "Działamy zespołowo.", "ConceptOfOperations": "",
              "TasksToSubordinateUnits": "", "CoordinatingAndRoe": "Bez strzałów z bliska.", "SuccessionOfCommand": "Alfa → Bravo",
              "EnableSquadRosterTable": true,
              "SquadRoster": [
                { "OperatorOrTeam": "ALFA-1", "PrimaryRole": "Dowódca", "SecondaryRole": "Radio", "WeaponAndGear": "M4" },
                { "OperatorOrTeam": "", "PrimaryRole": "", "SecondaryRole": "", "WeaponAndGear": "" }
              ],
              "PrimaryRadioFreq": "446.00625 · PMR", "PrimaryChannel": "Dowódca · CTCSS 67.0",
              "SyncedCommsMatrixSummary": "Meshtastic BLUFOR-MESH · EU_868 · SOS 112",
              "IncludeCustomChannelsTable": true,
              "CustomChannels": [
                { "RoleName": "Dowódca", "BandType": "PMR", "FreqMhz": "446.00625", "ToneOrCode": "CTCSS 67.0" },
                { "RoleName": "Ewakuacja", "BandType": "LPD", "FreqMhz": "433.075", "ToneOrCode": "" }
              ],
              "CustomChannelsTableText": "Dowódca | PMR | 446.00625",
              "TargetCodeNames": "OBJ RED = most", "SarnegKeyWord10": "Przedmioty",
              "CodewordsTable": [ { "CodeWord": "ZAMEK", "CodeLetter": "A", "CodeDigit": "1", "DuressWord": "SPALONY" } ],
              "ChallengeAndPassword": "Wilk / Las", "MedevacRules": "Respawn w bazie",
              "RespawnAndSupply": "Magazynki po 30", "SquadGearChecklist": "", "SpecialEquipment": "", "TravelAndParking": "",
              "GameRulesLink": "https://", "DaySpecificTasks": "• 09:00 — wejście",
              "EnableRolesAnnex": true,
              "CustomRolesAnnex": [ { "RoleName": "Lider", "Description": "Dowodzi.", "DutyMode": "Full-time" }, { "RoleName": "", "Description": "x", "DutyMode": "" } ],
              "Annex2TasksAnalysis": "", "IncludeAnnex3Map": true, "Annex3MapTitle": "Mapa AO", "Annex3MapNotes": "Siatka 1 km."
            },
            {
              "DayTitle": "Dzień 2", "IncludeInExport": true, "DateIso": "2026-11-29",
              "Classification": "TAJNE", "IsSecretClassification": true,
              "MissionFullStatement": "Utrzymać rejon.",
              "PrimaryRadioFreq": "446.00625 · PMR", "PrimaryChannel": "Dowódca · CTCSS 67.0",
              "BackupRadioFreq": "446.01875 · PMR", "AlternateChannel": "Zapas",
              "IncludeCustomChannelsTable": false,
              "CustomChannels": [ { "RoleName": "Stara tabela", "BandType": "PMR", "FreqMhz": "1", "ToneOrCode": "" } ],
              "SarnegKeyWord10": "ABCDEFGHIA", "EnableRolesAnnex": false,
              "CustomRolesAnnex": [ { "RoleName": "Lider", "Description": "Dowodzi.", "DutyMode": "Full-time" } ],
              "IncludeAnnex3Map": false, "Annex3MapTitle": "Nie pokazywać"
            }
          ]
        }
    """.trimIndent()

    private fun parse() = OpordParser.parse(Json.parseObject(builderJson))

    @Test
    fun sectionsFollowBuildersPrintout() {
        val day = parse().days[0]
        assertEquals(
            listOf("1. SYTUACJA", "2. MISJA", "3. WYKONANIE", "4. ŁĄCZNOŚĆ I SYGNAŁY", "5. LOGISTYKA", "ZAŁĄCZNIKI"),
            day.sections.map { it.heading }
        )
        fun labels(number: String) = day.sections.first { it.number == number }.blocks.map { it.label }
        assertEquals(listOf("A. Obszar zainteresowania", "B. Teren i pogoda", "C. Siły przeciwnika"), labels("1"))
        assertEquals(listOf("A. Opis fabularny", "B. Zadanie główne"), labels("2"))
        assertEquals(listOf("A. Zamiar dowódcy", "D. Koordynacja i ROE", "E. Łańcuch dowodzenia", "F. Skład oddziału"), labels("3"))
        assertEquals(
            listOf("A. Kanały łączności", "B. Kryptonimy obiektów", "C. Słowa kodowe", "D. Klucz SARNEG", "E. Hasła rozpoznawcze", "F. Leczenie i respawn"),
            labels("4")
        )
        assertEquals(listOf("A. Zaopatrzenie i styl wyposażenia"), labels("5"))
        assertEquals(listOf("Załącznik 1. Role drużynowe", "Załącznik 3. Mapa"), labels(""))

        val mission = day.sections.first { it.number == "2" }.blocks[1]
        assertEquals(OpordBlock.Task("B. Zadanie główne", "Drużyna BLUFOR zdobywa wzgórze 404."), mission)
        val roster = day.sections.first { it.number == "3" }.blocks.last() as OpordBlock.RosterTable
        assertEquals(listOf(OpordRosterRow("ALFA-1", "Dowódca / Radio", "M4")), roster.rows)
        val map = day.sections.last().blocks.last() as OpordBlock.MapAnnex
        assertEquals("Mapa AO", map.title)
        assertEquals("Siatka 1 km.", map.notes)
        assertEquals(listOf(OpordRole("Lider", "Dowodzi.", "Full-time")), day.roles)
    }

    @Test
    fun headerAndWeatherLikeThePrintout() {
        val days = parse().days
        assertEquals("JAWNE — DZIEŃ 1 (28.11.2026)", days[0].banner)
        assertEquals("sobota 28.11.2026", days[0].longDate)
        assertEquals("Dzień 1 · sob 28.11", days[0].chip)
        assertEquals("Dzień 2 · ndz 29.11", days[1].chip)
        assertFalse(days[0].secret)
        assertTrue(days[1].secret)
        assertEquals("Sztab BLUFOR", days[0].issuingHq)
        assertEquals("Mapa 1:25 000, arkusz 3", days[0].mapReferences)
        assertEquals(listOf("Warunki", "Temperatura", "Słońce", "Księżyc"), days[0].metoc.map { it.first })
        assertEquals("Prognoza: Open-Meteo", days[0].metocSource)
        // Day 2 has no annexes, no own table and no roles; the leftover table and annex title stay hidden.
        assertTrue(days[1].roles.isEmpty())
        assertFalse(days[1].annex3)
        assertEquals("", days[1].annex3Title)
        assertTrue(days[1].sections.none { it.number == "" })
    }

    @Test
    fun channelsOfTheDay() {
        val days = parse().days
        val side = listOf(VoiceChannel("Drużyna", "PMR", "446.03125", "CTCSS 88.5"))
        // Own table of the day wins over the side's channels.
        assertEquals(
            listOf(OpordChannel("Dowódca", "PMR", "446.00625", "CTCSS 67.0"), OpordChannel("Ewakuacja", "LPD", "433.075", "")),
            days[0].channelRows(side)
        )
        // Without an own table: the side's channels from the package…
        assertEquals(listOf(OpordChannel("Drużyna", "PMR", "446.03125", "CTCSS 88.5")), days[1].channelRows(side))
        // …and for an order alone (code „Rozkaz przez Wi-Fi”) the fields Builder fills from them.
        assertEquals(
            listOf(OpordChannel("Dowódca · CTCSS 67.0", "", "446.00625 · PMR", ""), OpordChannel("Zapas", "", "446.01875 · PMR", "")),
            days[1].channelRows(emptyList())
        )
        assertEquals("", days[1].customChannelsTable)
    }

    @Test
    fun sarnegLikeBuilder() {
        assertEquals(SarnegKey("Przedmioty", "PRZEDMIOTY", true, "10 różnych liter"), SarnegRules.key("Przedmioty"))
        assertEquals("litery się powtarzają: A", SarnegRules.key("ABCDEFGHIA").note)
        assertEquals("wpisano 5 z 10 liter", SarnegRules.key("łódka").note)
        assertEquals("LODKA·····", SarnegRules.key("łódka").letters)
        assertEquals("same litery, bez spacji i cyfr", SarnegRules.key("AB CD").note)
        assertEquals("ZOLTE", SarnegRules.normalize("żółte"))
        val day2 = parse().days[1].sections.first { it.number == "4" }.blocks.filterIsInstance<OpordBlock.SarnegTable>().single()
        assertFalse(day2.key.valid)
    }

    @Test
    fun todaysDay() {
        val opord = parse()
        assertEquals(0, opord.dayIndexFor(LocalDate.of(2026, 11, 28)))
        assertEquals(1, opord.dayIndexFor(LocalDate.of(2026, 11, 29)))
        assertEquals(0, opord.dayIndexFor(LocalDate.of(2026, 11, 20)))
        assertEquals(1, opord.dayIndexFor(LocalDate.of(2026, 12, 5)))
        assertEquals(0, OpordParser.parse(Json.parseObject("{\"Days\":[{\"DayTitle\":\"A\"},{\"DayTitle\":\"B\"}]}")).dayIndexFor(LocalDate.of(2026, 1, 1)))
    }

    @Test
    fun channelKeyFingerprintLikeBuilder() {
        // Builder: ChannelKeySpec.Fingerprint = hex of SHA-256 bytes 0–1, a dash, bytes 2–3.
        assertEquals("72CD-6E84", MeshChannel.keyFingerprint(ByteArray(32) { 1 }))
        assertEquals("BE45-CB26", MeshChannel.keyFingerprint(ByteArray(16) { it.toByte() }))
        assertNull(MeshChannel.keyFingerprint(byteArrayOf(1)))
        assertNull(MeshChannel.keyFingerprint(ByteArray(0)))
        val key = java.util.Base64.getEncoder().encodeToString(ByteArray(32) { 1 })
        assertEquals(
            "LoRa EU_868 · LONG_FAST · kanał BLUFOR-MESH · klucz 72CD-6E84",
            MeshConfig("BLUFOR-MESH", key, null, "EU_868", "LONG_FAST", 3).summaryLine()
        )
        assertEquals("LoRa ? · kanał X", MeshConfig("X", "AQ==", null, null, null, null).summaryLine())
    }

    @Test
    fun opordDocumentNextToTheJson() {
        assertEquals("http://192.168.137.1:8766/opord/Ab12Cd.html", NetRules.opordHtmlUrl("http://192.168.137.1:8766/opord/Ab12Cd.json"))
        assertNull(NetRules.opordHtmlUrl("http://192.168.137.1:8766/deploy/Ab12Cd.ftak"))
        assertNull(NetRules.opordHtmlUrl("http://192.168.137.1:8766/opord/Ab12Cd.json?x=1"))
        assertNull(NetRules.opordHtmlUrl("not a url"))
    }

    /** Labels on the phone are Builder's own: if one changes in Builder, this test says which. */
    @Test
    fun labelsAreBuildersOwn() {
        val export = findUp("apps/builder/FieldTakHub.Builder/Services/OpordExport.cs")
        val spec = findUp("apps/builder/FieldTakHub.Builder/Services/Shell/OpordScreenSpec.cs")
        assumeTrue("Builder sources not next to the app", export != null && spec != null)
        val builder = export!!.readText() + spec!!.readText()
        // Every field filled, so every label the phone can show is collected.
        val text = listOf(
            "AreaOfInterestPoiDesc", "TerrainAndWeather", "EnemyForces", "FriendlyForces", "MissionLoreDesc", "MissionFullStatement",
            "AdditionalTasksSummary", "CommandersIntent", "ConceptOfOperations", "TasksToSubordinateUnits", "CoordinatingAndRoe",
            "SuccessionOfCommand", "SyncedCommsMatrixSummary", "TargetCodeNames", "ChallengeAndPassword", "MedevacRules",
            "RespawnAndSupply", "SquadGearChecklist", "SpecialEquipment", "TravelAndParking", "GameRulesLink", "Annex2TasksAnalysis",
            "MetocCondition", "MetocTemperature", "MetocWind", "MetocHumidityPrecip", "MetocSunTimes", "MetocMoonPhase", "Annex3MapTitle"
        ).joinToString(",") { "\"$it\":\"x\"" }
        val full = "{\"Days\":[{$text,\"SarnegKeyWord10\":\"PRZEDMIOTY\",\"EnableSquadRosterTable\":true," +
            "\"SquadRoster\":[{\"OperatorOrTeam\":\"A\"}],\"CodewordsTable\":[{\"CodeWord\":\"Z\"}]," +
            "\"EnableRolesAnnex\":true,\"CustomRolesAnnex\":[{\"RoleName\":\"L\"}],\"IncludeAnnex3Map\":true}]}"
        val day = OpordParser.parse(Json.parseObject(full)).days[0]
        assertEquals(27, day.sections.sumOf { it.blocks.size })
        val labels = day.sections.flatMap { s -> s.blocks.map { it.label } } +
            OpordParser.sectionTitles + OpordColumns.all + day.metoc.map { it.first }
        val missing = labels.distinct().filter { !builder.contains("\"" + it) }
        assertTrue("Brak w Builderze: $missing", missing.isEmpty())
    }

    private fun findUp(relative: String): File? {
        var dir: File? = File("").absoluteFile
        while (dir != null) {
            val f = File(dir, relative)
            if (f.isFile) return f
            dir = dir.parentFile
        }
        return null
    }
}
