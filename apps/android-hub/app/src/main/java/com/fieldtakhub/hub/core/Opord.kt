package com.fieldtakhub.hub.core

import java.time.LocalDate
import java.time.OffsetDateTime
import java.util.Locale

/** Operation order (OPORD) as written by Builder's OPORD engine (opord.json, PascalCase keys). */
data class OpordCodeword(val word: String, val letter: String, val digit: String, val duress: String)

/** One row of „F. Skład oddziału”: operator or team, both roles joined, weapon and gear. */
data class OpordRosterRow(val callsign: String, val role: String, val gear: String)

/** One radio channel of the day, the columns of Builder's table „A. Kanały łączności”. */
data class OpordChannel(val role: String, val band: String, val frequency: String, val tone: String)

/** One row of „Załącznik 1. Role drużynowe”: role, duties, duty mode. */
data class OpordRole(val name: String, val duties: String, val dutyMode: String)

/** SARNEG key the way Builder checks it: ten letters over the digits 0–9 and a note when the key is wrong. */
data class SarnegKey(val word: String, val letters: String, val valid: Boolean, val note: String)

/**
 * One item of an OPORD section, in the order of Builder's printout (opord.html).
 * Labels carry Builder's letters („A. Obszar zainteresowania”), so the phone and the paper read the same.
 */
sealed class OpordBlock {
    abstract val label: String

    data class Para(override val label: String, val value: String) : OpordBlock()
    data class Task(override val label: String, val value: String) : OpordBlock()
    /** Rows come from [OpordDay.channelRows]: the day's own table, the side's channels from the package, or the three fields. */
    data class ChannelTable(override val label: String, val summary: String) : OpordBlock()
    data class CodewordTable(override val label: String, val rows: List<OpordCodeword>) : OpordBlock()
    data class SarnegTable(override val label: String, val key: SarnegKey) : OpordBlock()
    data class RosterTable(override val label: String, val rows: List<OpordRosterRow>) : OpordBlock()
    data class RoleTable(override val label: String, val rows: List<OpordRole>) : OpordBlock()
    data class MapAnnex(override val label: String, val title: String, val notes: String) : OpordBlock()
}

/** Section of the order: number „1”…„5” or empty for the annexes, title as in Builder („Łączność i sygnały”). */
data class OpordSection(val number: String, val title: String, val blocks: List<OpordBlock>) {
    /** Builder's heading: „4. ŁĄCZNOŚĆ I SYGNAŁY”, „ZAŁĄCZNIKI”. */
    val heading: String get() = if (number.isEmpty()) title.uppercase(Locale.ROOT) else number + ". " + title.uppercase(Locale.ROOT)
}

data class OpordDay(
    val title: String,
    val dateIso: String,
    val classification: String,
    val operationNumber: String,
    val dtg: String,
    val locationName: String,
    val lat: Double?,
    val lon: Double?,
    val mission: String,
    val schedule: String,
    val primaryFreq: String,
    val backupFreq: String,
    val hqFreq: String,
    val primaryChannel: String,
    val alternateChannel: String,
    val hqChannel: String,
    val commsSummary: String,
    val customChannelsTable: String,
    val metoc: List<Pair<String, String>>,
    val sections: List<OpordSection>,
    val codewords: List<OpordCodeword>,
    val challenge: String,
    val sarneg: String,
    val targetCodeNames: String,
    val roster: List<OpordRosterRow>,
    val mapNotes: String,
    val secret: Boolean = false,
    val issuingHq: String = "",
    val mapReferences: String = "",
    val metocSource: String = "",
    /** The day's own channel table (Builder: „Własna tabela kanałów dnia”); empty = the side's channels. */
    val channels: List<OpordChannel> = emptyList(),
    val roles: List<OpordRole> = emptyList(),
    val annex3: Boolean = false,
    val annex3Title: String = ""
) {
    /** „Dzień 1 · ndz 29.11” — the label of Builder's day bar. */
    val chip: String get() = OpordDates.chip(title, dateIso)

    /** „niedziela 29.11.2026”, empty without a date. */
    val longDate: String get() = OpordDates.longDate(dateIso)

    /** First line of Builder's printout: „JAWNE — DZIEŃ 1 (29.11.2026)”. */
    val banner: String get() {
        val date = OpordDates.dateText(dateIso)
        val head = listOf(classification.trim(), title.trim().uppercase(Locale.ROOT)).filter { it.isNotEmpty() }.joinToString(" — ")
        return if (date.isEmpty()) head else "$head ($date)"
    }

    /** The day's own table, then the side's channels from the package, then the three fields Builder fills from them. */
    fun channelRows(sideChannels: List<VoiceChannel>): List<OpordChannel> = when {
        channels.isNotEmpty() -> channels
        sideChannels.isNotEmpty() -> sideChannels.map { OpordChannel(it.role, it.band, it.frequency, it.tone) }
        else -> listOf(
            Triple("Główna", primaryFreq, primaryChannel),
            Triple("Zapasowa", backupFreq, alternateChannel),
            Triple("HQ", hqFreq, hqChannel)
        ).filter { it.second.isNotBlank() || it.third.isNotBlank() }
            .map { (label, freq, channel) -> OpordChannel(channel.ifBlank { label }, "", freq, "") }
    }
}

/**
 * One change of a FRAGO (Builder: OpordFragoChange): the day, the section 0–6 (0 = day header, 1–5 = sections,
 * 6 = annexes), the item named as on the printout („A. Kanały łączności”, „Rejon”) and the old and new value when both are short.
 */
data class OpordFragoChange(
    val day: String,
    val dateIso: String,
    val section: Int,
    val item: String,
    val old: String,
    val new: String
) {
    /** Both values empty: a long text changed and the phone only marks the item. */
    val hasValues: Boolean get() = old.isNotEmpty() || new.isNotEmpty()

    /** „446.00625 MHz → 446.03125 MHz”; an empty side is „—”. */
    val valueText: String get() = old.ifEmpty { "—" } + " → " + new.ifEmpty { "—" }

    /** „Dzień 1 · Rejon: Poligon → Las” — one line of the FRAGO bar. */
    val line: String get() = listOf(day, item).filter { it.isNotBlank() }.joinToString(" · ") + if (hasValues) ": $valueText" else ""
}

/**
 * FRAGO — the change of the order Builder issued during the game (opord.json „Frago”, docs/FRAGO.md): number, time,
 * the organizer's sentence and the changes. The phone only shows it: there is nothing to confirm.
 */
data class OpordFrago(val number: Int, val issuedAt: String, val summary: String, val changes: List<OpordFragoChange>) {
    /** Changes of [day]: the same day name and, when both have one, the same date. */
    fun changesFor(day: OpordDay): List<OpordFragoChange> = changes.filter { matches(it, day) }

    /** „FRAGO nr 2 · 13:20” when issued [today], „FRAGO nr 2 · 14.02 13:20” on another day. */
    fun title(today: LocalDate): String {
        val time = try { OffsetDateTime.parse(issuedAt.trim()) } catch (e: Exception) { null }
        val text = when {
            time == null -> ""
            time.toLocalDate() == today -> String.format(Locale.ROOT, "%02d:%02d", time.hour, time.minute)
            else -> String.format(Locale.ROOT, "%02d.%02d %02d:%02d", time.dayOfMonth, time.monthValue, time.hour, time.minute)
        }
        return "FRAGO nr $number" + if (text.isEmpty()) "" else " · $text"
    }

    companion object {
        /** Section number of a change for the phone's section: „1”…„5”, the annexes („”) are 6. */
        fun sectionIndex(section: OpordSection): Int = section.number.toIntOrNull() ?: 6

        private fun matches(c: OpordFragoChange, day: OpordDay): Boolean {
            if (!c.day.trim().equals(day.title.trim(), ignoreCase = true)) return false
            return c.dateIso.isBlank() || day.dateIso.isBlank() || c.dateIso.trim() == day.dateIso.trim()
        }
    }
}

data class Opord(
    val eventName: String,
    val faction: String,
    val operationNumber: String,
    val days: List<OpordDay>,
    /** The last FRAGO of the side (Builder 2.2), null when the order has not changed since it was issued. */
    val frago: OpordFrago? = null
) {
    val codewords: List<OpordCodeword> get() = days.flatMap { it.codewords }.distinct()

    /** The day of [today]; before the event the first coming day, after it the last one; without dates the first. */
    fun dayIndexFor(today: LocalDate): Int {
        val dated = days.mapIndexedNotNull { i, d -> OpordDates.parse(d.dateIso)?.let { i to it } }
        if (dated.isEmpty()) return 0
        dated.firstOrNull { it.second == today }?.let { return it.first }
        dated.filter { it.second.isAfter(today) }.minByOrNull { it.second }?.let { return it.first }
        return dated.maxByOrNull { it.second }!!.first
    }
}

/** Column and field names of Builder's printout, reused on the phone; OpordTest checks them against OpordExport.cs. */
object OpordColumns {
    const val CHANNEL_ROLE = "Rola kanału"
    const val BAND = "Pasmo"
    const val FREQUENCY = "Częstotliwość / kanał"
    const val TONE = "Ton / kod"
    const val CODEWORD = "Słowo kodowe"
    const val LETTER = "Litera"
    const val DIGIT = "Cyfra"
    const val DURESS = "Słowo alarmowe"
    const val OPERATOR = "Operator / zespół"
    const val ROLE_1 = "Rola 1"
    const val ROLE_2 = "Rola 2"
    const val GEAR = "Broń i sprzęt"
    const val ROLE = "Rola"
    const val DUTIES = "Obowiązki"
    const val DUTY_MODE = "Zajęcie"
    const val HQ = "Sztab"
    const val AREA = "Rejon"
    const val MAPS = "Mapy"
    const val WEATHER = "Pogoda i światło"
    const val SCHEDULE = "Harmonogram dnia"

    val all = listOf(
        CHANNEL_ROLE, BAND, FREQUENCY, TONE, CODEWORD, LETTER, DIGIT, DURESS, OPERATOR, ROLE_1, ROLE_2, GEAR,
        ROLE, DUTIES, DUTY_MODE, HQ, AREA, MAPS, WEATHER, SCHEDULE
    )
}

/** Dates the way Builder writes them (OpordScreenSpec): 29.11.2026, „niedziela 29.11.2026”, „Dzień 1 · ndz 29.11”. */
object OpordDates {
    private val shortDays = arrayOf("pon", "wt", "śr", "czw", "pt", "sob", "ndz")
    private val longDays = arrayOf("poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota", "niedziela")
    private val iso = Regex("^\\d{4}-\\d{2}-\\d{2}$")

    fun parse(text: String?): LocalDate? {
        val t = text?.trim().orEmpty()
        if (!iso.matches(t)) return null
        return try { LocalDate.parse(t) } catch (e: Exception) { null }
    }

    fun dateText(text: String): String =
        parse(text)?.let { String.format(Locale.ROOT, "%02d.%02d.%04d", it.dayOfMonth, it.monthValue, it.year) } ?: text.trim()

    fun longDate(text: String): String =
        parse(text)?.let { longDays[it.dayOfWeek.value - 1] + " " + dateText(text) } ?: ""

    fun chip(title: String, text: String): String {
        val name = title.trim().ifEmpty { "Dzień" }
        val date = parse(text) ?: return name
        return name + " · " + shortDays[date.dayOfWeek.value - 1] + " " + String.format(Locale.ROOT, "%02d.%02d", date.dayOfMonth, date.monthValue)
    }
}

/** Builder's SARNEG check (OpordScreenSpec.Sarneg + SarnegDictionaryService.NormalizePolishChars), same notes. */
object SarnegRules {
    fun normalize(text: String?): String = (text ?: "").uppercase(Locale.ROOT).map {
        when (it) {
            'Ą' -> 'A'; 'Ć' -> 'C'; 'Ę' -> 'E'; 'Ł' -> 'L'; 'Ń' -> 'N'; 'Ó' -> 'O'; 'Ś' -> 'S'; 'Ź', 'Ż' -> 'Z'
            else -> it
        }
    }.joinToString("")

    fun key(word: String?): SarnegKey {
        val clean = normalize(word).trim()
        val letters = if (clean.length >= 10) clean.substring(0, 10) else clean.padEnd(10, '·')
        val (valid, note) = when {
            clean.isEmpty() -> false to "wpisz 10 różnych liter albo wylosuj klucz"
            !clean.all { it.isLetter() } -> false to "same litery, bez spacji i cyfr"
            clean.length != 10 -> false to "wpisano ${clean.length} z 10 liter"
            else -> {
                val repeated = clean.groupBy { it }.filter { it.value.size > 1 }.keys.map { it.toString() }
                if (repeated.isNotEmpty()) false to "litery się powtarzają: " + repeated.joinToString(", ")
                else true to "10 różnych liter"
            }
        }
        return SarnegKey(word?.trim().orEmpty(), letters, valid, note)
    }
}

object OpordParser {
    /** Builder's section titles; the test OpordTest checks they are still in Builder's OpordExport/OpordScreenSpec. */
    val sectionTitles = listOf("Sytuacja", "Misja", "Wykonanie", "Łączność i sygnały", "Logistyka", "Załączniki")

    /** opord.json (OpordParagraphModel). Days that are excluded from export are skipped. */
    fun parse(root: JsonObj): Opord {
        val event = root.text("EventName", "eventName")
        val faction = root.text("TargetFaction", "targetFaction", "faction")
        val dayObjs = root.objects("Days", "days").filter { it.bool("IncludeInExport", "includeInExport") != false }
        val days = if (dayObjs.isEmpty()) listOf(day(root, root, 0)) else dayObjs.mapIndexed { i, d -> day(d, root, i) }
        val opNumber = days.firstOrNull()?.operationNumber?.ifBlank { null } ?: root.text("OperationNumber", "operationNumber")
        return Opord(event, faction, opNumber, days, frago(root))
    }

    /** FRAGO of the order (Builder 2.2, docs/FRAGO.md); none without a number above 0. */
    fun frago(root: JsonObj): OpordFrago? {
        val f = root.obj("Frago", "frago") ?: return null
        val number = f.int("Number", "number") ?: return null
        if (number <= 0) return null
        val changes = f.objects("Changes", "changes").map {
            OpordFragoChange(
                day = it.text("Day", "day"),
                dateIso = it.text("DateIso", "dateIso"),
                section = it.int("Section", "section") ?: 0,
                item = it.text("Item", "item"),
                old = it.text("Old", "old"),
                new = it.text("New", "new")
            )
        }.filter { it.item.isNotBlank() }
        return OpordFrago(number, f.text("IssuedAt", "issuedAt"), f.text("Summary", "summary"), changes)
    }

    fun looksLikeOpord(root: JsonObj): Boolean =
        root.has("Days", "MissionWho", "OperationNumber", "CommandersIntent") && !root.has("RequiredPackages", "schemaVersion")

    /** Minimal OPORD from the OpordSummary block of a v3.0 config. */
    fun fromSummary(summary: JsonObj, event: String, faction: String): Opord {
        val lat = summary.double("locationLat")
        val lon = summary.double("locationLon")
        val metoc = listOfNotNull(
            pair("Warunki", summary.text("weatherCondition")),
            pair("Temperatura", summary.text("temperature")),
            pair("Wiatr", summary.text("wind")),
            pair("Słońce", summary.text("sunTimes")),
            pair("Księżyc", summary.text("moonPhase"))
        )
        val mission = summary.text("missionStatement")
        val challenge = summary.text("challengePassword")
        val sarneg = summary.text("sarnegKey")
        val sections = listOfNotNull(
            section("2", "Misja", task("B. Zadanie główne", mission)),
            section("4", "Łączność i sygnały", para("E. Hasła rozpoznawcze", challenge),
                if (sarneg.isBlank()) null else OpordBlock.SarnegTable("D. Klucz SARNEG", SarnegRules.key(sarneg)))
        )
        val day = OpordDay(
            title = "Dzień 1",
            dateIso = summary.text("operationDate"),
            classification = "",
            operationNumber = summary.text("operationNumber"),
            dtg = "",
            locationName = summary.text("locationName"),
            lat = lat,
            lon = lon,
            mission = mission,
            schedule = "",
            primaryFreq = "", backupFreq = "", hqFreq = "",
            primaryChannel = "", alternateChannel = "", hqChannel = "",
            commsSummary = "", customChannelsTable = "",
            metoc = metoc,
            sections = sections,
            codewords = emptyList(),
            challenge = challenge,
            sarneg = sarneg,
            targetCodeNames = "",
            roster = emptyList(),
            mapNotes = ""
        )
        return Opord(event, faction, day.operationNumber, listOf(day))
    }

    private fun pair(label: String, value: String): Pair<String, String>? =
        if (value.isBlank() || value == "-") null else label to value

    private fun para(label: String, value: String): OpordBlock? =
        if (value.isBlank() || value == "-") null else OpordBlock.Para(label, value)

    private fun task(label: String, value: String): OpordBlock? =
        if (value.isBlank() || value == "-") null else OpordBlock.Task(label, value)

    private fun section(number: String, title: String, vararg blocks: OpordBlock?): OpordSection? {
        val kept = blocks.filterNotNull()
        return if (kept.isEmpty()) null else OpordSection(number, title, kept)
    }

    private fun isEmptyLink(value: String): Boolean {
        val t = value.trim().lowercase(Locale.ROOT)
        return t == "https://" || t == "http://"
    }

    /** Builder (grudzień 2026): element rozkazu „A. Kanały łączności” wyłączony ptaszkiem w rozkazie strony. */
    const val CHANNELS_ELEMENT = "signals.channels"

    /**
     * Elementy rozkazu wyłączone ptaszkiem w Builderze (HiddenItems w opord.json, klucze jak „signals.sarneg”).
     * Builder wysyła je z pustymi polami, więc znikają same; lista jest potrzebna tylko tam, gdzie telefon dokłada
     * coś z paczki — kanały strony w bloku „A. Kanały łączności”.
     */
    fun hiddenItems(root: JsonObj): Set<String> =
        root.strings("HiddenItems").map { it.trim() }.filter { it.isNotEmpty() }.toSet()

    private fun day(d: JsonObj, root: JsonObj, index: Int): OpordDay {
        val hidden = hiddenItems(root)
        fun v(vararg keys: String): String {
            val own = d.text(*keys)
            if (own.isNotBlank() && own != "-") return own
            val top = root.text(*keys)
            return if (top == "-") "" else top
        }

        val who = v("MissionWho")
        val what = v("MissionWhat")
        val whenText = v("MissionWhen")
        val where = v("MissionWhere")
        val why = v("MissionWhy")
        val composed = listOf(who, what, whenText, where, why).filter { it.isNotBlank() }.joinToString(" ")
        val mission = v("MissionFullStatement").ifBlank { if (composed.isBlank()) "" else composed.trimEnd('.') + "." }

        val metoc = listOfNotNull(
            pair("Warunki", v("MetocCondition").takeUnless { it.startsWith("Brak pobranego") }.orEmpty()),
            pair("Temperatura", v("MetocTemperature")),
            pair("Wiatr", v("MetocWind")),
            pair("Wilgotność", v("MetocHumidityPrecip")),
            pair("Słońce", v("MetocSunTimes")),
            pair("Księżyc", v("MetocMoonPhase")),
            pair("Skrót", v("MetocQuickSummary"))
        )

        val codewordObjs = d.objects("CodewordsTable").ifEmpty { root.objects("CodewordsTable") }
        val codewords = codewordObjs.map {
            OpordCodeword(it.text("CodeWord"), it.text("CodeLetter"), it.text("CodeDigit"), it.text("DuressWord"))
        }.filter { it.word.isNotBlank() || it.duress.isNotBlank() }

        val rosterEnabled = (d.bool("EnableSquadRosterTable") ?: root.bool("EnableSquadRosterTable")) != false
        val rosterObjs = if (rosterEnabled) d.objects("SquadRoster").ifEmpty { root.objects("SquadRoster") } else emptyList()
        val roster = rosterObjs.map {
            OpordRosterRow(
                it.text("Callsign", "OperatorOrTeam"),
                listOf(it.text("PrimaryRole"), it.text("SecondaryRole")).filter { s -> s.isNotBlank() }.joinToString(" / "),
                it.text("WeaponAndGear", "GearAndTasks")
            )
        }.filter { it.callsign.isNotBlank() || it.role.isNotBlank() || it.gear.isNotBlank() }

        val ownTable = d.bool("IncludeCustomChannelsTable") == true
        val channels = if (!ownTable) emptyList() else d.objects("CustomChannels").map {
            OpordChannel(it.text("RoleName"), it.text("BandType"), it.text("FreqMhz"), it.text("ToneOrCode"))
        }.filter { it.role.isNotBlank() || it.band.isNotBlank() || it.frequency.isNotBlank() || it.tone.isNotBlank() }
        val custom = if (ownTable) d.text("CustomChannelsTableText") else ""

        val rolesEnabled = (d.bool("EnableRolesAnnex") ?: root.bool("EnableRolesAnnex")) == true
        val roleObjs = if (rolesEnabled) d.objects("CustomRolesAnnex").ifEmpty { root.objects("CustomRolesAnnex") } else emptyList()
        val roles = roleObjs.map { OpordRole(it.text("RoleName"), it.text("Description"), it.text("DutyMode")) }
            .filter { it.name.isNotBlank() }

        val annex3 = d.bool("IncludeAnnex3Map") == true
        val annex3Title = if (annex3) d.text("Annex3MapTitle") else ""
        val mapNotes = if (annex3) d.text("Annex3MapNotes") else ""
        val sarneg = v("SarnegKeyWord10")
        val rules = v("GameRulesLink").let { if (isEmptyLink(it)) "" else it }

        val sections = listOfNotNull(
            section(
                "1", "Sytuacja",
                para("A. Obszar zainteresowania", v("AreaOfInterestPoiDesc")),
                para("B. Teren i pogoda", v("TerrainAndWeather")),
                para("C. Siły przeciwnika", v("EnemyForces")),
                para("D. Siły własne", v("FriendlyForces"))
            ),
            section(
                "2", "Misja",
                para("A. Opis fabularny", v("MissionLoreDesc")),
                task("B. Zadanie główne", mission),
                para("C. Zadania dodatkowe", v("AdditionalTasksSummary"))
            ),
            section(
                "3", "Wykonanie",
                para("A. Zamiar dowódcy", v("CommandersIntent")),
                para("B. Koncepcja działania", v("ConceptOfOperations")),
                para("C. Zadania pododdziałów", v("TasksToSubordinateUnits")),
                para("D. Koordynacja i ROE", v("CoordinatingAndRoe", "CoordinationMeasures")),
                para("E. Łańcuch dowodzenia", v("SuccessionOfCommand")),
                if (roster.isEmpty()) null else OpordBlock.RosterTable("F. Skład oddziału", roster)
            ),
            section(
                "4", "Łączność i sygnały",
                if (CHANNELS_ELEMENT in hidden) null else OpordBlock.ChannelTable("A. Kanały łączności", d.text("SyncedCommsMatrixSummary")),
                para("B. Kryptonimy obiektów", v("TargetCodeNames")),
                if (codewords.isEmpty()) null else OpordBlock.CodewordTable("C. Słowa kodowe", codewords),
                if (sarneg.isBlank()) null else OpordBlock.SarnegTable("D. Klucz SARNEG", SarnegRules.key(sarneg)),
                para("E. Hasła rozpoznawcze", v("ChallengeAndPassword")),
                para("F. Leczenie i respawn", v("MedevacRules"))
            ),
            section(
                "5", "Logistyka",
                para("A. Zaopatrzenie i styl wyposażenia", v("RespawnAndSupply")),
                para("B. Szpejlista", v("SquadGearChecklist")),
                para("C. Wyposażenie specjalne", v("SpecialEquipment")),
                para("D. Dojazd i parking", v("TravelAndParking")),
                para("E. Regulamin gry", rules)
            ),
            section(
                "", "Załączniki",
                if (roles.isEmpty()) null else OpordBlock.RoleTable("Załącznik 1. Role drużynowe", roles),
                para("Załącznik 2. Opracowanie zadań", v("Annex2TasksAnalysis")),
                if (!annex3) null else OpordBlock.MapAnnex("Załącznik 3. Mapa", annex3Title, mapNotes)
            )
        )

        return OpordDay(
            title = d.text("DayTitle").ifBlank { "Dzień ${index + 1}" },
            dateIso = v("DateIso", "OperationDateIso"),
            classification = v("Classification"),
            operationNumber = v("OperationNumber"),
            dtg = v("DtgIssued"),
            locationName = v("LocationName"),
            lat = d.double("LocationLat") ?: root.double("LocationLat"),
            lon = d.double("LocationLon") ?: root.double("LocationLon"),
            mission = mission,
            schedule = v("DaySpecificTasks"),
            primaryFreq = v("PrimaryRadioFreq"),
            backupFreq = v("BackupRadioFreq"),
            hqFreq = v("HqRadioFreq"),
            primaryChannel = d.text("PrimaryChannel"),
            alternateChannel = d.text("AlternateChannel"),
            hqChannel = d.text("HqChannel"),
            commsSummary = d.text("SyncedCommsMatrixSummary"),
            customChannelsTable = custom,
            metoc = metoc,
            sections = sections,
            codewords = codewords,
            challenge = v("ChallengeAndPassword"),
            sarneg = sarneg,
            targetCodeNames = v("TargetCodeNames"),
            roster = roster,
            mapNotes = mapNotes,
            secret = (d.bool("IsSecretClassification") ?: root.bool("IsSecretClassification")) == true,
            issuingHq = v("IssuingHq"),
            mapReferences = v("MapReferences"),
            metocSource = v("MetocSource"),
            channels = channels,
            roles = roles,
            annex3 = annex3,
            annex3Title = annex3Title
        )
    }

    /** Images embedded by Builder in opord.html (Annex 3 map) as data: URIs. */
    fun extractImages(html: String, maxImages: Int = 6): List<ByteArray> {
        val out = ArrayList<ByteArray>()
        var from = 0
        while (out.size < maxImages) {
            val start = html.indexOf("data:image/", from, ignoreCase = true)
            if (start < 0) break
            val marker = html.indexOf(";base64,", start, ignoreCase = true)
            if (marker < 0 || marker - start > 40) { from = start + 11; continue }
            val dataStart = marker + 8
            var end = dataStart
            while (end < html.length) {
                val c = html[end]
                if (c == '\'' || c == '"' || c == ')' || c == '>' || c == ' ') break
                end++
            }
            Codec.base64Decode(html.substring(dataStart, end))?.let { if (it.size > 64) out += it }
            from = end
        }
        return out
    }
}
