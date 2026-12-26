package io.github.marvinramm.taskunja.data

import android.content.Context
import androidx.room.withTransaction
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.AppDatabase
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.SettingsRepository
import io.github.marvinramm.taskunja.data.remote.ApiProvider
import io.github.marvinramm.taskunja.data.remote.LabelBulkRequest
import io.github.marvinramm.taskunja.data.remote.LabelDto
import io.github.marvinramm.taskunja.data.remote.VikunjaApi
import io.github.marvinramm.taskunja.data.remote.userMessage
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.jsonObject
import retrofit2.HttpException
import retrofit2.Response

/** Temporary (offline) task ids mapped to the server ids they received, so open screens can follow. */
object IdRemap {
    private val map = java.util.concurrent.ConcurrentHashMap<Long, Long>()
    fun put(old: Long, new: Long) { map[old] = new }
    fun resolve(id: Long): Long? = map[id]
}

/**
 * The server refused some changes; [message] says which. Everything else was synced, the refused ones stay
 * stored and are tried again.
 */
class SyncRejectedException(message: String) : Exception(message)

/**
 * Two-way sync: pushes local changes (field by field, the last write wins), then pulls projects, labels and open tasks.
 */
class SyncManager(
    private val context: Context,
    private val db: AppDatabase,
    private val apiProvider: ApiProvider,
    private val settings: SettingsRepository,
    private val afterSync: suspend () -> Unit,
) {
    private val mutex = Mutex()
    private val _running = MutableStateFlow(false)
    val running: StateFlow<Boolean> = _running

    @Volatile private var useLegacyTaskEndpoint = false

    suspend fun sync(): Result<Unit> = mutex.withLock {
        if (!apiProvider.isLoggedIn()) return Result.failure(IllegalStateException("Not logged in"))
        _running.value = true
        try {
            val result = withContext(Dispatchers.IO) {
                runCatching {
                    val api = apiProvider.api()
                    val rejected = push(api)
                    pull(api)
                    rejected
                }
            }.fold({ rejected -> if (rejected == null) Result.success(Unit) else Result.failure(rejected) }, { Result.failure(it) })
            val error = result.exceptionOrNull()
            settings.setSyncResult(System.currentTimeMillis(), error?.userMessage(), synced = error == null || error is SyncRejectedException)
            afterSync()
            result
        } finally {
            _running.value = false
        }
    }

    // ---- Push ----------------------------------------------------------------------------

    /** Sends all local changes. What the server refuses stays stored and is reported at the end. */
    private suspend fun push(api: VikunjaApi): SyncRejectedException? {
        val labelCache = mutableMapOf<String, LabelRef>()
        var rejected = 0
        var title = ""
        var reason = ""
        for (task in db.tasks().pending()) {
            try {
                pushTask(api, task, labelCache)
            } catch (e: HttpException) {
                if (!isRejection(e.code())) throw e
                if (rejected++ == 0) {
                    title = task.title
                    reason = e.userMessage()
                }
            }
        }
        return when (rejected) {
            0 -> null
            1 -> SyncRejectedException(context.getString(R.string.sync_rejected, title, reason))
            else -> SyncRejectedException(context.getString(R.string.sync_rejected_more, title, rejected - 1, reason))
        }
    }

    /** True if the server refuses this one change, false if it would refuse every request at the moment. */
    private fun isRejection(code: Int) = code == 500 || (code in 400..499 && code !in listOf(401, 408, 429))

    private suspend fun pushTask(api: VikunjaApi, pending: TaskEntity, labelCache: MutableMap<String, LabelRef>) {
        var task = pending
        if (task.pendingDelete) {
            if (task.id > 0) {
                try {
                    api.deleteTask(task.id)
                } catch (e: HttpException) {
                    if (e.code() != 404 && e.code() != 403) throw e
                }
            }
            db.tasks().delete(task.id)
            return
        }

        if (task.isLocalOnly) {
            val created = api.createTask(task.projectId, task.toJson(base = null)).toTaskEntity(task.syncStamp)
            // Store the server id first: if the labels fail, the task must not be created again.
            val stored = store(task, created.copy(labels = task.labels, labelsDirty = task.labels.isNotEmpty()))
            IdRemap.put(task.id, created.id)
            task = stored
            if (!task.labelsDirty || task.dirty) return
        }

        val fresh = try {
            api.task(task.id)
        } catch (e: HttpException) {
            if (e.code() == 404) {
                db.tasks().delete(task.id) // deleted on another device
                return
            }
            // API tokens may lack the permission to read single tasks: use the version of the last sync.
            task.baseJson().takeIf { e.code() == 401 || e.code() == 403 } ?: throw e
        }

        // Send only what changed here, on top of the current server version.
        val remote = fresh.toTaskEntity(task.syncStamp)
        val merged = task.serverVersion()?.let { TaskMerge.apply(it, task, remote) }
            ?: task.copy(raw = remote.raw, labels = if (task.labelsDirty) task.labels else remote.labels)
        var current = remote
        if (merged.toJson(fresh) != remote.toJson(fresh)) {
            current = api.updateTask(task.id, merged.toJson(fresh)).toTaskEntity(task.syncStamp).withServerLabels(remote.labels)
        }
        if (merged.labels != remote.labels) {
            val labels = resolveLabels(api, merged.labels, labelCache)
            api.setTaskLabels(task.id, LabelBulkRequest(labels.map { it.toDto() })).close()
            current = current.withServerLabels(labels)
        }
        store(task, current)
    }

    /** Stores the server version [pushed] of [before] and keeps edits made while the request was running. */
    private suspend fun store(before: TaskEntity, pushed: TaskEntity): TaskEntity = db.withTransaction {
        val result = TaskMerge.rebase(before, db.tasks().get(before.id), pushed)
        db.tasks().replace(before.id, result)
        result
    }

    /** Labels with id 0 were typed in Quick Add and do not exist yet: create them. */
    private suspend fun resolveLabels(api: VikunjaApi, labels: List<LabelRef>, cache: MutableMap<String, LabelRef>): List<LabelRef> =
        labels.map { l ->
            if (l.id > 0) l
            else cache.getOrPut(l.title.lowercase()) {
                val existing = db.labels().all().firstOrNull { it.title.equals(l.title, true) }
                if (existing != null) LabelRef(existing.id, existing.title, existing.hexColor)
                else api.createLabel(LabelDto(title = l.title)).let { LabelRef(it.id, it.title, it.hexColor.removePrefix("#")) }
            }
        }.distinctBy { it.id }

    // ---- Pull ----------------------------------------------------------------------------

    private suspend fun pull(api: VikunjaApi) {
        val stamp = System.currentTimeMillis()

        val projects = paged { page -> api.projects(page) }
            .filter { it.id != -1L } // -1 is Vikunja's pseudo "Favorites" project
            .map { it.toEntity(stamp) }
        db.projects().upsertAll(projects)
        db.projects().deleteStale(stamp)

        val labels = paged { page -> api.labels(page) }.map { it.toEntity(stamp) }
        db.labels().upsertAll(labels)
        db.labels().deleteStale(stamp)

        val remote = fetchOpenTasks(api)
        val dao = db.tasks()
        val pendingIds = dao.pending().map { it.id }.toSet()
        dao.upsertAll(remote.filter { it.id !in pendingIds }.map { it.copy(syncStamp = stamp) })
        dao.deleteStale(stamp)

        if (settings.snapshot().defaultProjectId == 0L) {
            runCatching { api.user() }.getOrNull()?.settings?.defaultProjectId?.let { settings.setDefaultProjectIfUnset(it) }
        }
    }

    private suspend fun fetchOpenTasks(api: VikunjaApi): List<TaskEntity> {
        val filter = "done = false"
        suspend fun load(legacy: Boolean): List<TaskEntity> {
            val out = mutableListOf<TaskEntity>()
            var page = 1
            while (true) {
                val resp: Response<JsonArray> =
                    if (legacy) api.tasksLegacy(page, filter = filter) else api.tasks(page, filter = filter)
                if (!resp.isSuccessful) throw HttpException(resp)
                val body = resp.body() ?: JsonArray(emptyList())
                out += body.map { it.jsonObject.toTaskEntity() }
                val totalPages = resp.headers()["x-pagination-total-pages"]?.toIntOrNull() ?: 1
                if (page >= totalPages || body.isEmpty() || page > 100) break
                page++
            }
            return out
        }
        if (!useLegacyTaskEndpoint) {
            try {
                return load(false)
            } catch (e: HttpException) {
                if (e.code() != 404 && e.code() != 405) throw e
                useLegacyTaskEndpoint = true
            }
        }
        return load(true)
    }

    private suspend fun <T> paged(call: suspend (Int) -> Response<List<T>>): List<T> {
        val out = mutableListOf<T>()
        var page = 1
        while (true) {
            val resp = call(page)
            if (!resp.isSuccessful) throw HttpException(resp)
            val body = resp.body().orEmpty()
            out += body
            val totalPages = resp.headers()["x-pagination-total-pages"]?.toIntOrNull() ?: 1
            if (page >= totalPages || body.isEmpty() || page > 50) break
            page++
        }
        return out
    }
}
