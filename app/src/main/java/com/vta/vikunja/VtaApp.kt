package com.vta.vikunja

import android.app.Application
import android.content.Context
import com.vta.vikunja.data.AuthRepository
import com.vta.vikunja.data.SyncManager
import com.vta.vikunja.data.TaskRepository
import com.vta.vikunja.data.local.AppDatabase
import com.vta.vikunja.data.prefs.SettingsRepository
import com.vta.vikunja.data.remote.ApiProvider
import com.vta.vikunja.notify.Notifications
import com.vta.vikunja.notify.ReminderScheduler
import com.vta.vikunja.sync.SyncScheduler
import com.vta.vikunja.widget.WidgetUpdater
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking

/** Manual dependency container – small enough that a DI framework would only add weight. */
class AppContainer(private val context: Context) {
    val appScope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    val settings = SettingsRepository(context)
    val db = AppDatabase.create(context)
    val apiProvider = ApiProvider(settings)
    val auth = AuthRepository(apiProvider, settings)

    val repository = TaskRepository(context, db, apiProvider, settings) { onLocalChange() }

    val syncManager = SyncManager(db, apiProvider, settings) { refreshDerivedState() }

    private var refreshJob: Job? = null

    private fun onLocalChange() {
        SyncScheduler.requestSync(context)
        refreshDerivedStateDebounced()
    }

    /** Widgets and alarms are derived from the database; refresh them after changes (debounced). */
    fun refreshDerivedStateDebounced() {
        refreshJob?.cancel()
        refreshJob = appScope.launch {
            delay(300)
            refreshDerivedState()
        }
    }

    suspend fun refreshDerivedState() {
        runCatching { WidgetUpdater.updateAll(context) }
        runCatching { ReminderScheduler.reschedule(context, db.tasks().openTasks(), settings.snapshot()) }
    }

    suspend fun logout() {
        auth.logout()
        SyncScheduler.cancel(context)
        repository.clearAll()
        ReminderScheduler.reschedule(context, emptyList(), settings.snapshot())
        WidgetUpdater.updateAll(context)
    }
}

class VtaApp : Application() {
    lateinit var container: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        container = AppContainer(this)
        runBlocking { container.settings.load() }
        Notifications.createChannels(this)
        if (container.apiProvider.isLoggedIn()) {
            container.appScope.launch {
                SyncScheduler.schedulePeriodic(this@VtaApp, container.settings.snapshot().syncIntervalMinutes)
            }
        }
    }
}

val Context.container: AppContainer get() = (applicationContext as VtaApp).container
