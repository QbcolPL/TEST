package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** The order document on the phone (app 1.1.3): Builder's print button works in the app's viewer, sharing keeps the document. */
class OpordDocumentTest {

    /** Head and button exactly as Builder writes them (OpordExport.Html). */
    private val builderHtml = "<!DOCTYPE html><html lang='pl'><head><meta charset='utf-8'/>\n" +
        "<title>OPORD Operacja Wilk (BLUFOR)</title>\n<style>\n" +
        ".no-print { margin-bottom: 12px; text-align: right; }\n" +
        ".btn-print { background: #102229; color: #1FE0C5; border: 2px solid #1FE0C5; padding: 8px 16px; font-weight: bold; cursor: pointer; border-radius: 6px; }\n" +
        "@media print { .no-print { display: none; } .day-page-break { border-top: none; margin-top: 0; padding-top: 0; } }\n" +
        "</style></head><body>\n" +
        "<div class='no-print'><button class='btn-print' onclick='window.print()'>🖨️ Drukuj / zapisz jako PDF (A4)</button></div>\n" +
        "<h1>OPORD Operacja Wilk</h1></body></html>"

    @Test
    fun builderPrintButtonBecomesPrintLink() {
        val html = OpordDocument.forViewer(builderHtml)
        assertTrue(html.contains("<div class='no-print'><a href=\"fth-print:dokument\" class='btn-print'>🖨️ Drukuj / zapisz jako PDF (A4)</a></div>"))
        assertFalse(html.contains("<button"))
        assertFalse(html.contains("window.print"))
        // The link looks like the button and, inside .no-print, stays out of the printout.
        val style = html.indexOf("<style>a[href=\"fth-print:dokument\"]{display:inline-block;")
        assertTrue(style > 0 && style < html.indexOf("</head>"))
        assertTrue(html.endsWith("<h1>OPORD Operacja Wilk</h1></body></html>"))
    }

    @Test
    fun otherSpellingsOfThePrintButton() {
        assertEquals(
            "<style>a[href=\"fth-print:dokument\"]{display:inline-block;text-decoration:none;cursor:pointer}</style>" +
                "<p><a href=\"fth-print:dokument\" type=\"button\">Drukuj</a></p>",
            OpordDocument.forViewer("<p><BUTTON onclick=\"javascript: window.print();\" type=\"button\">Drukuj</BUTTON></p>")
        )
    }

    @Test
    fun documentWithoutPrintButtonStaysAsItWas() {
        val plain = "<html><head></head><body><button onclick='alert(1)'>X</button></body></html>"
        assertEquals(plain, OpordDocument.forViewer(plain))
    }

    @Test
    fun printLinkAndNames() {
        assertTrue(OpordDocument.isPrintLink(OpordDocument.PRINT_LINK))
        assertTrue(OpordDocument.isPrintLink(" FTH-PRINT:dokument"))
        assertFalse(OpordDocument.isPrintLink("https://example.com/"))
        assertFalse(OpordDocument.isPrintLink(null))
        assertEquals("OPORD Operacja Wilk BLUFOR", OpordDocument.printName("Operacja Wilk", "BLUFOR"))
        assertEquals("OPORD Akcja A B Strona", OpordDocument.printName(" Akcja A/B ", "Strona"))
        assertEquals("OPORD", OpordDocument.printName("", " "))
        assertEquals("OPORD_Operacja_Zubr_Polnoc.html", OpordDocument.fileName("Operacja Żubr", "Północ"))
        assertEquals("OPORD.html", OpordDocument.fileName("", ""))
    }

    @Test
    fun sharedOrderBringsItsDocument() {
        // The other phone (app 1.1.0 and newer) imports the order from the QR link and fetches the document next to it.
        val base = "http://192.168.43.1:8780/p/00112233445566778899aabbccddeeff/"
        val qr = QrParser.buildShareLink(base + OpordDocument.SHARE_ORDER, "ab".repeat(32), 1234, "OPORD Operacja Wilk", WifiCredentials("FTH-1", "haslo123", "WPA2"))
        val download = QrParser.parse(qr) as QrPayload.Download
        assertEquals(base + OpordDocument.SHARE_ORDER, download.url)
        assertEquals(base + OpordDocument.SHARE_DOCUMENT, NetRules.opordHtmlUrl(download.url))
        // A package or an order without its document keeps the old address: no document is looked for.
        assertNull(NetRules.opordHtmlUrl(base + "paczka.json"))
        assertNull(NetRules.opordHtmlUrl(base + "paczka.ftak"))
    }
}
