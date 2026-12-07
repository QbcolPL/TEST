package com.fieldtakhub.hub.core

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Pliki wysyłane do ATAK przez tak://com.atakmap.app/import. ATAK nazywa pobrany plik ostatnią częścią adresu i dokleja
 * rozszerzenie pierwszego typu ze swojej tabeli o tym samym Content-Type (ImportFileDownloader, ResourceFile.MIMEType):
 * GPX jako application/zip przychodził jako „punkty_taktyczne.gpx.zip” (1.1.0), a jako application/octet-stream —
 * typ GML w ATAK — jako „punkty_taktyczne.gpx.gml” (1.1.1). ATAK odrzucał oba jako nieobsługiwane pliki.
 */
class AtakImportTest {
    /**
     * ResourceFile.MIMEType z ATAK-CIV 5.5.1.10 w kolejności z kodu (bez obrazów, dźwięku i filmów):
     * Content-Type → rozszerzenie, które ATAK dokleja. Liczy się pierwsze dopasowanie.
     */
    private val atakTypes = listOf(
        "text/plain" to "txt", "text/html" to "htm", "text/html" to "html",
        "application/vnd.ms-excel" to "xls", "application/x-datapackage" to "dpkg", "application/x-feedbackpackage" to "fpkg",
        "application/vnd.ms-excel" to "xlsx", "application/vnd.ms-project" to "mpp", "application/x-pem-file" to "pem",
        "application/x-pkcs12" to "p12", "application/x-pkcs12" to "pfx", "application/zip" to "zip",
        "application/pdf" to "pdf", "application/xml" to "xml", "application/vnd.google-earth.kml+xml" to "kml",
        "application/vnd.google-earth.kmz" to "kmz", "application/vnd.android.package-archive" to "apk",
        "application/octet-stream" to "gml", "application/gpx+xml" to "gpx", "application/octet-stream" to "shp",
        "application/octet-stream" to "shpz", "application/x-msaccess" to "drw", "application/x-msaccess" to "lpt",
        "text/csv" to "csv", "application/octet-stream" to "gpkg", "application/vnd.mapbox-vector-tile" to "mvt"
    )

    /** Nazwa pliku po pobraniu przez ATAK (ImportFileDownloader): rozszerzenie typu, jeśli nazwa się nim nie kończy. */
    private fun atakName(name: String, contentType: String): String {
        val ext = atakTypes.firstOrNull { it.first == contentType.lowercase() }?.second ?: return name
        return if (name.endsWith(".$ext")) name else "$name.$ext"
    }

    @Test
    fun everyFileFromThePackageKeepsItsName() {
        val names = listOf(
            "punkty_taktyczne.gpx", "punkty_blufor.gpx", "teren.kml", "grg_map_overlay.kmz", "grg_map_blufor.kmz",
            "server.pref", "mapa.sqlite", "mapa.mbtiles", "cert.p12", "fieldtakhub-serwer.zip", "fieldtakhub-ustawienia.zip",
            "TRASA.GPX", "Teren.KML", "Mapa.KMZ", "punkty z spacją.gpx"
        )
        for (name in names) assertEquals(name, name, atakName(name, Atak.downloadType(name)))
    }

    @Test
    fun mapFilesGoAsTheTypeAtakMapsBackToTheirExtension() {
        assertEquals("application/gpx+xml", Atak.downloadType("punkty_taktyczne.gpx"))
        assertEquals("application/vnd.google-earth.kml+xml", Atak.downloadType("teren.kml"))
        assertEquals("application/vnd.google-earth.kmz", Atak.downloadType("grg_map_overlay.kmz"))
        // Wielkie litery: ATAK porównuje rozszerzenie z wielkością liter — taki plik idzie jako typ, którego ATAK nie zna.
        assertEquals(Atak.UNKNOWN_TYPE, Atak.downloadType("TRASA.GPX"))
        for (name in listOf("server.pref", "mapa.sqlite", "mapa.mbtiles", "cert.p12", "notatki.txt")) {
            assertEquals(name, Atak.UNKNOWN_TYPE, Atak.downloadType(name))
        }
        assertTrue(atakTypes.none { it.first == Atak.UNKNOWN_TYPE })
    }

    @Test
    fun dataPackagesGoAsZip() {
        assertEquals("application/zip", Atak.downloadType("fieldtakhub-serwer.zip"))
        assertEquals("application/zip", Atak.downloadType("MISJA.ZIP"))
        assertEquals("application/zip", Atak.downloadType("paczka.dpk"))
        // Jak przed 1.1.1: ATAK dopisuje .zip i importuje paczkę danych jako zip.
        assertEquals("paczka.dpk.zip", atakName("paczka.dpk", Atak.downloadType("paczka.dpk")))
    }

    @Test
    fun typesThatBrokeTheGpxImportAreNotUsed() {
        assertEquals("punkty_taktyczne.gpx.zip", atakName("punkty_taktyczne.gpx", "application/zip"))
        assertEquals("punkty_taktyczne.gpx.gml", atakName("punkty_taktyczne.gpx", "application/octet-stream"))
        for (name in listOf("punkty_taktyczne.gpx", "teren.kml", "mapa.kmz", "server.pref", "mapa.sqlite", "cert.p12", "paczka.zip")) {
            assertFalse(name, Atak.downloadType(name) == "application/octet-stream")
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
