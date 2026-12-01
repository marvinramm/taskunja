package io.github.marvinramm.taskunja.data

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

/** Two-way sync: pushes local changes (last write wins), then pulls projects, labels and open tasks. */
class SyncManager(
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
                    push(api)
                    pull(api)
                }
            }
            settings.setSyncResult(System.currentTimeMillis(), result.exceptionOrNull()?.userMessage())
            afterSync()
            result
        } finally {
            _running.value = false
        }
    }

    // ---- Push ----------------------------------------------------------------------------

    private suspend fun push(api: VikunjaApi) {
        val dao = db.tasks()
        val labelCache = mutableMapOf<String, LabelRef>()
        for (task in dao.pending()) {
            when {
                task.pendingDelete -> {
                    if (task.id > 0) {
                        try {
                            api.deleteTask(task.id)
                        } catch (e: HttpException) {
                            if (e.code() != 404 && e.code() != 403) throw e
                        }
                    }
                    dao.delete(task.id)
                }
                task.isLocalOnly -> {
                    val created = api.createTask(task.projectId, task.toJson(base = null)).toTaskEntity(task.syncStamp)
                    val labels = resolveLabels(api, task.labels, labelCache)
                    if (labels.isNotEmpty()) api.setTaskLabels(created.id, LabelBulkRequest(labels.map { it.toDto() })).close()
                    // Server-side reminders/positions are now authoritative; keep our labels.
                    // Edits made while the create request was running are carried over and pushed next round.
                    val latest = dao.get(task.id)
                    val merged = if (latest != null && latest != task) {
                        latest.copy(id = created.id, raw = created.raw, identifier = created.identifier, taskIndex = created.taskIndex)
                    } else {
                        created.copy(labels = labels)
                    }
                    IdRemap.put(task.id, created.id)
                    dao.replace(task.id, merged)
                }
                else -> {
                    var current = task
                    if (task.dirty) {
                        val base = task.baseJson() ?: api.task(task.id)
                        val updated = try {
                            api.updateTask(task.id, task.toJson(base)).toTaskEntity(task.syncStamp)
                        } catch (e: HttpException) {
                            if (e.code() == 404) { dao.delete(task.id); continue } else throw e
                        }
                        current = updated.copy(labels = task.labels, labelsDirty = task.labelsDirty)
                    }
                    if (task.labelsDirty) {
                        val labels = resolveLabels(api, task.labels, labelCache)
                        api.setTaskLabels(task.id, LabelBulkRequest(labels.map { it.toDto() })).close()
                        current = current.copy(labels = labels, labelsDirty = false)
                    }
                    // Only clear the flags if nothing changed locally while we were talking to the server.
                    val latest = dao.get(task.id)
                    if (latest == null || latest == task) dao.upsert(current.copy(dirty = false, labelsDirty = false))
                }
            }
        }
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
