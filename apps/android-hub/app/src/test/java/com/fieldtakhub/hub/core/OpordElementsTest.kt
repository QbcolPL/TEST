package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.io.File

/**
 * Elements of the order switched off in the Builder (HiddenItems in opord.json, December 2026). The Builder sends them
 * with empty fields, so they disappear by themselves; the channel block also needs the list, because the phone adds the
 * side's channels from the package to it.
 */
class OpordElementsTest {

    private fun order(hidden: String, signals: String = "\"ChallengeAndPassword\": \"GROM - BŁYSK\"") = Json.parseObject(
        """
        {
          "EventName": "Operacja Wilk", "TargetFaction": "BLUFOR",
          $hidden
          "Days": [
            { "DayTitle": "Dzień 1", "IncludeInExport": true, "DateIso": "2027-02-13",
              "CommandersIntent": "Działamy zespołowo.", "SyncedCommsMatrixSummary": "", $signals }
          ]
        }
        """.trimIndent()
    )

    private fun signals(opord: Opord) = opord.days[0].sections.firstOrNull { it.number == "4" }

    @Test
    fun theChannelBlockStaysWithoutTheList() {
        val section = signals(OpordParser.parse(order("")))!!
        assertTrue(section.blocks.any { it is OpordBlock.ChannelTable })
    }

    @Test
    fun aHiddenChannelBlockIsSkipped() {
        val opord = OpordParser.parse(order("\"HiddenItems\": [\"signals.channels\", \" signals.sarneg \"],"))
        val section = signals(opord)!!
        assertFalse(section.blocks.any { it is OpordBlock.ChannelTable })
        assertEquals(listOf("E. Hasła rozpoznawcze"), section.blocks.map { it.label })
    }

    @Test
    fun aSectionWithEverythingHiddenIsGone() {
        val opord = OpordParser.parse(order("\"HiddenItems\": [\"signals.channels\"],", "\"ChallengeAndPassword\": \"\""))
        assertNull(signals(opord))
        assertTrue(opord.days[0].sections.any { it.number == "3" })
    }

    @Test
    fun theListIsReadTrimmedAndWithoutEmptyKeys() {
        val root = Json.parseObject("""{ "HiddenItems": [" signals.channels ", "", "annex.map"] }""")
        assertEquals(setOf("signals.channels", "annex.map"), OpordParser.hiddenItems(root))
        assertTrue(OpordParser.hiddenItems(Json.parseObject("{}")).isEmpty())
    }

    @Test
    fun theChannelKeyIsTheBuildersKey() {
        val elements = findUp("apps/builder/FieldTakHub.Builder/Services/OpordElements.cs")
        assumeTrue("Builder sources not next to the app", elements != null)
        val builder = elements!!.readText()
        assertTrue(builder.contains("public const string Channels = \"" + OpordParser.CHANNELS_ELEMENT + "\";"))
        assertTrue(builder.contains("public List<string> HiddenItems") || File(elements.parentFile, "OpordModels.cs").readText().contains("public List<string> HiddenItems"))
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
