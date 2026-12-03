package io.github.marvinramm.taskunja.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.data.prefs.Session
import io.github.marvinramm.taskunja.data.remote.userMessage
import io.github.marvinramm.taskunja.sync.SyncScheduler
import io.github.marvinramm.taskunja.update.UpdateInfo
import io.github.marvinramm.taskunja.update.Updater
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import java.time.LocalDate

sealed interface UiEvent {
    data class Message(val text: String) : UiEvent
    data class Completed(val task: TaskEntity) : UiEvent
    data class Deleted(val task: TaskEntity) : UiEvent
    data class Rescheduled(val task: TaskEntity) : UiEvent
    data class Created(val title: String) : UiEvent
}

sealed interface UpdateState {
    data object Idle : UpdateState
    data object Checking : UpdateState
    data object UpToDate : UpdateState
    data class Available(val info: UpdateInfo) : UpdateState
    data class Downloading(val info: UpdateInfo, val progress: Float) : UpdateState
    data class Failed(val message: String) : UpdateState
}

class MainViewModel(app: Application) : AndroidViewModel(app) {
    private val c = app.container
    private val repo = c.repository

    private fun <T> kotlinx.coroutines.flow.Flow<T>.state(initial: T): StateFlow<T> =
        stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), initial)

    val session: StateFlow<Session?> = c.settings.session.stateIn(viewModelScope, SharingStarted.Eagerly, c.settings.currentSession)
    val settings: StateFlow<AppSettings> = c.settings.settings.stateIn(viewModelScope, SharingStarted.Eagerly, AppSettings())
    val openTasks: StateFlow<List<TaskEntity>> = repo.observeOpenTasks().state(emptyList())
    val projects: StateFlow<List<ProjectEntity>> = repo.observeProjects().state(emptyList())
    val labels: StateFlow<List<LabelEntity>> = repo.observeLabels().state(emptyList())
    val counts: StateFlow<Map<Long, Int>> = repo.observeCounts().map { l -> l.associate { it.projectId to it.count } }.state(emptyMap())
    val pendingCount: StateFlow<Int> = repo.observePendingCount().state(0)
    val syncing: StateFlow<Boolean> = c.syncManager.running

    private val _events = MutableSharedFlow<UiEvent>(extraBufferCapacity = 8)
    val events: SharedFlow<UiEvent> = _events

    fun emit(e: UiEvent) { _events.tryEmit(e) }

    fun sync(silent: Boolean = false) = viewModelScope.launch {
        val r = c.syncManager.sync()
        if (!silent) r.exceptionOrNull()?.let { emit(UiEvent.Message(it.userMessage())) }
    }

    fun setDone(task: TaskEntity, done: Boolean) = viewModelScope.launch {
        repo.setDone(task.id, done)
        if (done) emit(UiEvent.Completed(task))
    }

    fun toggleFavorite(task: TaskEntity) = viewModelScope.launch { repo.toggleFavorite(task.id) }

    fun reschedule(task: TaskEntity, date: LocalDate?) = viewModelScope.launch {
        repo.reschedule(task.id, date)
        emit(UiEvent.Rescheduled(task))
    }

    fun rescheduleAll(tasks: List<TaskEntity>, date: LocalDate) = viewModelScope.launch {
        tasks.forEach { repo.reschedule(it.id, date) }
    }

    /** Restores the previous state (undo for complete / reschedule). */
    fun restore(task: TaskEntity) = viewModelScope.launch { repo.update(task) }

    fun delete(task: TaskEntity) = viewModelScope.launch {
        repo.delete(task.id)
        emit(UiEvent.Deleted(task))
    }

    fun undoDelete(task: TaskEntity) = viewModelScope.launch {
        if (task.isLocalOnly) repo.update(task) else repo.restore(task)
    }

    fun quickAdd(text: String, projectId: Long?) = viewModelScope.launch {
        runCatching { repo.quickAdd(text, projectId) }
            .onSuccess { emit(UiEvent.Created(text)) }
            .onFailure { emit(UiEvent.Message(it.userMessage())) }
    }

    fun createProject(title: String, color: String, parentId: Long, onCreated: (ProjectEntity) -> Unit = {}) = viewModelScope.launch {
        runCatching { repo.createProject(title, color, parentId) }
            .onSuccess(onCreated)
            .onFailure { emit(UiEvent.Message(it.userMessage())) }
    }

    fun updateProject(project: ProjectEntity, onDone: (ProjectEntity) -> Unit = {}) = viewModelScope.launch {
        runCatching { repo.updateProject(project) }
            .onSuccess(onDone)
            .onFailure { emit(UiEvent.Message(it.userMessage())) }
    }

    fun deleteProject(project: ProjectEntity, onDone: () -> Unit = {}) = viewModelScope.launch {
        runCatching { repo.deleteProject(project) }
            .onSuccess { onDone() }
            .onFailure { emit(UiEvent.Message(it.userMessage())) }
    }

    // ---- app updates ---------------------------------------------------------------------

    val update = MutableStateFlow<UpdateState>(UpdateState.Idle)
    private var updateJob: Job? = null

    fun checkForUpdate() {
        if (update.value is UpdateState.Checking || update.value is UpdateState.Downloading) return
        update.value = UpdateState.Checking
        viewModelScope.launch {
            update.value = runCatching { Updater.findUpdate() }.fold(
                onSuccess = { info -> if (info != null) UpdateState.Available(info) else UpdateState.UpToDate },
                onFailure = { UpdateState.Failed(it.userMessage()) },
            )
        }
    }

    /** Downloads the newest release and opens the system installer (from the notification or the settings). */
    fun installUpdate() {
        if (update.value is UpdateState.Downloading) return
        val app = getApplication<Application>()
        Updater.cancelNotification(app)
        updateJob = viewModelScope.launch {
            val known = (update.value as? UpdateState.Available)?.info
            update.value = UpdateState.Checking
            runCatching {
                val info = known ?: Updater.findUpdate() ?: run { update.value = UpdateState.UpToDate; return@launch }
                update.value = UpdateState.Downloading(info, -1f)
                val apk = Updater.download(app, info) { p -> update.value = UpdateState.Downloading(info, p) }
                update.value = UpdateState.Available(info)
                Updater.install(app, apk)
            }.onFailure { e ->
                if (e !is kotlinx.coroutines.CancellationException) update.value = UpdateState.Failed(e.userMessage())
            }
        }
    }

    fun cancelUpdate() {
        updateJob?.cancel()
        update.value = UpdateState.Idle
    }

    fun clearUpdateState() {
        if (update.value !is UpdateState.Downloading) update.value = UpdateState.Idle
    }

    fun updateSettings(transform: (AppSettings) -> AppSettings) = viewModelScope.launch {
        val before = settings.value
        c.settings.update(transform)
        val after = c.settings.snapshot()
        if (before.syncIntervalMinutes != after.syncIntervalMinutes) {
            SyncScheduler.schedulePeriodic(getApplication(), after.syncIntervalMinutes)
        }
        if (before.notifications != after.notifications || before.dueNotifications != after.dueNotifications ||
            before.dynamicColor != after.dynamicColor
        ) {
            c.refreshDerivedState()
        }
    }

    fun refreshAlarms() = viewModelScope.launch { c.refreshDerivedState() }

    fun logout() = viewModelScope.launch { c.logout() }
}
