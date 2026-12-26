package io.github.marvinramm.taskunja.data.prefs

import android.content.Context
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.longPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map

private val Context.dataStore by preferencesDataStore(name = "taskunja_settings")

enum class ThemeMode { SYSTEM, LIGHT, DARK }

data class Session(
    val apiUrl: String,
    val token: String,
    /** id of the API token Taskunja created for itself, 0 when logged in with a plain JWT or a user supplied token. */
    val tokenId: Long,
    val username: String,
    val displayName: String,
)

data class AppSettings(
    val theme: ThemeMode = ThemeMode.SYSTEM,
    val dynamicColor: Boolean = true,
    val amoled: Boolean = false,
    val notifications: Boolean = true,
    val dueNotifications: Boolean = true,
    val defaultHour: Int = 12,
    val syncIntervalMinutes: Int = 30,
    val defaultProjectId: Long = 0,
    val lastSync: Long = 0,
    val lastSyncError: String? = null,
    /** Look for a new GitHub release after the start (one notification per version). */
    val checkUpdates: Boolean = true,
    /** Sound / vibration when a task is ticked off. */
    val doneSound: Boolean = true,
    val doneTone: String = "chime",
    val doneVibrate: Boolean = true,
)

class SettingsRepository(private val context: Context) {

    private object K {
        val apiUrl = stringPreferencesKey("api_url")
        val token = stringPreferencesKey("token")
        val tokenId = longPreferencesKey("token_id")
        val username = stringPreferencesKey("username")
        val displayName = stringPreferencesKey("display_name")
        val theme = stringPreferencesKey("theme")
        val dynamicColor = booleanPreferencesKey("dynamic_color")
        val amoled = booleanPreferencesKey("amoled")
        val notifications = booleanPreferencesKey("notifications")
        val dueNotifications = booleanPreferencesKey("due_notifications")
        val defaultHour = intPreferencesKey("default_hour")
        val syncInterval = intPreferencesKey("sync_interval")
        val defaultProject = longPreferencesKey("default_project")
        val lastSync = longPreferencesKey("last_sync")
        val lastSyncError = stringPreferencesKey("last_sync_error")
        val checkUpdates = booleanPreferencesKey("check_updates")
        val doneSound = booleanPreferencesKey("done_sound")
        val doneTone = stringPreferencesKey("done_tone")
        val doneVibrate = booleanPreferencesKey("done_vibrate")
        val notifiedUpdate = stringPreferencesKey("notified_update")
    }

    /** In-memory copy for synchronous consumers such as the OkHttp interceptor. */
    @Volatile
    var currentSession: Session? = null
        private set

    val session: Flow<Session?> = context.dataStore.data.map { it.toSession() }

    val settings: Flow<AppSettings> = context.dataStore.data.map { p ->
        AppSettings(
            theme = runCatching { ThemeMode.valueOf(p[K.theme] ?: "SYSTEM") }.getOrDefault(ThemeMode.SYSTEM),
            dynamicColor = p[K.dynamicColor] ?: true,
            amoled = p[K.amoled] ?: false,
            notifications = p[K.notifications] ?: true,
            dueNotifications = p[K.dueNotifications] ?: true,
            defaultHour = p[K.defaultHour] ?: 12,
            syncIntervalMinutes = p[K.syncInterval] ?: 30,
            defaultProjectId = p[K.defaultProject] ?: 0,
            lastSync = p[K.lastSync] ?: 0,
            lastSyncError = p[K.lastSyncError],
            checkUpdates = p[K.checkUpdates] ?: true,
            doneSound = p[K.doneSound] ?: true,
            doneTone = p[K.doneTone] ?: "chime",
            doneVibrate = p[K.doneVibrate] ?: true,
        )
    }

    private fun Preferences.toSession(): Session? {
        val url = this[K.apiUrl] ?: return null
        val token = this[K.token] ?: return null
        return Session(url, token, this[K.tokenId] ?: 0, this[K.username] ?: "", this[K.displayName] ?: "")
    }

    suspend fun load() {
        currentSession = session.first()
    }

    suspend fun snapshot(): AppSettings = settings.first()

    suspend fun saveSession(s: Session) {
        context.dataStore.edit {
            it[K.apiUrl] = s.apiUrl
            it[K.token] = s.token
            it[K.tokenId] = s.tokenId
            it[K.username] = s.username
            it[K.displayName] = s.displayName
        }
        currentSession = s
    }

    suspend fun clearSession() {
        context.dataStore.edit {
            it.remove(K.apiUrl); it.remove(K.token); it.remove(K.tokenId)
            it.remove(K.username); it.remove(K.displayName); it.remove(K.lastSync)
            it.remove(K.defaultProject); it.remove(K.lastSyncError)
        }
        currentSession = null
    }

    suspend fun update(transform: (AppSettings) -> AppSettings) {
        val next = transform(snapshot())
        context.dataStore.edit {
            it[K.theme] = next.theme.name
            it[K.dynamicColor] = next.dynamicColor
            it[K.amoled] = next.amoled
            it[K.notifications] = next.notifications
            it[K.dueNotifications] = next.dueNotifications
            it[K.defaultHour] = next.defaultHour
            it[K.syncInterval] = next.syncIntervalMinutes
            it[K.defaultProject] = next.defaultProjectId
            it[K.checkUpdates] = next.checkUpdates
            it[K.doneSound] = next.doneSound
            it[K.doneTone] = next.doneTone
            it[K.doneVibrate] = next.doneVibrate
        }
    }

    /** Last version announced in the update notification. */
    suspend fun notifiedUpdate(): String? = context.dataStore.data.first()[K.notifiedUpdate]

    suspend fun setNotifiedUpdate(version: String) {
        context.dataStore.edit { it[K.notifiedUpdate] = version }
    }

    /** [synced] is also true if the server refused single changes and only those are in [error]. */
    suspend fun setSyncResult(time: Long, error: String?, synced: Boolean = error == null) {
        context.dataStore.edit {
            if (synced) it[K.lastSync] = time
            if (error == null) it.remove(K.lastSyncError) else it[K.lastSyncError] = error
        }
    }

    suspend fun setDefaultProjectIfUnset(id: Long) {
        context.dataStore.edit { if ((it[K.defaultProject] ?: 0L) == 0L && id > 0) it[K.defaultProject] = id }
    }
}
