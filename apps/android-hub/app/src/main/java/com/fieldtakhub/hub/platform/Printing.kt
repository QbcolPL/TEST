package com.fieldtakhub.hub.platform

import android.app.Activity
import android.content.Context
import android.content.ContextWrapper
import android.content.pm.PackageManager
import android.print.PrintAttributes
import android.print.PrintJob
import android.print.PrintManager
import android.webkit.WebView

/** Android's print dialog: printers in the network and „Zapisz jako PDF”. */
object Printing {
    /**
     * Opens the print dialog for the page shown in [webView] on A4, like Builder's printout.
     * False when the phone has no print service or the dialog could not be opened.
     */
    fun printWebView(context: Context, webView: WebView, jobName: String): Boolean {
        // PrintManager prints only from an activity; a dialog's context wraps it.
        val activity = context.findActivity() ?: return false
        if (!activity.packageManager.hasSystemFeature(PackageManager.FEATURE_PRINTING)) return false
        val manager = activity.getSystemService(PrintManager::class.java) ?: return false
        val attributes = PrintAttributes.Builder().setMediaSize(PrintAttributes.MediaSize.ISO_A4).build()
        return try {
            val job: PrintJob? = manager.print(jobName, webView.createPrintDocumentAdapter(jobName), attributes)
            job != null
        } catch (e: RuntimeException) {
            false
        }
    }
}

tailrec fun Context.findActivity(): Activity? = when (this) {
    is Activity -> this
    is ContextWrapper -> baseContext.findActivity()
    else -> null
}
