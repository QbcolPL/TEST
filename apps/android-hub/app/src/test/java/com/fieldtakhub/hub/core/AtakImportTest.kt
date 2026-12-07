package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Pliki wysyłane do ATAK przez tak://com.atakmap.app/import. ATAK dokleja rozszerzenie znanego typu Content-Type,
 * więc GPX podany jako application/zip przychodził jako „punkty_taktyczne.gpx.zip” i ATAK go odrzucał.
 */
class AtakImportTest {
    @Test
    fun dataPackagesGoAsZip() {
        assertEquals("application/zip", Atak.downloadType("fieldtakhub-serwer.zip"))
        assertEquals("application/zip", Atak.downloadType("MISJA.ZIP"))
        assertEquals("application/zip", Atak.downloadType("paczka.dpk"))
    }

    @Test
    fun otherFilesKeepTheirOwnExtension() {
        for (name in listOf("punkty_taktyczne.gpx", "teren.kml", "teren.kmz", "server.pref", "mapa.sqlite", "mapa.mbtiles", "cert.p12")) {
            // Typ, którego ATAK nie zna, nie dokleja rozszerzenia — import idzie po rozszerzeniu pliku.
            assertEquals(name, "application/octet-stream", Atak.downloadType(name))
        }
    }

    @Test
    fun importLinkCarriesTheFileNameAtTheEnd() {
        val link = Atak.importUri("http://127.0.0.1:8770/p/abc/punkty_taktyczne.gpx")
        assertTrue(link.startsWith("tak://com.atakmap.app/import?url="))
        // ATAK bierze nazwę pliku z ostatniej części adresu.
        assertTrue(link.endsWith("punkty_taktyczne.gpx"))
    }
}
