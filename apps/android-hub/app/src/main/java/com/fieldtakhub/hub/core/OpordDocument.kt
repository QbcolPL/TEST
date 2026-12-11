package com.fieldtakhub.hub.core

/**
 * The order document on the phone: opord.html from Builder, the A4 printout with the Annex 3 map.
 *
 * The app shows it with JavaScript off, and Android's WebView ignores window.print() anyway, so the document's own
 * button „Drukuj / zapisz jako PDF” (`onclick='window.print()'`) did nothing. [forViewer] turns that button into
 * a link to [PRINT_LINK]; the viewer opens Android's print dialog for it, where „Zapisz jako PDF” is one of the
 * printers. The file sent to other apps stays as Builder wrote it: in a browser its own button prints.
 */
object OpordDocument {
    const val PRINT_LINK = "fth-print:dokument"

    /**
     * Phone-to-phone sharing of an order imported alone: the order and its document under one address, laid out
     * like Builder's „Rozkaz przez Wi-Fi” (…/opord/<name>.json and …/opord/<name>.html). The receiving phone finds
     * the document next to the order by [NetRules.opordHtmlUrl] — app 1.1.0 and newer do that already.
     */
    const val SHARE_ORDER = "opord/rozkaz.json"
    const val SHARE_DOCUMENT = "opord/rozkaz.html"

    private val printButton = Regex(
        """<button\b([^>]*?)\s+onclick\s*=\s*(["'])\s*(?:javascript:\s*)?(?:window\.)?print\(\)\s*;?\s*\2([^>]*)>(.*?)</button\s*>""",
        setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL)
    )
    private val headEnd = Regex("""</head\s*>""", RegexOption.IGNORE_CASE)
    private const val LINK_STYLE =
        "<style>a[href=\"$PRINT_LINK\"]{display:inline-block;text-decoration:none;cursor:pointer}</style>"

    /** The document for the app's viewer: its print button works without JavaScript. Other documents stay as they are. */
    fun forViewer(html: String): String {
        var found = false
        val replaced = printButton.replace(html) { m ->
            found = true
            "<a href=\"$PRINT_LINK\"" + m.groupValues[1] + m.groupValues[3] + ">" + m.groupValues[4] + "</a>"
        }
        if (!found) return html
        val head = headEnd.find(replaced) ?: return LINK_STYLE + replaced
        return replaced.substring(0, head.range.first) + LINK_STYLE + replaced.substring(head.range.first)
    }

    fun isPrintLink(url: String?): Boolean = url != null && url.trim().startsWith("fth-print:", ignoreCase = true)

    /** Name of the print job; Android also suggests it as the PDF file name. */
    fun printName(eventName: String, faction: String): String {
        val text = listOf("OPORD", eventName.trim(), faction.trim()).filter { it.isNotEmpty() }.joinToString(" ")
        return text.replace(Regex("""[\\/:*?"<>|\p{Cntrl}]+"""), " ").replace(Regex("""\s+"""), " ").trim().take(80)
    }

    /** File of the document sent to other apps, e.g. OPORD_Operacja_Wilk_BLUFOR.html. */
    fun fileName(eventName: String, faction: String): String =
        safeName(listOf("OPORD", eventName, faction).filter { it.isNotBlank() }.joinToString("_"), "OPORD") + ".html"
}
