package io.github.marvinramm.taskunja.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.update.UpdateState
import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.data.prefs.Session
import io.github.marvinramm.taskunja.data.remote.userMessage
import io.github.marvinramm.taskunja.sync.SyncScheduler
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonPrimitive
import java.time.LocalDate

sealed interface UiEvent {
    data class Message(val text: String) : UiEvent
    data class Completed(val task: TaskEntity) : UiEvent
    data class Deleted(val task: TaskEntity) : UiEvent
    data class Rescheduled(val task: TaskEntity) : UiEvent
    data class Created(val title: String) : UiEvent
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

    /** True while a sync the user started (button, pull to refresh) runs – shown for at least a moment. */
    val refreshing = MutableStateFlow(false)

    /**
     * Sync started by the user. A sync often takes only a few hundred milliseconds, so the refresh indicator
     * stays visible for at least [MIN_REFRESH_MS]; otherwise it vanishes before it can be seen.
     */
    fun refresh(also: suspend () -> Unit = {}) {
        if (refreshing.value) return
        refreshing.value = true
        viewModelScope.launch {
            val start = System.currentTimeMillis()
            try {
                val r = c.syncManager.sync()
                also()
                r.exceptionOrNull()?.let { emit(UiEvent.Message(it.userMessage())) }
                val left = MIN_REFRESH_MS - (System.currentTimeMillis() - start)
                if (left > 0) kotlinx.coroutines.delay(left)
            } finally {
                refreshing.value = false
            }
        }
    }

    fun setDone(task: TaskEntity, done: Boolean) = viewModelScope.launch {
        if (done) c.doneFeedback.taskDone()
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

    // ---- project actions (long press menu) -------------------------------------------------

    private fun projectAction(done: String?, block: suspend () -> Unit) = viewModelScope.launch {
        runCatching { block() }
            .onSuccess { if (done != null) emit(UiEvent.Message(done)) }
            .onFailure { emit(UiEvent.Message(it.userMessage())) }
    }

    fun toggleProjectFavorite(p: ProjectEntity) =
        projectAction(null) { repo.updateProject(p.id, mapOf("is_favorite" to JsonPrimitive(!p.isFavorite))) }

    fun editProject(p: ProjectEntity, title: String, color: String) = projectAction(str(R.string.project_saved)) {
        repo.updateProject(p.id, mapOf("title" to JsonPrimitive(title), "hex_color" to JsonPrimitive(color.removePrefix("#"))))
    }

    fun archiveProject(p: ProjectEntity) =
        projectAction(str(R.string.project_archived)) { repo.updateProject(p.id, mapOf("is_archived" to JsonPrimitive(true))) }

    // ---- app updates ---------------------------------------------------------------------

    val update: StateFlow<UpdateState> = c.updates.state
    fun checkForUpdate() = c.updates.checkNow()
    fun installUpdate() = c.updates.install()

    companion object {
        const val MIN_REFRESH_MS = 900L
    }

    fun deleteProject(p: ProjectEntity) = projectAction(str(R.string.project_deleted)) { repo.deleteProject(p.id) }

    private fun str(id: Int) = getApplication<Application>().getString(id)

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
