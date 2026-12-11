package com.fieldtakhub.hub.platform

import org.junit.Assert.assertEquals
import org.junit.Test
import java.io.File
import java.net.HttpURLConnection
import java.net.URI
import java.nio.file.Files

/** Phone-to-phone sharing of an order imported alone (app 1.1.3): the order and its document under one token. */
class LocalServerTest {

    private class Reply(val code: Int, val type: String?, val body: String)

    private fun get(url: String): Reply {
        val c = URI(url).toURL().openConnection() as HttpURLConnection
        c.connectTimeout = 5000
        c.readTimeout = 5000
        return try {
            val code = c.responseCode
            val stream = if (code in 200..299) c.inputStream else c.errorStream
            Reply(code, c.getHeaderField("Content-Type"), stream?.use { String(it.readBytes(), Charsets.UTF_8) }.orEmpty())
        } finally {
            c.disconnect()
        }
    }

    @Test
    fun orderAndDocumentUnderOneToken() {
        val dir = Files.createTempDirectory("fth-share").toFile()
        val order = File(dir, "content.json").apply { writeText("{\"Days\":[]}") }
        val document = File(dir, "opord.html").apply { writeText("<html>dokument z mapą</html>") }
        val share = LocalServer.publish(
            order, "opord/rozkaz.json", "application/vnd.fieldtak.package", ttlMs = 60_000,
            extras = mapOf("opord/rozkaz.html" to LocalServer.Extra(document, "text/html; charset=utf-8"))
        )
        try {
            assertEquals("/p/${share.token}/opord/rozkaz.json", share.path)
            val base = "http://127.0.0.1:${LocalServer.port}"
            val json = get(base + share.path)
            assertEquals(200, json.code)
            assertEquals("application/vnd.fieldtak.package", json.type)
            assertEquals("{\"Days\":[]}", json.body)
            val html = get(base + share.pathOf("opord/rozkaz.html"))
            assertEquals(200, html.code)
            assertEquals("text/html; charset=utf-8", html.type)
            assertEquals("<html>dokument z mapą</html>", html.body)
            // The share screen counts downloads of the order only.
            assertEquals(1, share.downloads)
            assertEquals(404, get("$base/p/00000000000000000000000000000000/opord/rozkaz.html").code)
        } finally {
            LocalServer.unpublish(share.token)
            dir.deleteRecursively()
        }
    }

    @Test
    fun namesWithoutFoldersKeepTheirAddress() {
        val dir = Files.createTempDirectory("fth-share").toFile()
        val layer = File(dir, "a.gpx").apply { writeText("<gpx/>") }
        val share = LocalServer.publish(layer, "warstwa 1.gpx", "application/gpx+xml", ttlMs = 60_000)
        try {
            assertEquals("/p/${share.token}/warstwa%201.gpx", share.path)
            assertEquals("<gpx/>", get("http://127.0.0.1:${LocalServer.port}${share.path}").body)
        } finally {
            LocalServer.unpublish(share.token)
            dir.deleteRecursively()
        }
    }
}
