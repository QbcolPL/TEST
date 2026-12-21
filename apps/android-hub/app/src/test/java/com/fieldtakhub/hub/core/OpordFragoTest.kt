package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.io.File
import java.time.LocalDate

/** FRAGO on the phone (app 1.2.0): the bar, the days with changes and the changed items, read from Builder's opord.json. */
class OpordFragoTest {

    private val json = """
        {
          "EventName": "Operacja Wilk", "TargetFaction": "BLUFOR",
          "Days": [
            { "DayTitle": "Dzień 1", "IncludeInExport": true, "DateIso": "2027-02-13", "LocationName": "Poligon Wilk",
              "CommandersIntent": "Działamy zespołowo.", "SyncedCommsMatrixSummary": "Meshtastic BLUFOR-MESH" },
            { "DayTitle": "Dzień 2", "IncludeInExport": true, "DateIso": "2027-02-14", "LocationName": "Las Kabacki",
              "CommandersIntent": "Trzymamy most.", "SyncedCommsMatrixSummary": "Meshtastic BLUFOR-MESH" }
          ],
          "Frago": {
            "Number": 2, "IssuedAt": "2027-02-14T13:20:00+01:00", "Summary": "Kanał dowodzenia zmieniony",
            "Changes": [
              { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 4, "Item": "A. Kanały łączności",
                "Old": "Dowodzenie · PMR · 446.00625 MHz", "New": "Dowodzenie · PMR · 446.03125 MHz" },
              { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 0, "Item": "Rejon", "Old": "Poligon Wilk", "New": "Las Kabacki" },
              { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 3, "Item": "A. Zamiar dowódcy", "Old": "", "New": "" },
              { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 4, "Item": "", "Old": "x", "New": "y" }
            ]
          }
        }
    """.trimIndent()

    private val opord = OpordParser.parse(Json.parseObject(json))

    @Test
    fun readsTheFragoOfTheOrder() {
        val frago = opord.frago!!
        assertEquals(2, frago.number)
        assertEquals("Kanał dowodzenia zmieniony", frago.summary)
        assertEquals(3, frago.changes.size) // a change without an item is skipped
        val channel = frago.changes[0]
        assertEquals(4, channel.section)
        assertTrue(channel.hasValues)
        assertEquals("Dowodzenie · PMR · 446.00625 MHz → Dowodzenie · PMR · 446.03125 MHz", channel.valueText)
        assertEquals("Dzień 2 · Rejon: Poligon Wilk → Las Kabacki", frago.changes[1].line)
        assertFalse(frago.changes[2].hasValues)
        assertEquals("Dzień 2 · A. Zamiar dowódcy", frago.changes[2].line)
    }

    @Test
    fun changesBelongToTheirDay() {
        val frago = opord.frago!!
        assertTrue(frago.changesFor(opord.days[0]).isEmpty())
        assertEquals(3, frago.changesFor(opord.days[1]).size)
        // The same name with another date is another day; a change without a date matches by the name.
        val moved = opord.days[1].copy(dateIso = "2027-02-21")
        assertTrue(frago.changesFor(moved).isEmpty())
        val undated = frago.copy(changes = frago.changes.map { it.copy(dateIso = "") })
        assertEquals(3, undated.changesFor(moved).size)
    }

    @Test
    fun theTitleShowsTheTimeOrTheDayAndTime() {
        val frago = opord.frago!!
        assertEquals("FRAGO nr 2 · 13:20", frago.title(LocalDate.of(2027, 2, 14)))
        assertEquals("FRAGO nr 2 · 14.02 13:20", frago.title(LocalDate.of(2027, 2, 15)))
        assertEquals("FRAGO nr 3", frago.copy(number = 3, issuedAt = "wczoraj").title(LocalDate.of(2027, 2, 14)))
    }

    @Test
    fun anOrderWithoutAFragoHasNone() {
        val plain = OpordParser.parse(Json.parseObject(json.replace("\"Number\": 2", "\"Number\": 0")))
        assertNull(plain.frago)
        assertEquals(2, plain.days.size)
        val older = OpordParser.parse(Json.parseObject("{\"EventName\":\"E\",\"Days\":[{\"DayTitle\":\"Dzień 1\",\"LocationName\":\"X\"}]}"))
        assertNull(older.frago)
    }

    @Test
    fun sectionsAreNumberedLikeBuilder() {
        val day = opord.days[1]
        val numbers = day.sections.map { OpordFrago.sectionIndex(it) }
        assertTrue(numbers.contains(3))
        assertTrue(numbers.contains(4))
        val annexes = OpordSection("", "Załączniki", emptyList())
        assertEquals(6, OpordFrago.sectionIndex(annexes))
        // The changed items are the phone's own block labels, so the screen can mark them.
        val labels = day.sections.flatMap { s -> s.blocks.map { it.label } }
        assertTrue(labels.contains("A. Kanały łączności"))
        assertTrue(labels.contains("A. Zamiar dowódcy"))
    }

    /** Builder names the FRAGO items like the phone's blocks and header lines; this test says which name went apart. */
    @Test
    fun fragoItemsAreThePhonesLabels() {
        val frago = findUp("apps/builder/FieldTakHub.Builder/Services/OpordFrago.cs")
        assumeTrue("Builder sources not next to the app", frago != null)
        val builder = frago!!.readText()
        val text = listOf(
            "AreaOfInterestPoiDesc", "TerrainAndWeather", "EnemyForces", "FriendlyForces", "MissionLoreDesc", "MissionFullStatement",
            "AdditionalTasksSummary", "CommandersIntent", "ConceptOfOperations", "TasksToSubordinateUnits", "CoordinatingAndRoe",
            "SuccessionOfCommand", "SyncedCommsMatrixSummary", "TargetCodeNames", "ChallengeAndPassword", "MedevacRules",
            "RespawnAndSupply", "SquadGearChecklist", "SpecialEquipment", "TravelAndParking", "GameRulesLink", "Annex2TasksAnalysis",
            "Annex3MapTitle"
        ).joinToString(",") { "\"$it\":\"x\"" }
        val full = "{\"Days\":[{$text,\"SarnegKeyWord10\":\"PRZEDMIOTY\",\"EnableSquadRosterTable\":true," +
            "\"SquadRoster\":[{\"OperatorOrTeam\":\"A\"}],\"CodewordsTable\":[{\"CodeWord\":\"Z\"}]," +
            "\"EnableRolesAnnex\":true,\"CustomRolesAnnex\":[{\"RoleName\":\"L\"}],\"IncludeAnnex3Map\":true}]}"
        val day = OpordParser.parse(Json.parseObject(full)).days[0]
        val labels = day.sections.flatMap { s -> s.blocks.map { it.label } } +
            listOf(OpordColumns.HQ, OpordColumns.AREA, OpordColumns.MAPS, OpordColumns.WEATHER, OpordColumns.SCHEDULE)
        val missing = labels.distinct().filter { !builder.contains("\"" + it + "\"") }
        assertTrue("Nie ma w OpordFrago.cs: $missing", missing.isEmpty())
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
