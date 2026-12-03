package io.github.marvinramm.taskunja.update

import android.Manifest
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import io.github.marvinramm.taskunja.BuildConfig
import io.github.marvinramm.taskunja.MainActivity
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.remote.VikunjaJson
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.OkHttpClient
import okhttp3.Request
import java.io.File
import java.io.IOException
import java.util.concurrent.TimeUnit

/** A release on GitHub that is newer than the installed app. */
data class UpdateInfo(val version: String, val apkUrl: String, val size: Long)

/**
 * Looks for new releases on GitHub. After the app starts it notifies once per new version;
 * tapping the notification downloads the APK and hands it to the system installer.
 */
object Updater {
    private const val CHANNEL = "updates"
    private const val NOTIFICATION_ID = 0x7A5C
    private const val LATEST = "https://api.github.com/repos/marvinramm/taskunja/releases/latest"
    const val ACTION_INSTALL = "io.github.marvinramm.taskunja.INSTALL_UPDATE"

    private val client by lazy {
        OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(60, TimeUnit.SECONDS)
            .build()
    }

    @Volatile private var checkedThisProcess = false

    /** "0.5.0-debug" -> "0.5.0" */
    val currentVersion: String get() = BuildConfig.VERSION_NAME.substringBefore('-')

    /** True when [candidate] (e.g. "0.6.0" or "v0.6.0") is a higher version than [current]. */
    fun isNewer(candidate: String, current: String): Boolean {
        fun parts(v: String) = v.trim().removePrefix("v").substringBefore('-').split('.').map { it.toIntOrNull() ?: 0 }
        val a = parts(candidate)
        val b = parts(current)
        for (i in 0 until maxOf(a.size, b.size)) {
            val x = a.getOrElse(i) { 0 }
            val y = b.getOrElse(i) { 0 }
            if (x != y) return x > y
        }
        return false
    }

    /** Latest release with an APK, or null when there is none or it is not newer than the installed version. */
    suspend fun findUpdate(): UpdateInfo? = withContext(Dispatchers.IO) {
        val request = Request.Builder()
            .url(LATEST)
            .header("Accept", "application/vnd.github+json")
            .header("User-Agent", "Taskunja-Android")
            .build()
        val body = client.newCall(request).execute().use { resp ->
            if (!resp.isSuccessful) throw IOException("HTTP ${resp.code}")
            resp.body?.string().orEmpty()
        }
        val release = VikunjaJson.parseToJsonElement(body).jsonObject
        val version = release["tag_name"]?.jsonPrimitive?.content?.removePrefix("v") ?: return@withContext null
        if (!isNewer(version, currentVersion)) return@withContext null
        val apk = release["assets"]?.jsonArray
            ?.map { it.jsonObject }
            ?.firstOrNull { it.string("name").endsWith(".apk", ignoreCase = true) }
            ?: return@withContext null
        UpdateInfo(version, apk.string("browser_download_url"), apk["size"]?.jsonPrimitive?.content?.toLongOrNull() ?: 0)
    }

    private fun JsonObject.string(key: String) = this[key]?.jsonPrimitive?.content.orEmpty()

    /**
     * Runs once per app start (not for debug builds, which cannot be updated by a signed release).
     * Every version is announced only once, so ignoring the notification ends the topic until the next release.
     */
    suspend fun checkAfterStart(context: Context) {
        if (BuildConfig.DEBUG || checkedThisProcess) return
        checkedThisProcess = true
        val settings = context.container.settings
        if (!settings.snapshot().checkUpdates) return
        val update = runCatching { findUpdate() }.getOrNull() ?: return
        if (settings.notifiedUpdate() == update.version) return
        if (showNotification(context, update)) settings.setNotifiedUpdate(update.version)
    }

    private fun showNotification(context: Context, update: UpdateInfo): Boolean {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) return false
        val nm = context.getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL, context.getString(R.string.channel_updates), NotificationManager.IMPORTANCE_LOW)
        )
        val open = Intent(context, MainActivity::class.java).apply {
            action = ACTION_INSTALL
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }
        val text = context.getString(R.string.update_available_text, update.version)
        val notification = NotificationCompat.Builder(context, CHANNEL)
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(context.getString(R.string.update_available))
            .setContentText(text)
            .setStyle(NotificationCompat.BigTextStyle().bigText(text))
            .setContentIntent(PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT))
            .setAutoCancel(true)
            .setOnlyAlertOnce(true)
            .build()
        return runCatching { NotificationManagerCompat.from(context).notify(NOTIFICATION_ID, notification) }.isSuccess
    }

    fun cancelNotification(context: Context) = NotificationManagerCompat.from(context).cancel(NOTIFICATION_ID)

    /** Downloads the APK into the cache (old downloads are removed). [onProgress] gets 0..1, or -1 when the size is unknown. */
    suspend fun download(context: Context, update: UpdateInfo, onProgress: (Float) -> Unit): File = withContext(Dispatchers.IO) {
        val dir = File(context.cacheDir, "updates").apply { mkdirs() }
        dir.listFiles()?.forEach { it.delete() }
        val target = File(dir, "Taskunja-v${update.version}.apk")
        val request = Request.Builder().url(update.apkUrl).header("User-Agent", "Taskunja-Android").build()
        client.newCall(request).execute().use { resp ->
            if (!resp.isSuccessful) throw IOException("HTTP ${resp.code}")
            val body = resp.body ?: throw IOException("Empty download")
            val total = body.contentLength().takeIf { it > 0 } ?: update.size
            body.byteStream().use { input ->
                target.outputStream().use { output ->
                    val buffer = ByteArray(64 * 1024)
                    var done = 0L
                    var lastReported = -1
                    while (true) {
                        val n = input.read(buffer)
                        if (n < 0) break
                        output.write(buffer, 0, n)
                        done += n
                        val percent = if (total > 0) (done * 100 / total).toInt() else -1
                        if (percent != lastReported) {
                            lastReported = percent
                            withContext(Dispatchers.Main) { onProgress(if (total > 0) done.toFloat() / total else -1f) }
                        }
                    }
                }
            }
            if (total > 0 && target.length() != total) throw IOException("Incomplete download")
        }
        target
    }

    /** Opens the system installer for the downloaded APK (Android asks once to allow installs from Taskunja). */
    fun install(context: Context, apk: File) {
        val uri = FileProvider.getUriForFile(context, "${context.packageName}.files", apk)
        val intent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(uri, "application/vnd.android.package-archive")
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        context.startActivity(intent)
    }
}
