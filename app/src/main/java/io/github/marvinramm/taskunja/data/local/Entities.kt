package io.github.marvinramm.taskunja.data.local

import androidx.room.Entity
import androidx.room.Index
import androidx.room.PrimaryKey
import androidx.room.TypeConverter
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import kotlinx.serialization.json.Json

@Serializable
data class LabelRef(val id: Long, val title: String, val hexColor: String = "")

/**
 * A reminder is either absolute ([absolute] in epoch millis) or relative to one of the
 * task dates ([relativeTo] = "due_date" | "start_date" | "end_date", [relativePeriod] in seconds, negative = before).
 */
@Serializable
data class Reminder(
    val absolute: Long? = null,
    val relativePeriod: Long = 0,
    val relativeTo: String? = null,
) {
    fun resolve(task: TaskEntity): Long? {
        if (relativeTo.isNullOrBlank()) return absolute
        val base = when (relativeTo) {
            "start_date" -> task.startDate
            "end_date" -> task.endDate
            else -> task.dueDate
        } ?: return null
        return base + relativePeriod * 1000
    }
}

@Entity(tableName = "tasks", indices = [Index("projectId"), Index("dueDate")])
data class TaskEntity(
    /** Server id, or a negative temporary id for tasks created offline. */
    @PrimaryKey val id: Long,
    val projectId: Long,
    val title: String,
    val description: String = "",
    val done: Boolean = false,
    val doneAt: Long? = null,
    val dueDate: Long? = null,
    val startDate: Long? = null,
    val endDate: Long? = null,
    val priority: Int = 0,
    val percentDone: Double = 0.0,
    val hexColor: String = "",
    val isFavorite: Boolean = false,
    val repeatAfter: Long = 0,
    val repeatMode: Int = 0,
    val bucketId: Long = 0,
    val position: Double = 0.0,
    val identifier: String = "",
    val taskIndex: Long = 0,
    val labels: List<LabelRef> = emptyList(),
    val reminders: List<Reminder> = emptyList(),
    val commentCount: Int = 0,
    val attachmentCount: Int = 0,
    val assigneeCount: Int = 0,
    val created: Long? = null,
    val updated: Long? = null,
    /** Last JSON received from the server; used as base for updates so no unknown field gets lost. */
    val raw: String? = null,
    val dirty: Boolean = false,
    val labelsDirty: Boolean = false,
    val pendingDelete: Boolean = false,
    val syncStamp: Long = 0,
) {
    val isLocalOnly: Boolean get() = id < 0
    val isRepeating: Boolean get() = repeatAfter > 0 || repeatMode == 1
}

@Entity(tableName = "projects")
data class ProjectEntity(
    @PrimaryKey val id: Long,
    val title: String,
    val description: String = "",
    val identifier: String = "",
    val hexColor: String = "",
    val parentId: Long = 0,
    val isArchived: Boolean = false,
    val isFavorite: Boolean = false,
    val position: Double = 0.0,
    val listViewId: Long = 0,
    val kanbanViewId: Long = 0,
    val doneBucketId: Long = 0,
    val syncStamp: Long = 0,
)

@Entity(tableName = "labels")
data class LabelEntity(
    @PrimaryKey val id: Long,
    val title: String,
    val description: String = "",
    val hexColor: String = "",
    val syncStamp: Long = 0,
)

data class ProjectCount(val projectId: Long, val count: Int)

class Converters {
    private val json = Json { ignoreUnknownKeys = true }

    @TypeConverter
    fun labelsToString(v: List<LabelRef>): String = json.encodeToString(ListSerializer(LabelRef.serializer()), v)

    @TypeConverter
    fun stringToLabels(v: String?): List<LabelRef> =
        if (v.isNullOrBlank()) emptyList() else json.decodeFromString(ListSerializer(LabelRef.serializer()), v)

    @TypeConverter
    fun remindersToString(v: List<Reminder>): String = json.encodeToString(ListSerializer(Reminder.serializer()), v)

    @TypeConverter
    fun stringToReminders(v: String?): List<Reminder> =
        if (v.isNullOrBlank()) emptyList() else json.decodeFromString(ListSerializer(Reminder.serializer()), v)
}
