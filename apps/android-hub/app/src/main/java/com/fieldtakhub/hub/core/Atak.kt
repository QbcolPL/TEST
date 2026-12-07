package com.fieldtakhub.hub.core

import java.io.ByteArrayOutputStream
import java.util.UUID
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

/**
 * ATAK integration points that need no ATAK SDK:
 *  - tak://com.atakmap.app/preference?key1=&type1=&value1=  (ATAK 5.1+, user confirms; cot_streams are blocked)
 *  - tak://com.atakmap.app/import?url=                        (ATAK downloads and imports a data package)
 *  - tak://com.atakmap.app/enroll?host=&username=&token=      (server enrollment link from OpenTAK Server)
 *  - data packages (MANIFEST/manifest.xml + .pref) for the server connection.
 */
object Atak {
    const val CIV_PACKAGE = "com.atakmap.app.civ"
    val PACKAGE_CANDIDATES = listOf("com.atakmap.app.civ", "com.atakmap.app.mil", "com.atakmap.app")
    val DEEP_LINK_MIN = Version(listOf(5, 1))

    /** ATAK team: locationTeam value, Polish name and the colour ATAK draws it with (Icon2525cIconAdapter.teamToColor). */
    data class TeamColor(val name: String, val label: String, val rgb: Int)

    /** The 14 teams of ATAK (res/values/arrays.xml, squad_values), in ATAK's order. Builder: AtakTeamSpec.Teams. */
    val TEAM_COLORS = listOf(
        TeamColor("White", "Biały", 0xFFFFFF), TeamColor("Yellow", "Żółty", 0xFFFF00),
        TeamColor("Orange", "Pomarańczowy", 0xFF7700), TeamColor("Magenta", "Fuksja", 0xFF00FF),
        TeamColor("Red", "Czerwony", 0xFF0000), TeamColor("Maroon", "Bordowy", 0x7F0000),
        TeamColor("Purple", "Fioletowy", 0x7F007F), TeamColor("Dark Blue", "Granatowy", 0x00007F),
        TeamColor("Blue", "Niebieski", 0x0000FF), TeamColor("Cyan", "Cyjan", 0x00FFFF),
        TeamColor("Teal", "Morski", 0x007F7F), TeamColor("Green", "Zielony", 0x00FF00),
        TeamColor("Dark Green", "Ciemnozielony", 0x007F00), TeamColor("Brown", "Brązowy", 0xA0714F)
    )

    /** ATAK's spelling of a team name ("dark blue" → "Dark Blue"), or null for anything ATAK does not know. */
    fun canonicalTeam(value: String?): String? {
        val v = value?.trim().orEmpty()
        return TEAM_COLORS.firstOrNull { it.name.equals(v, ignoreCase = true) }?.name
    }

    /** "Niebieski (Blue)" for the user; an unknown value as it is. */
    fun teamLabel(team: String?): String {
        val t = TEAM_COLORS.firstOrNull { it.name.equals(team?.trim(), ignoreCase = true) } ?: return team.orEmpty()
        return "${t.label} (${t.name})"
    }

    fun parseHexColor(hex: String?): Int? {
        val h = hex?.trim()?.removePrefix("#") ?: return null
        val six = when (h.length) {
            6 -> h
            8 -> h.substring(2)
            3 -> h.map { "$it$it" }.joinToString("")
            else -> return null
        }
        return six.toIntOrNull(16)
    }

    /** OKLab lightness, chroma and hue angle (degrees) of an sRGB colour. */
    private class Lch(val l: Double, val c: Double, val h: Double)

    private fun linear(channel: Int): Double {
        val c = channel / 255.0
        return if (c <= 0.04045) c / 12.92 else Math.pow((c + 0.055) / 1.055, 2.4)
    }

    private fun lch(rgb: Int): Lch {
        val r = linear((rgb shr 16) and 0xFF)
        val g = linear((rgb shr 8) and 0xFF)
        val b = linear(rgb and 0xFF)
        val l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
        val m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
        val s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
        val lightness = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s
        val a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s
        val bb = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s
        var h = Math.atan2(bb, a) * 180.0 / Math.PI
        if (h < 0) h += 360.0
        return Lch(lightness, Math.sqrt(a * a + bb * bb), h)
    }

    /** Below this OKLab chroma a colour counts as grey: ATAK has no grey or black team, so it gets White. */
    private const val NEUTRAL_CHROMA = 0.035

    /**
     * Reference shades of each team (White apart): the colour ATAK draws, then shades people usually pick for that
     * colour. ATAK's own colours are pure (#0000FF, #00007F), while a "blue" side is rather #2684FF — compared with
     * ATAK's colours alone, a typical side colour often landed in the dark variant or a neighbouring hue.
     * Builder: AtakTeamSpec — the same list and rule.
     */
    private val TEAM_REFERENCES: List<Pair<String, Lch>> = listOf(
        "Yellow" to listOf(0xFFFF00, 0xFFEB3B, 0xF1C40F),
        "Orange" to listOf(0xFF7700, 0xFF9800, 0xE67E22),
        "Magenta" to listOf(0xFF00FF, 0xE84393),
        "Red" to listOf(0xFF0000, 0xF44336, 0xE74C3C),
        "Maroon" to listOf(0x7F0000, 0x8E1B1B),
        "Purple" to listOf(0x7F007F, 0x9C27B0, 0x8E44AD),
        "Dark Blue" to listOf(0x00007F, 0x0D47A1, 0x1A237E),
        "Blue" to listOf(0x0000FF, 0x2196F3, 0x2684FF),
        "Cyan" to listOf(0x00FFFF, 0x00BCD4),
        "Teal" to listOf(0x007F7F, 0x009688),
        "Green" to listOf(0x00FF00, 0x4CAF50, 0x2ECC71),
        "Dark Green" to listOf(0x007F00, 0x1B5E20, 0x2E7D32),
        "Brown" to listOf(0xA0714F, 0x795548, 0x8B4513)
    ).flatMap { (team, shades) -> shades.map { team to lch(it) } }

    /**
     * ATAK team (locationTeam) for a side colour from Builder, for packages without AtakTeam (Builder before
     * December 2026). Grey → White; otherwise the team of the closest reference shade in OKLCh: hue first
     * (2 × difference / 180°), then lightness, then half the chroma difference.
     */
    fun nearestTeam(hex: String?): String? {
        val rgb = parseHexColor(hex) ?: return null
        val c = lch(rgb)
        if (c.c < NEUTRAL_CHROMA) return "White"
        var best: String? = null
        var bestScore = Double.MAX_VALUE
        for ((team, t) in TEAM_REFERENCES) {
            var dh = Math.abs(c.h - t.h)
            if (dh > 180.0) dh = 360.0 - dh
            val score = 2.0 * dh / 180.0 + Math.abs(c.l - t.l) + 0.5 * Math.abs(c.c - t.c)
            if (score < bestScore) {
                bestScore = score
                best = team
            }
        }
        return best
    }

    fun preferenceUri(settings: List<AtakSetting>): String {
        val sb = StringBuilder("tak://com.atakmap.app/preference?")
        settings.forEachIndexed { i, s ->
            val n = i + 1
            if (i > 0) sb.append('&')
            sb.append("key").append(n).append('=').append(Codec.percentEncode(s.key))
            sb.append("&type").append(n).append('=').append(s.type)
            sb.append("&value").append(n).append('=').append(Codec.percentEncode(s.value))
        }
        return sb.toString()
    }

    fun importUri(url: String): String = "tak://com.atakmap.app/import?url=" + Codec.percentEncode(url)

    /** Content-Type for files ATAK does not recognise by type: ATAK adds no extension and keeps the file's name. */
    const val UNKNOWN_TYPE = "application/x-fieldtakhub"

    /**
     * Content-Type of a file ATAK downloads through [importUri]. ATAK names the download after the last part of the
     * URL and appends the extension of the first type in its own table (ResourceFile.MIMEType) whose Content-Type
     * matches, unless the name already ends with it (ImportFileDownloader). So each file goes either as the type ATAK
     * maps back to the file's own extension, or as a type ATAK does not know:
     *  - application/zip as "punkty_taktyczne.gpx" arrived as "punkty_taktyczne.gpx.zip" (1.1.0),
     *  - application/octet-stream is GML for ATAK (listed before GPX) and gave "punkty_taktyczne.gpx.gml" (1.1.1);
     * ATAK refused both as unsupported files. Data packages (.dpk) keep application/zip: ATAK names them .dpk.zip and
     * imports them as zip data packages, as before. ATAK compares the extension case-sensitively, so "TRASA.GPX" goes
     * as an unknown type (sent as GPX it would become "TRASA.GPX.gpx"); ATAK's importers ignore the case.
     */
    fun downloadType(name: String): String = when {
        name.endsWith(".zip", ignoreCase = true) || name.endsWith(".dpk", ignoreCase = true) -> "application/zip"
        name.endsWith(".gpx") -> "application/gpx+xml"
        name.endsWith(".kml") -> "application/vnd.google-earth.kml+xml"
        name.endsWith(".kmz") -> "application/vnd.google-earth.kmz"
        else -> UNKNOWN_TYPE
    }

    fun isEnrollUri(text: String?): Boolean {
        val t = text?.trim() ?: return false
        if (!t.startsWith("tak://com.atakmap.app/enroll", ignoreCase = true)) return false
        val q = Codec.parseQuery(t.substringAfter('?', ""))
        return !q["host"].isNullOrBlank() && !q["username"].isNullOrBlank() && !q["token"].isNullOrBlank()
    }

    fun enrollHost(text: String?): String? =
        text?.let { Codec.parseQuery(it.substringAfter('?', ""))["host"] }

    /** Callsign and team colour; [team] is the package's team (HubPackage.resolvedAtakTeam). */
    fun identitySettings(callsign: String, team: String?): List<AtakSetting> {
        val out = ArrayList<AtakSetting>()
        if (callsign.isNotBlank()) out += AtakSetting("locationCallsign", "string", callsign, "Callsign")
        canonicalTeam(team)?.let { out += AtakSetting("locationTeam", "string", it, "Kolor zespołu") }
        return out
    }

    private val REPORTING_KEYS = linkedMapOf(
        "locationReportingStrategy" to "Strategia raportowania",
        "constantReportingRateReliable" to "Stałe: serwer (s)",
        "constantReportingRateUnreliable" to "Stałe: sieć mesh/UDP (s)",
        "dynamicReportingRateMinReliable" to "Dynamiczne: min. serwer (s)",
        "dynamicReportingRateMaxReliable" to "Dynamiczne: maks. serwer (s)",
        "dynamicReportingRateMinUnreliable" to "Dynamiczne: min. mesh (s)",
        "dynamicReportingRateMaxUnreliable" to "Dynamiczne: maks. mesh (s)",
        "dynamicReportingRateStationaryReliable" to "Postój: serwer (s)",
        "dynamicReportingRateStationaryUnreliable" to "Postój: mesh (s)"
    )

    private val BOOLEAN_KEYS = linkedMapOf(
        "dispatchLocationCotExternal" to "Wysyłaj pozycję na zewnątrz",
        "enableNonStreamingConnections" to "Połączenia bez strumienia (mesh)"
    )

    /** Explicit values from a v2.4 tactical_config.json "atak" block. Zero or negative rates are skipped. */
    fun reportingFromConfig(atak: JsonObj): List<AtakSetting> {
        val out = ArrayList<AtakSetting>()
        for ((key, label) in REPORTING_KEYS) {
            val raw = atak.str(key)?.trim() ?: continue
            if (key == "locationReportingStrategy") {
                val v = when (raw.lowercase()) { "dynamic" -> "Dynamic"; "constant" -> "Constant"; else -> null } ?: continue
                out += AtakSetting(key, "string", v, label)
            } else {
                val n = raw.toDoubleOrNull()?.toLong() ?: continue
                if (n > 0) out += AtakSetting(key, "string", n.toString(), label)
            }
        }
        for ((key, label) in BOOLEAN_KEYS) {
            val b = atak.bool(key) ?: continue
            out += AtakSetting(key, "boolean", b.toString(), label)
        }
        return out
    }

    /**
     * v3.0 packages carry only profile names (PliProfile / MeshProfile), not numbers.
     * These are the values the app applies for them; they are shown to the user before injection.
     */
    fun reportingFromProfiles(pliProfile: String?, meshProfile: String?): List<AtakSetting> {
        val out = ArrayList<AtakSetting>()
        when (pliProfile?.trim()?.lowercase()) {
            null, "" -> Unit
            "dynamic", "dynrate", "dynamicrate" -> {
                out += AtakSetting("locationReportingStrategy", "string", "Dynamic", "Strategia raportowania")
                out += AtakSetting("dynamicReportingRateMinReliable", "string", "2", "Dynamiczne: min. serwer (s)")
                out += AtakSetting("dynamicReportingRateMaxReliable", "string", "20", "Dynamiczne: maks. serwer (s)")
            }
            else -> {
                out += AtakSetting("locationReportingStrategy", "string", "Constant", "Strategia raportowania")
                out += AtakSetting("constantReportingRateReliable", "string", "5", "Stałe: serwer (s)")
                out += AtakSetting("constantReportingRateUnreliable", "string", "15", "Stałe: sieć mesh/UDP (s)")
            }
        }
        if (meshProfile?.trim()?.lowercase() == "stationarymesh") {
            out += AtakSetting("dynamicReportingRateStationaryUnreliable", "string", "30", "Postój: mesh (s)")
        }
        return out
    }

    /** Server connection as an ATAK data package, same content Builder's MissionPackageBuilder writes. */
    fun serverDataPackage(server: ServerInfo, packageName: String): ByteArray {
        val pref = buildString {
            append("<?xml version='1.0' encoding='UTF-8' standalone='yes'?>\n")
            append("<preferences>\n")
            append("  <preference version=\"1\" name=\"cot_streams\">\n")
            append(entry("count", "Integer", "1"))
            append(entry("description0", "String", server.name.ifBlank { "TAK Server" }))
            append(entry("enabled0", "Boolean", "true"))
            append(entry("connectString0", "String", "${server.host}:${server.cotPort}:ssl"))
            append(entry("useAuth0", "Boolean", "true"))
            append(entry("enrollForCertificateWithTrust0", "Boolean", "true"))
            append("  </preference>\n")
            append("</preferences>\n")
        }
        return dataPackage(packageName, mapOf("server.pref" to pref.toByteArray(Charsets.UTF_8)))
    }

    /** Preferences as a data package, for ATAK older than 5.1 (no preference deep link). */
    fun preferenceDataPackage(settings: List<AtakSetting>, packageName: String, atakPackage: String): ByteArray {
        val pref = buildString {
            append("<?xml version='1.0' encoding='UTF-8' standalone='yes'?>\n")
            append("<preferences>\n")
            append("  <preference version=\"1\" name=\"").append(xml(atakPackage)).append("_preferences\">\n")
            for (s in settings) {
                val cls = when (s.type) { "boolean" -> "Boolean"; "int" -> "Integer"; "long" -> "Long"; else -> "String" }
                append(entry(s.key, cls, s.value))
            }
            append("  </preference>\n")
            append("</preferences>\n")
        }
        return dataPackage(packageName, mapOf("fieldtakhub.pref" to pref.toByteArray(Charsets.UTF_8)))
    }

    private fun entry(key: String, cls: String, value: String) =
        "    <entry key=\"${xml(key)}\" class=\"class java.lang.$cls\">${xml(value)}</entry>\n"

    private fun xml(s: String) = s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace("\"", "&quot;").replace("'", "&apos;")

    fun dataPackage(name: String, files: Map<String, ByteArray>): ByteArray {
        val manifest = buildString {
            append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n")
            append("<MissionPackageManifest version=\"2\">\n")
            append("  <Configuration>\n")
            append("    <Parameter name=\"uid\" value=\"").append(UUID.randomUUID()).append("\"/>\n")
            append("    <Parameter name=\"name\" value=\"").append(xml(name)).append("\"/>\n")
            append("    <Parameter name=\"onReceiveDelete\" value=\"true\"/>\n")
            append("  </Configuration>\n")
            append("  <Contents>\n")
            for (f in files.keys) append("    <Content ignore=\"false\" zipEntry=\"").append(xml(f)).append("\"/>\n")
            append("  </Contents>\n")
            append("</MissionPackageManifest>\n")
        }
        val bos = ByteArrayOutputStream()
        ZipOutputStream(bos).use { zip ->
            zip.putNextEntry(ZipEntry("MANIFEST/manifest.xml"))
            zip.write(manifest.toByteArray(Charsets.UTF_8))
            zip.closeEntry()
            for ((path, bytes) in files) {
                zip.putNextEntry(ZipEntry(path))
                zip.write(bytes)
                zip.closeEntry()
            }
        }
        return bos.toByteArray()
    }
}
