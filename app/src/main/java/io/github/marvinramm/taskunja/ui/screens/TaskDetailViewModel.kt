package io.github.marvinramm.taskunja.ui.screens

import android.app.Application
import android.net.Uri
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.viewModelScope
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.IdRemap
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.remote.AttachmentDto
import io.github.marvinramm.taskunja.data.remote.CommentDto
import io.github.marvinramm.taskunja.data.remote.userMessage
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.flatMapLatest
import kotlinx.coroutines.launch
import java.io.File

@OptIn(ExperimentalCoroutinesApi::class)
class TaskDetailViewModel(app: Application, handle: SavedStateHandle) : AndroidViewModel(app) {
    private val c = app.container
    private val repo = c.repository

    private val currentId = MutableStateFlow(handle.get<Long>("id") ?: 0L)

    /** Editable copy of the task; changes are saved after a short debounce. */
    private val _draft = MutableStateFlow<TaskEntity?>(null)
    val draft: StateFlow<TaskEntity?> = _draft

    /** The draft without the edits that are not saved yet. */
    private var base: TaskEntity? = null

    private val _missing = MutableStateFlow(false)
    val missing: StateFlow<Boolean> = _missing

    val comments = MutableStateFlow<List<CommentDto>>(emptyList())
    val attachments = MutableStateFlow<List<AttachmentDto>>(emptyList())
    val onlineLoading = MutableStateFlow(false)
    val message = MutableStateFlow<String?>(null)

    private var saveJob: Job? = null
    private var hasUnsaved = false

    init {
        viewModelScope.launch {
            currentId.flatMapLatest { repo.observeTask(it) }.collect { task ->
                if (task == null) {
                    val mapped = IdRemap.resolve(currentId.value)
                    if (mapped != null) currentId.value = mapped else _missing.value = true
                    return@collect
                }
                _missing.value = false
                if (!hasUnsaved) {
                    _draft.value = task
                    base = task
                } else _draft.value = _draft.value?.copy(id = task.id)
            }
        }
        loadOnline()
    }

    fun loadOnline() {
        val id = currentId.value
        if (id <= 0) {
            // Not on the server yet: try to fetch it after the next sync.
            return
        }
        viewModelScope.launch {
            onlineLoading.value = true
            // Also loads tasks that are not cached locally (e.g. done tasks opened from a project).
            runCatching { repo.refreshTask(id) }
            runCatching { comments.value = repo.comments(id) }
            runCatching { attachments.value = repo.attachments(id) }
            onlineLoading.value = false
        }
    }

    fun edit(transform: (TaskEntity) -> TaskEntity) {
        val d = _draft.value ?: return
        _draft.value = transform(d)
        hasUnsaved = true
        saveJob?.cancel()
        saveJob = viewModelScope.launch {
            delay(700)
            saveNow()
        }
    }

    /** Saves in the application scope so leaving the screen never drops an edit. */
    fun saveNow() {
        val d = _draft.value ?: return
        if (!hasUnsaved) return
        hasUnsaved = false
        saveJob?.cancel()
        val before = base ?: d
        base = d
        c.appScope.launch { repo.edit(before, d) }
    }

    fun addComment(text: String) = viewModelScope.launch {
        val id = currentId.value
        if (id <= 0) { message.value = "offline"; return@launch }
        runCatching { repo.addComment(id, text) }
            .onSuccess { comments.value = comments.value + it }
            .onFailure { message.value = it.userMessage() }
    }

    fun deleteComment(comment: CommentDto) = viewModelScope.launch {
        runCatching { repo.deleteComment(currentId.value, comment.id) }
            .onSuccess { comments.value = comments.value - comment }
            .onFailure { message.value = it.userMessage() }
    }

    fun upload(uri: Uri) = viewModelScope.launch {
        val id = currentId.value
        if (id <= 0) { message.value = "offline"; return@launch }
        onlineLoading.value = true
        runCatching { repo.uploadAttachment(id, uri) }
            .onSuccess { attachments.value = repo.attachments(id) }
            .onFailure { message.value = it.userMessage() }
        onlineLoading.value = false
    }

    fun download(a: AttachmentDto, onReady: (File, String) -> Unit) = viewModelScope.launch {
        onlineLoading.value = true
        runCatching { repo.downloadAttachment(a) }
            .onSuccess { onReady(it, a.file.mime.ifBlank { "application/octet-stream" }) }
            .onFailure { message.value = it.userMessage() }
        onlineLoading.value = false
    }

    fun deleteAttachment(a: AttachmentDto) = viewModelScope.launch {
        runCatching { repo.deleteAttachment(currentId.value, a.id) }
            .onSuccess { attachments.value = attachments.value - a }
            .onFailure { message.value = it.userMessage() }
    }

    fun createLabel(title: String, color: String, onCreated: (io.github.marvinramm.taskunja.data.local.LabelEntity) -> Unit) = viewModelScope.launch {
        runCatching { repo.createLabel(title, color) }
            .onSuccess(onCreated)
            .onFailure { message.value = it.userMessage() }
    }

    override fun onCleared() {
        saveNow()
        super.onCleared()
    }
}
