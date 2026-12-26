package io.github.marvinramm.taskunja.data

import android.content.Context
import android.net.Uri
import android.provider.OpenableColumns
import androidx.room.withTransaction
import io.github.marvinramm.taskunja.data.local.AppDatabase
import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.SettingsRepository
import io.github.marvinramm.taskunja.data.remote.ApiProvider
import io.github.marvinramm.taskunja.data.remote.AttachmentDto
import io.github.marvinramm.taskunja.data.remote.BucketCreate
import io.github.marvinramm.taskunja.data.remote.BucketDto
import io.github.marvinramm.taskunja.data.remote.CommentCreate
import io.github.marvinramm.taskunja.data.remote.CommentDto
import io.github.marvinramm.taskunja.data.remote.LabelDto
import io.github.marvinramm.taskunja.data.remote.ProjectCreate
import io.github.marvinramm.taskunja.data.remote.TaskBucketRequest
import io.github.marvinramm.taskunja.data.remote.VikunjaJson
import io.github.marvinramm.taskunja.util.DateUtil
import io.github.marvinramm.taskunja.util.QuickAddParser
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonObject
import okhttp3.MediaType.Companion.toMediaTypeOrNull
import okhttp3.MultipartBody
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.File
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId

data class KanbanColumn(val bucket: BucketDto, val tasks: List<TaskEntity>)

/**
 * Single entry point for task data. Local changes are written to Room first (offline first)
 * and pushed by the [SyncManager]; some features (comments, attachments, kanban) are online only.
 */
class TaskRepository(
    private val context: Context,
    private val db: AppDatabase,
    private val apiProvider: ApiProvider,
    private val settings: SettingsRepository,
    private val onLocalChange: () -> Unit,
) {
    private val tasks = db.tasks()
    private val api get() = apiProvider.api()

    // ---- Observers -------------------------------------------------------------------------

    fun observeOpenTasks(): Flow<List<TaskEntity>> = tasks.observeOpen()
    fun observeProjectTasks(projectId: Long): Flow<List<TaskEntity>> = tasks.observeByProject(projectId)
    fun observeTask(id: Long): Flow<TaskEntity?> = tasks.observe(id)
    fun search(q: String): Flow<List<TaskEntity>> = tasks.search(q)
    fun observeProjects(): Flow<List<ProjectEntity>> = db.projects().observeAll()
    fun observeProject(id: Long): Flow<ProjectEntity?> = db.projects().observe(id)
    fun observeLabels(): Flow<List<LabelEntity>> = db.labels().observeAll()
    fun observeCounts() = tasks.observeCounts()
    fun observePendingCount() = tasks.observePendingCount()

    suspend fun getTask(id: Long) = tasks.get(id)

    // ---- Local mutations -------------------------------------------------------------------

    private suspend fun save(task: TaskEntity, labelsChanged: Boolean = false) {
        tasks.upsert(task.copy(dirty = true, labelsDirty = task.labelsDirty || labelsChanged))
        onLocalChange()
    }

    /** Creates a task from Quick Add Magic text. Returns the (temporary) id. */
    suspend fun quickAdd(input: String, fallbackProjectId: Long? = null): Long {
        val s = settings.snapshot()
        val parsed = QuickAddParser.parse(input, defaultTime = LocalTime.of(s.defaultHour, 0))
        val projects = db.projects().all().filter { it.id > 0 }
        val project = parsed.project?.let { name -> projects.firstOrNull { it.title.equals(name, true) } }
        val projectId = project?.id
            ?: fallbackProjectId?.takeIf { it > 0 }
            ?: s.defaultProjectId.takeIf { id -> projects.any { it.id == id } }
            ?: projects.firstOrNull()?.id
            ?: throw IllegalStateException("No project available")
        val knownLabels = db.labels().all()
        val labels = parsed.labels.map { name ->
            knownLabels.firstOrNull { it.title.equals(name, true) }?.let { LabelRef(it.id, it.title, it.hexColor) }
                ?: LabelRef(0, name)
        }
        val title = parsed.title.ifBlank { input.trim() }
        val due = parsed.dueDate?.atZone(ZoneId.systemDefault())?.toInstant()?.toEpochMilli()
        return createTask(
            TaskEntity(
                id = 0,
                projectId = projectId,
                title = title,
                dueDate = due,
                priority = parsed.priority,
                repeatAfter = parsed.repeatAfterSeconds,
                repeatMode = parsed.repeatMode,
                labels = labels,
            )
        )
    }

    suspend fun createTask(task: TaskEntity): Long {
        val tempId = -System.currentTimeMillis()
        save(task.copy(id = tempId, created = System.currentTimeMillis()), labelsChanged = task.labels.isNotEmpty())
        return tempId
    }

    suspend fun update(task: TaskEntity) {
        val old = tasks.get(task.id)
        save(task, labelsChanged = old?.labels != task.labels)
    }

    /**
     * Saves what the user changed between [before] and [after]. Changes that a sync brought in meanwhile stay.
     */
    suspend fun edit(before: TaskEntity, after: TaskEntity) = db.withTransaction {
        val id = IdRemap.resolve(after.id) ?: after.id
        val current = tasks.get(id)
        when {
            current != null -> update(TaskMerge.apply(before, after, current))
            // Done tasks leave the local database after a sync, but may still be open in the details.
            id > 0 && db.projects().get(after.projectId) != null -> save(after.copy(id = id), labelsChanged = before.labels != after.labels)
        }
    }

    /** Brings back [before]. A sync may have replaced the task or, once it was done, removed it. */
    suspend fun undo(before: TaskEntity) {
        val id = IdRemap.resolve(before.id) ?: before.id
        val current = tasks.get(id)
        // Without a server version every field is sent, so the old state reaches the server in any case.
        save(before.copy(id = id, raw = current?.raw), labelsChanged = current != null && current.labels != before.labels)
    }

    suspend fun setDone(id: Long, done: Boolean) {
        val t = tasks.get(id) ?: return
        save(t.copy(done = done, doneAt = if (done) System.currentTimeMillis() else null))
    }

    suspend fun toggleFavorite(id: Long) {
        val t = tasks.get(id) ?: return
        save(t.copy(isFavorite = !t.isFavorite))
    }

    /** Moves the due date to [date], keeping the time of day (or the default hour). */
    suspend fun reschedule(id: Long, date: LocalDate?) {
        val t = tasks.get(id) ?: return
        if (date == null) {
            save(t.copy(dueDate = null)); return
        }
        val time = t.dueDate?.let { DateUtil.toLocalDateTime(it).toLocalTime() }
            ?: LocalTime.of(settings.snapshot().defaultHour, 0)
        save(t.copy(dueDate = DateUtil.toMillis(date, time)))
    }

    suspend fun snooze(id: Long, minutes: Long) {
        val t = tasks.get(id) ?: return
        val now = System.currentTimeMillis()
        val target = now + minutes * 60_000
        // Keep the due date, replace past absolute reminders by one for the snoozed time.
        val reminders = t.reminders.filter { it.relativeTo != null || (it.absolute ?: 0) > now } +
            io.github.marvinramm.taskunja.data.local.Reminder(absolute = target)
        save(t.copy(reminders = reminders))
    }

    suspend fun delete(id: Long) {
        val t = tasks.get(id) ?: return
        if (t.isLocalOnly) tasks.delete(id) else tasks.upsert(t.copy(pendingDelete = true))
        onLocalChange()
    }

    suspend fun restore(task: TaskEntity) {
        tasks.upsert(task.copy(pendingDelete = false))
        onLocalChange()
    }

    // ---- Online features -------------------------------------------------------------------

    suspend fun createProject(title: String, hexColor: String, parentId: Long): ProjectEntity = withContext(Dispatchers.IO) {
        val created = api.createProject(ProjectCreate(title, hexColor, parentId))
        val views = runCatching { api.projectViews(created.id) }.getOrNull()
        val entity = created.copy(views = views ?: created.views).toEntity(System.currentTimeMillis())
        db.projects().upsertAll(listOf(entity))
        entity
    }

    /**
     * Changes a project on the server. The current server copy is loaded first and sent back with the
     * changes, so fields Taskunja does not know (description, identifier, …) are kept.
     */
    suspend fun updateProject(id: Long, changes: Map<String, JsonPrimitive>): ProjectEntity = withContext(Dispatchers.IO) {
        val current = api.project(id)
        val updated = api.updateProject(id, JsonObject(current + changes))
        val local = db.projects().get(id)
        val entity = updated.toEntity(local?.syncStamp ?: System.currentTimeMillis()).let { e ->
            // The update response carries no views – keep the known ones.
            if (local == null || updated.views != null) e
            else e.copy(listViewId = local.listViewId, kanbanViewId = local.kanbanViewId, doneBucketId = local.doneBucketId)
        }
        db.projects().upsertAll(listOf(entity))
        if (entity.isArchived) removeLocalProjects(id)
        entity
    }

    /** Deletes a project (and with it all tasks and child projects) on the server. */
    suspend fun deleteProject(id: Long) = withContext(Dispatchers.IO) {
        api.deleteProject(id)
        removeLocalProjects(id)
    }

    private suspend fun removeLocalProjects(rootId: Long) {
        val all = db.projects().all()
        val ids = mutableSetOf(rootId)
        var added = true
        while (added) {
            added = all.filter { it.parentId in ids && it.id !in ids }.map { it.id }.let { ids.addAll(it) }
        }
        tasks.deleteByProjects(ids.toList())
        db.projects().deleteAll(ids.toList())
        onLocalChange()
    }

    suspend fun createLabel(title: String, hexColor: String): LabelEntity = withContext(Dispatchers.IO) {
        val l = api.createLabel(LabelDto(title = title, hexColor = hexColor)).toEntity(System.currentTimeMillis())
        db.labels().upsertAll(listOf(l))
        l
    }

    /** Tasks of a project view straight from the server (used for done tasks and saved filters). */
    suspend fun remoteViewTasks(project: ProjectEntity, filter: String?): List<TaskEntity> = withContext(Dispatchers.IO) {
        val viewId = project.listViewId.takeIf { it > 0 }
            ?: api.projectViews(project.id).firstOrNull { it.kind == "list" }?.id
            ?: return@withContext emptyList()
        val out = mutableListOf<TaskEntity>()
        var page = 1
        while (page <= 10) {
            val arr = api.viewTasks(project.id, viewId, page, 100, filter)
            out += arr.map { it.jsonObject.toTaskEntity() }
            if (arr.size < 100) break
            page++
        }
        out
    }

    suspend fun loadKanban(project: ProjectEntity): Pair<Long, List<KanbanColumn>> = withContext(Dispatchers.IO) {
        val viewId = project.kanbanViewId.takeIf { it > 0 }
            ?: api.projectViews(project.id).firstOrNull { it.kind == "kanban" }?.id
            ?: throw IllegalStateException("No kanban view")
        val arr = api.viewTasks(project.id, viewId, 1, 50)
        val buckets = arr.map { VikunjaJson.decodeFromJsonElement(BucketDto.serializer(), it) }
            .sortedBy { it.position }
        viewId to buckets.map { b -> KanbanColumn(b, b.tasks.orEmpty().map { it.toTaskEntity() }) }
    }

    suspend fun moveToBucket(projectId: Long, viewId: Long, taskId: Long, bucketId: Long) = withContext(Dispatchers.IO) {
        api.moveTaskToBucket(projectId, viewId, bucketId, TaskBucketRequest(taskId, bucketId, viewId)).close()
        // Moving into the done bucket marks the task done on the server – refresh the local copy.
        runCatching { api.task(taskId) }.getOrNull()?.let { json ->
            val local = tasks.get(taskId)
            if (local == null || !local.dirty) tasks.upsert(json.toTaskEntity(local?.syncStamp ?: 0))
        }
        onLocalChange()
    }

    suspend fun createBucket(projectId: Long, viewId: Long, title: String) = withContext(Dispatchers.IO) {
        api.createBucket(projectId, viewId, BucketCreate(title))
    }

    suspend fun comments(taskId: Long): List<CommentDto> = withContext(Dispatchers.IO) {
        api.comments(taskId).sortedBy { it.created }
    }

    suspend fun addComment(taskId: Long, text: String): CommentDto = withContext(Dispatchers.IO) {
        api.addComment(taskId, CommentCreate(io.github.marvinramm.taskunja.util.HtmlText.fromPlain(text)))
    }

    suspend fun deleteComment(taskId: Long, commentId: Long) = withContext(Dispatchers.IO) {
        api.deleteComment(taskId, commentId)
    }

    suspend fun attachments(taskId: Long): List<AttachmentDto> = withContext(Dispatchers.IO) { api.attachments(taskId) }

    suspend fun uploadAttachment(taskId: Long, uri: Uri) = withContext(Dispatchers.IO) {
        val resolver = context.contentResolver
        val name = resolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { c ->
            if (c.moveToFirst()) c.getString(0) else null
        } ?: "attachment"
        val mime = resolver.getType(uri) ?: "application/octet-stream"
        val bytes = resolver.openInputStream(uri)?.use { it.readBytes() } ?: error("Cannot read file")
        val part = MultipartBody.Part.createFormData("files", name, bytes.toRequestBody(mime.toMediaTypeOrNull()))
        api.uploadAttachment(taskId, part).close()
    }

    /** Downloads an attachment into the cache directory and returns the file. */
    suspend fun downloadAttachment(attachment: AttachmentDto): File = withContext(Dispatchers.IO) {
        val session = settings.currentSession ?: error("Not logged in")
        val dir = File(context.cacheDir, "attachments").apply { mkdirs() }
        val safeName = attachment.file.name.replace(Regex("[^\\w.\\- ]"), "_").ifBlank { "file" }
        val target = File(dir, "${attachment.id}_$safeName")
        if (target.exists() && target.length() == attachment.file.size) return@withContext target
        val request = Request.Builder()
            .url("${session.apiUrl}tasks/${attachment.taskId}/attachments/${attachment.id}")
            .build()
        apiProvider.authorizedClient().newCall(request).execute().use { resp ->
            if (!resp.isSuccessful) error("HTTP ${resp.code}")
            resp.body?.byteStream()?.use { input -> target.outputStream().use { input.copyTo(it) } }
        }
        target
    }

    suspend fun deleteAttachment(taskId: Long, attachmentId: Long) = withContext(Dispatchers.IO) {
        api.deleteAttachment(taskId, attachmentId)
    }

    /** Re-fetches a single task from the server unless it has unsynced local changes. */
    suspend fun refreshTask(id: Long) = withContext(Dispatchers.IO) {
        if (id <= 0) return@withContext
        val local = tasks.get(id)
        if (local?.dirty == true || local?.labelsDirty == true) return@withContext
        val json: JsonObject = api.task(id)
        tasks.upsert(json.toTaskEntity(local?.syncStamp ?: 0))
    }

    suspend fun clearAll() {
        tasks.clear(); db.projects().clear(); db.labels().clear()
    }
}
