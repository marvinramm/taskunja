package io.github.marvinramm.taskunja

import android.app.Application
import android.content.Context
import io.github.marvinramm.taskunja.data.AuthRepository
import io.github.marvinramm.taskunja.data.SyncManager
import io.github.marvinramm.taskunja.data.TaskRepository
import io.github.marvinramm.taskunja.data.local.AppDatabase
import io.github.marvinramm.taskunja.data.prefs.SettingsRepository
import io.github.marvinramm.taskunja.data.remote.ApiProvider
import io.github.marvinramm.taskunja.notify.Notifications
import io.github.marvinramm.taskunja.notify.ReminderScheduler
import io.github.marvinramm.taskunja.sync.SyncScheduler
import io.github.marvinramm.taskunja.update.UpdateManager
import io.github.marvinramm.taskunja.feedback.DoneFeedback
import io.github.marvinramm.taskunja.widget.WidgetUpdater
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

    val syncManager = SyncManager(context, db, apiProvider, settings) { refreshDerivedState() }

    val updates = UpdateManager(context, appScope, settings)

    val doneFeedback = DoneFeedback(context, settings, appScope)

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

class TaskunjaApp : Application() {
    lateinit var container: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        container = AppContainer(this)
        runBlocking { container.settings.load() }
        Notifications.createChannels(this)
        if (container.apiProvider.isLoggedIn()) {
            container.appScope.launch {
                SyncScheduler.schedulePeriodic(this@TaskunjaApp, container.settings.snapshot().syncIntervalMinutes)
            }
        }
    }
}

val Context.container: AppContainer get() = (applicationContext as TaskunjaApp).container
