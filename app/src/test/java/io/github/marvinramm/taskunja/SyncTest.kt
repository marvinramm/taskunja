package io.github.marvinramm.taskunja

import androidx.test.core.app.ApplicationProvider
import androidx.test.ext.junit.runners.AndroidJUnit4
import io.github.marvinramm.taskunja.data.SyncRejectedException
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.Session
import io.github.marvinramm.taskunja.data.remote.VikunjaJson
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.long
import okhttp3.mockwebserver.Dispatcher
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.RecordedRequest
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.annotation.Config
import retrofit2.HttpException
import java.util.concurrent.ConcurrentHashMap

/** Sync against a small in-memory Vikunja server. The same cases are tested for the desktop apps. */
@RunWith(AndroidJUnit4::class)
@Config(sdk = [34])
class SyncTest {
    private val server = MockWebServer()
    private val remote = ConcurrentHashMap<Long, JsonObject>()
    private val refuse = ConcurrentHashMap<String, Int>()
    @Volatile private var onCall: ((String) -> Unit)? = null
    private var nextId = 100L

    private val app: TaskunjaApp get() = ApplicationProvider.getApplicationContext()
    private val repo get() = app.container.repository
    private suspend fun sync() = app.container.syncManager.sync().exceptionOrNull()
    private suspend fun open() = app.container.db.tasks().openTasks()
    private suspend fun pending() = app.container.db.tasks().pending().size

    @Before fun setUp() {
        server.dispatcher = object : Dispatcher() {
            override fun dispatch(request: RecordedRequest): MockResponse {
                val path = request.requestUrl!!.encodedPath.removePrefix("/api/v1/")
                val call = "${request.method} $path"
                onCall?.invoke(call)
                refuse[call]?.let { return MockResponse().setResponseCode(it).setBody("""{"message":"refused"}""") }
                val body = request.body.readUtf8().takeIf { it.isNotBlank() }?.let { VikunjaJson.parseToJsonElement(it).jsonObject }
                val id = path.split("/").getOrNull(1)?.toLongOrNull() ?: 0L
                val answer: JsonElement? = when {
                    call == "GET projects" -> VikunjaJson.parseToJsonElement("""[{"id":1,"title":"Inbox"}]""")
                    call == "GET labels" -> VikunjaJson.parseToJsonElement("""[{"id":7,"title":"work"}]""")
                    call == "GET user" -> VikunjaJson.parseToJsonElement("""{"id":1,"username":"alex","settings":{"default_project_id":1}}""")
                    call == "GET tasks" -> JsonArray(remote.values.filter { !it.getValue("done").jsonPrimitive.boolean })
                    call == "PUT projects/1/tasks" -> {
                        val new = nextId++
                        JsonObject(body!! + ("id" to JsonPrimitive(new))).also { remote[new] = it }
                    }
                    !path.startsWith("tasks/") || !remote.containsKey(id) -> null
                    path.endsWith("/labels/bulk") -> {
                        change(id, "labels" to body!!.getValue("labels"))
                        JsonObject(emptyMap())
                    }
                    request.method == "GET" -> remote[id]
                    request.method == "POST" -> body!!.also { remote[id] = it }
                    else -> null
                }
                return if (answer == null) MockResponse().setResponseCode(404).setBody("""{"message":"not found"}""")
                else MockResponse().setHeader("Content-Type", "application/json").setBody(answer.toString())
            }
        }
        server.start()
        runBlocking { app.container.settings.saveSession(Session(server.url("/api/v1/").toString(), "token", 0, "alex", "Alex")) }
    }

    @After fun tearDown() = server.shutdown()

    private fun json(s: String) = VikunjaJson.parseToJsonElement(s)
    private fun change(id: Long, vararg fields: Pair<String, JsonElement>) { remote[id] = JsonObject(remote.getValue(id) + fields) }
    private fun text(id: Long, field: String) = remote.getValue(id).getValue(field).jsonPrimitive.content
    private fun add(id: Long, title: String) {
        remote[id] = json("""{"id":$id,"title":"$title","project_id":1,"done":false,"due_date":"0001-01-01T00:00:00Z","custom_field":"keep me"}""").jsonObject
    }

    @Test fun changesOfAnotherDeviceSurvive() = runBlocking {
        add(1, "Title")
        assertNull(sync())
        repo.update(repo.getTask(1)!!.copy(dueDate = 1_800_000_000_000))
        change(1, "description" to JsonPrimitive("written in the web app"))
        assertNull(sync())
        assertEquals("written in the web app", text(1, "description"))
        assertEquals("keep me", text(1, "custom_field"))
        assertTrue(text(1, "due_date").startsWith("2027-01-15"))
        assertEquals("written in the web app", repo.getTask(1)!!.description)
        assertEquals(0, pending())
    }

    @Test fun labelsOfAnotherDeviceSurvive() = runBlocking {
        add(1, "Title")
        change(1, "labels" to json("""[{"id":7,"title":"work"},{"id":8,"title":"old"}]"""))
        sync()
        repo.update(repo.getTask(1)!!.let { it.copy(labels = listOf(it.labels[0], LabelRef(9, "local"))) })
        change(1, "labels" to json("""[{"id":7,"title":"work"},{"id":8,"title":"old"},{"id":10,"title":"web"}]"""))
        assertNull(sync())
        assertEquals(setOf(7L, 9L, 10L), remote.getValue(1).getValue("labels").jsonArray.map { it.jsonObject.getValue("id").jsonPrimitive.long }.toSet())
    }

    @Test fun editDuringTheSyncIsNotLost() = runBlocking {
        add(1, "Old")
        sync()
        repo.update(repo.getTask(1)!!.copy(title = "New"))
        // Back to the old title while "New" is on its way to the server.
        onCall = { call ->
            if (call == "POST tasks/1") {
                onCall = null
                runBlocking { repo.update(repo.getTask(1)!!.copy(title = "Old")) }
            }
        }
        sync()
        assertEquals("Old", repo.getTask(1)!!.title)
        assertNull(sync())
        assertEquals("Old", text(1, "title"))
        assertEquals(0, pending())
    }

    @Test fun undoAfterTheSyncReachesTheServer() = runBlocking {
        add(1, "Finish me")
        sync()
        val before = repo.getTask(1)!!
        repo.setDone(1, true)
        sync()
        assertTrue(open().isEmpty())
        repo.undo(before)
        assertNull(sync())
        assertEquals("false", text(1, "done"))
        assertEquals("Finish me", open().single().title)
    }

    @Test fun draftOpenedBeforeTheSyncKeepsNewerChanges() = runBlocking {
        add(1, "Title")
        sync()
        val opened = repo.getTask(1)!!
        change(1, "description" to JsonPrimitive("web"))
        sync()
        repo.edit(opened, opened.copy(title = "Typed meanwhile"))
        assertNull(sync())
        assertEquals("Typed meanwhile", text(1, "title"))
        assertEquals("web", text(1, "description"))
    }

    @Test fun refusedChangeDoesNotBlockTheOthers() = runBlocking {
        add(1, "One"); add(2, "Two")
        sync()
        repo.update(repo.getTask(2)!!.copy(title = "Two refused"))
        repo.update(repo.getTask(1)!!.copy(title = "One changed"))
        refuse["POST tasks/2"] = 403
        add(3, "New in the web app")

        val error = sync()
        assertTrue("$error", error is SyncRejectedException)
        assertTrue(error!!.message!!, "Two refused" in error.message!! && error.message!!.endsWith("403: refused"))
        assertEquals("One changed", text(1, "title"))
        assertNotNull(repo.getTask(3))
        assertEquals("Two refused", repo.getTask(2)!!.title) // kept and tried again
        assertEquals(1, pending())

        refuse.clear()
        assertNull(sync())
        assertEquals("Two refused", text(2, "title"))
    }

    @Test fun newTaskInDeletedProjectIsKept() = runBlocking {
        sync()
        repo.createTask(TaskEntity(id = 0, projectId = 9, title = "Homeless"))
        Thread.sleep(5) // temporary ids are timestamps
        repo.quickAdd("Fine")
        assertTrue(sync() is SyncRejectedException)
        assertEquals("Fine", remote.values.single().getValue("title").jsonPrimitive.content)
        assertEquals("Homeless", open().single { it.isLocalOnly }.title)
    }

    @Test fun serverProblemsStopTheSync() = runBlocking {
        add(1, "One")
        sync()
        repo.update(repo.getTask(1)!!.copy(title = "Changed"))
        for (status in listOf(401, 429, 502)) {
            refuse["GET tasks/1"] = status
            refuse["POST tasks/1"] = status
            assertEquals(status, (sync() as HttpException).code())
            assertEquals(1, pending())
        }
    }

    @Test fun tokenWithoutPermissionToReadSingleTasksStillSyncs() = runBlocking {
        add(1, "One")
        sync()
        repo.update(repo.getTask(1)!!.copy(title = "Changed"))
        refuse["GET tasks/1"] = 401
        assertNull(sync())
        assertEquals("Changed", text(1, "title"))
    }

    @Test fun failedLabelsDoNotCreateTheTaskTwice() = runBlocking {
        sync()
        repo.quickAdd("Buy milk *work")
        refuse["POST tasks/100/labels/bulk"] = 500
        assertTrue(sync() is SyncRejectedException)
        refuse.clear()
        assertNull(sync())
        assertEquals(setOf(100L), remote.keys.toSet())
        assertEquals("work", open().single().labels.single().title)
    }

    @Test fun taskDeletedElsewhereDisappears() = runBlocking {
        add(1, "Gone")
        sync()
        repo.update(repo.getTask(1)!!.copy(title = "Changed"))
        remote.remove(1)
        assertNull(sync())
        assertTrue(open().isEmpty())
    }
}
