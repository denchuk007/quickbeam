package com.quickbeam.app

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.core.content.FileProvider
import org.json.JSONObject
import java.io.File
import java.io.FileOutputStream
import java.net.HttpURLConnection
import java.net.URL

data class UpdateInfo(val latestTag: String, val downloadUrl: String)

object UpdateChecker {
    private const val API_URL = "https://api.github.com/repos/denchuk007/quickbeam/releases/latest"
    private const val FALLBACK_URL = "https://github.com/denchuk007/quickbeam/releases/latest"

    fun getCurrentVersion(context: Context): String =
        try {
            context.packageManager.getPackageInfo(context.packageName, 0).versionName ?: "1.0.0"
        } catch (_: Exception) {
            "1.0.0"
        }

    fun check(context: Context): UpdateInfo? {
        return try {
            val conn = (URL(API_URL).openConnection() as HttpURLConnection).apply {
                connectTimeout = 6000
                readTimeout = 6000
                setRequestProperty("User-Agent", "QuickBeam-Android-Updater")
                setRequestProperty("Accept", "application/vnd.github+json")
            }
            if (conn.responseCode !in 200..299) return null
            val json = JSONObject(conn.inputStream.bufferedReader().readText())
            val tag = json.optString("tag_name").trim()
            if (tag.isBlank()) return null

            val current = getCurrentVersion(context)
            if (compareSemVer(tag, current) <= 0) return null

            var downloadUrl = json.optString("html_url", FALLBACK_URL)
            val assets = json.optJSONArray("assets")
            if (assets != null) {
                for (i in 0 until assets.length()) {
                    val a = assets.getJSONObject(i)
                    if (a.optString("name").equals("QuickBeam-android.apk", ignoreCase = true)) {
                        downloadUrl = a.optString("browser_download_url", downloadUrl)
                        break
                    }
                }
            }
            UpdateInfo(tag, downloadUrl)
        } catch (_: Exception) {
            null
        }
    }

    /** Downloads APK directly into cache/updates/ and opens the system installer. */
    fun downloadApk(context: Context, info: UpdateInfo, onProgress: (Int) -> Unit): File {
        val dir = File(context.cacheDir, "updates").apply { mkdirs() }
        val target = File(dir, "QuickBeam-${info.latestTag}.apk")
        val temp = File(dir, "update.apk.part")

        var url = URL(info.downloadUrl)
        var conn: HttpURLConnection
        var redirects = 0
        while (true) {
            conn = (url.openConnection() as HttpURLConnection).apply {
                instanceFollowRedirects = true
                connectTimeout = 15_000
                readTimeout = 60_000
                setRequestProperty("User-Agent", "QuickBeam-Android-Updater")
            }
            val code = conn.responseCode
            if (code in 301..308 && redirects < 6) {
                val loc = conn.getHeaderField("Location") ?: break
                conn.disconnect()
                url = URL(loc)
                redirects++
                continue
            }
            if (code !in 200..299) {
                throw IllegalStateException("HTTP $code")
            }
            break
        }

        val total = conn.contentLengthLong
        conn.inputStream.use { input ->
            FileOutputStream(temp).use { out ->
                val buf = ByteArray(64 * 1024)
                var readTotal = 0L
                var lastPct = -1
                while (true) {
                    val n = input.read(buf)
                    if (n <= 0) break
                    out.write(buf, 0, n)
                    readTotal += n
                    if (total > 0) {
                        val pct = ((readTotal * 100L) / total).toInt().coerceIn(0, 100)
                        if (pct != lastPct) {
                            lastPct = pct
                            onProgress(pct)
                        }
                    }
                }
            }
        }
        conn.disconnect()
        if (target.exists()) target.delete()
        temp.renameTo(target)
        return target
    }

    fun installApk(context: Context, apkFile: File) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !context.packageManager.canRequestPackageInstalls()) {
            val permIntent = Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES).apply {
                data = Uri.parse("package:${context.packageName}")
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            context.startActivity(permIntent)
            return
        }
        val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", apkFile)
        val intent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(uri, "application/vnd.android.package-archive")
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        context.startActivity(intent)
    }

    fun compareSemVer(a: String, b: String): Int {
        val pa = parseParts(a)
        val pb = parseParts(b)
        for (i in 0 until 3) {
            val diff = pa[i].compareTo(pb[i])
            if (diff != 0) return diff
        }
        return 0
    }

    private fun parseParts(raw: String): IntArray {
        val clean = raw.trim().removePrefix("v").removePrefix("V").substringBefore("-")
        val segs = clean.split(".")
        return IntArray(3) { idx -> segs.getOrNull(idx)?.toIntOrNull() ?: 0 }
    }
}
