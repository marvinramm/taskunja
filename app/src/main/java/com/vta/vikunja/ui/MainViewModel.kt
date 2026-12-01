package com.vta.vikunja.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.vta.vikunja.container
import com.vta.vikunja.data.local.LabelEntity
import com.vta.vikunja.data.local.ProjectEntity
import com.vta.vikunja.data.local.TaskEntity
import com.vta.vikunja.data.prefs.AppSettings
import com.vta.vikunja.data.prefs.Session
import com.vta.vikunja.data.remote.userMessage
import com.vta.vikunja.sync.SyncScheduler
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

    fun updateSettings(transform: (AppSettings) -> AppSettings) = viewModelScope.launch {
        val before = settings.value
        c.settings.update(transform)
        val after = c.settings.snapshot()
        if (before.syncIntervalMinutes != after.syncIntervalMinutes) {
            SyncScheduler.schedulePeriodic(getApplication(), after.syncIntervalMinutes)
        }
        if (before.notifications != after.notifications || before.dueNotifications != after.dueNotifications) {
            c.refreshDerivedState()
        }
    }

    fun refreshAlarms() = viewModelScope.launch { c.refreshDerivedState() }

    fun logout() = viewModelScope.launch { c.logout() }
}
