package io.github.marvinramm.taskunja.update

import android.Manifest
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
import io.github.marvinramm.taskunja.data.prefs.SettingsRepository
import io.github.marvinramm.taskunja.notify.Notifications
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.OkHttpClient
import okhttp3.Request
import java.io.File
import java.util.concurrent.TimeUnit

/** What the settings screen shows about updates. */
sealed interface UpdateState {
    data object Idle : UpdateState
    data object Checking : UpdateState
    data object UpToDate : UpdateState
    data class Available(val version: String) : UpdateState
    data class Downloading(val version: String) : UpdateState
    data class Failed(val message: String) : UpdateState
}

/**
 * Looks for a newer Taskunja release on GitHub once per app start and offers it in a notification.
 * Tapping the notification downloads the APK and opens the system installer (Android always asks the
 * user to confirm an install – that step cannot be skipped).
 */
class UpdateManager(
    private val context: Context,
    private val scope: CoroutineScope,
    private val settings: SettingsRepository,
) {

    data class Release(val version: String, val apkUrl: String)

    private val http = OkHttpClient.Builder()
        .connectTimeout(15, TimeUnit.SECONDS)
        .readTimeout(60, TimeUnit.SECONDS)
        .build()

    @Volatile private var lastAutoCheck = 0L
    @Volatile private var installing = false
    @Volatile private var latest: Release? = null

    private val _state = MutableStateFlow<UpdateState>(UpdateState.Idle)
    val state: StateFlow<UpdateState> = _state.asStateFlow()

    /**
     * Runs whenever the app comes to the front – at most every [AUTO_CHECK_INTERVAL_MS], because the app
     * process often keeps running in the background (widgets, sync) and a once-per-process check would
     * hardly ever happen. Never in debug builds, and only when enabled in the settings. Every version is
     * announced only once, so an ignored notification does not come back.
     */
    fun checkAfterOpen() {
        val now = System.currentTimeMillis()
        if (BuildConfig.DEBUG || now - lastAutoCheck < AUTO_CHECK_INTERVAL_MS) return
        lastAutoCheck = now
        scope.launch(Dispatchers.IO) {
            if (!settings.snapshot().checkUpdates) return@launch
            delay(4_000)
            val release = runCatching { fetchLatest() }.getOrNull() ?: return@launch
            if (isNewer(release.version, currentVersion())) {
                latest = release
                if (_state.value == UpdateState.Idle) _state.value = UpdateState.Available(release.version)
                if (settings.notifiedUpdate() == release.version) return@launch
                val shown = notify(
                    base()
                        .setContentTitle(context.getString(R.string.update_available_title))
                        .setContentText(context.getString(R.string.update_available_text, release.version))
                        .setStyle(NotificationCompat.BigTextStyle().bigText(context.getString(R.string.update_available_text, release.version)))
                        .setAutoCancel(true)
                        .setContentIntent(installRequestIntent())
                        .addAction(R.drawable.ic_check, context.getString(R.string.update_install), installRequestIntent())
                )
                // Only remember the version once the notification really appeared (permission granted etc.).
                if (shown) settings.setNotifiedUpdate(release.version)
            }
        }
    }

    /** Manual check from the settings. */
    fun checkNow() {
        val s = _state.value
        if (s == UpdateState.Checking || s is UpdateState.Downloading) return
        _state.value = UpdateState.Checking
        scope.launch(Dispatchers.IO) {
            _state.value = runCatching { fetchLatest() }.fold(
                onSuccess = { release ->
                    if (isNewer(release.version, currentVersion())) {
                        latest = release
                        UpdateState.Available(release.version)
                    } else UpdateState.UpToDate
                },
                onFailure = { UpdateState.Failed(it.message ?: it.javaClass.simpleName) },
            )
        }
    }

    /** Downloads the newest APK and starts the installer. Called when the update notification is tapped. */
    fun install() {
        if (installing) return
        installing = true
        scope.launch(Dispatchers.IO) {
            var version = latest?.version ?: ""
            try {
                val release = latest ?: fetchLatest()
                version = release.version
                _state.value = UpdateState.Downloading(version)
                notify(
                    base()
                        .setContentTitle(context.getString(R.string.update_downloading, version))
                        .setProgress(0, 0, true)
                        .setOngoing(true)
                )
                val dir = File(context.cacheDir, "updates").apply { mkdirs() }
                dir.listFiles()?.forEach { it.delete() }
                val apk = File(dir, "Taskunja-v$version.apk")
                val request = Request.Builder().url(release.apkUrl).header("User-Agent", USER_AGENT).build()
                http.newCall(request).execute().use { resp ->
                    if (!resp.isSuccessful) error("HTTP ${resp.code}")
                    val body = resp.body ?: error("Empty download")
                    body.byteStream().use { input -> apk.outputStream().use { input.copyTo(it) } }
                }
                val installIntent = installerIntent(apk)
                // Fallback if the installer cannot be opened right away (app no longer in the foreground).
                notify(
                    base()
                        .setContentTitle(context.getString(R.string.update_ready, version))
                        .setAutoCancel(true)
                        .setContentIntent(PendingIntent.getActivity(context, 0, installIntent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT))
                )
                _state.value = UpdateState.Available(version)
                withContext(Dispatchers.Main) { runCatching { context.startActivity(installIntent) } }
            } catch (e: Exception) {
                _state.value = UpdateState.Failed(e.message ?: e.javaClass.simpleName)
                notify(
                    base()
                        .setContentTitle(context.getString(R.string.update_failed, e.message ?: e.javaClass.simpleName))
                        .setAutoCancel(true)
                        .setContentIntent(installRequestIntent())
                )
            } finally {
                installing = false
            }
        }
    }

    private fun installerIntent(apk: File): Intent {
        val uri = FileProvider.getUriForFile(context, "${context.packageName}.files", apk)
        return Intent(Intent.ACTION_VIEW)
            .setDataAndType(uri, "application/vnd.android.package-archive")
            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
    }

    private fun installRequestIntent(): PendingIntent {
        val intent = Intent(context, MainActivity::class.java).apply {
            action = ACTION_INSTALL_UPDATE
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }
        return PendingIntent.getActivity(context, 1, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    private fun base() = NotificationCompat.Builder(context, Notifications.CHANNEL_UPDATES)
        .setSmallIcon(R.drawable.ic_notification)
        .setOnlyAlertOnce(true)
        .setPriority(NotificationCompat.PRIORITY_DEFAULT)

    /** Shows the notification; false when notifications are blocked for Taskunja or its update channel. */
    private fun notify(builder: NotificationCompat.Builder): Boolean {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) return false
        val nm = NotificationManagerCompat.from(context)
        if (!nm.areNotificationsEnabled()) return false
        val channel = nm.getNotificationChannel(Notifications.CHANNEL_UPDATES)
        if (channel != null && channel.importance == android.app.NotificationManager.IMPORTANCE_NONE) return false
        return runCatching { nm.notify(NOTIFICATION_ID, builder.build()) }.isSuccess
    }

    private fun fetchLatest(): Release {
        val request = Request.Builder()
            .url(LATEST_RELEASE_URL)
            .header("Accept", "application/vnd.github+json")
            .header("User-Agent", USER_AGENT)
            .build()
        val text = http.newCall(request).execute().use { resp ->
            if (!resp.isSuccessful) error("HTTP ${resp.code}")
            resp.body?.string() ?: error("Empty response")
        }
        val json = Json.parseToJsonElement(text).jsonObject
        val version = json["tag_name"]!!.jsonPrimitive.content.removePrefix("v")
        val apk = json["assets"]!!.jsonArray
            .map { it.jsonObject }
            .firstOrNull { it["name"]?.jsonPrimitive?.content?.endsWith(".apk") == true }
            ?: error("No APK in release $version")
        val url = apk["browser_download_url"]!!.jsonPrimitive.content
        require(url.startsWith("https://github.com/")) { "Unexpected download location" }
        return Release(version, url)
    }

    companion object {
        const val ACTION_INSTALL_UPDATE = "io.github.marvinramm.taskunja.INSTALL_UPDATE"
        private const val NOTIFICATION_ID = 0x7A51_0001
        private const val LATEST_RELEASE_URL = "https://api.github.com/repos/marvinramm/taskunja/releases/latest"
        private const val USER_AGENT = "Taskunja-Android"
        private const val AUTO_CHECK_INTERVAL_MS = 30 * 60 * 1000L

        fun currentVersion(): String = BuildConfig.VERSION_NAME.substringBefore('-')

        /** "0.6.0" > "0.5.10" > "0.5.9" – numeric per part, missing parts count as 0. */
        fun isNewer(candidate: String, current: String): Boolean {
            val a = candidate.substringBefore('-').split('.').map { it.toIntOrNull() ?: 0 }
            val b = current.substringBefore('-').split('.').map { it.toIntOrNull() ?: 0 }
            for (i in 0 until maxOf(a.size, b.size)) {
                val x = a.getOrElse(i) { 0 }
                val y = b.getOrElse(i) { 0 }
                if (x != y) return x > y
            }
            return false
        }
    }
}
