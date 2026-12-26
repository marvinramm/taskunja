package io.github.marvinramm.taskunja.data

import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.Reminder
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.remote.LabelDto
import io.github.marvinramm.taskunja.data.remote.ProjectDto
import io.github.marvinramm.taskunja.data.remote.TaskDto
import io.github.marvinramm.taskunja.data.remote.VikunjaJson
import io.github.marvinramm.taskunja.util.DateUtil
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonArray
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.longOrNull
import kotlinx.serialization.json.put

fun JsonObject.toTaskEntity(stamp: Long = 0): TaskEntity {
    val dto = VikunjaJson.decodeFromJsonElement(TaskDto.serializer(), this)
    return TaskEntity(
        id = dto.id,
        projectId = dto.projectId,
        title = dto.title,
        description = dto.description,
        done = dto.done,
        doneAt = DateUtil.parse(dto.doneAt),
        dueDate = DateUtil.parse(dto.dueDate),
        startDate = DateUtil.parse(dto.startDate),
        endDate = DateUtil.parse(dto.endDate),
        priority = dto.priority,
        percentDone = dto.percentDone,
        hexColor = dto.hexColor.removePrefix("#"),
        isFavorite = dto.isFavorite,
        repeatAfter = dto.repeatAfter,
        repeatMode = dto.repeatMode,
        bucketId = dto.bucketId,
        position = dto.position,
        identifier = dto.identifier,
        taskIndex = dto.index,
        labels = dto.labels.orEmpty().map { LabelRef(it.id, it.title, it.hexColor.removePrefix("#")) },
        reminders = dto.reminders.orEmpty().map {
            if (it.relativeTo.isBlank()) Reminder(absolute = DateUtil.parse(it.reminder))
            else Reminder(relativePeriod = it.relativePeriod, relativeTo = it.relativeTo)
        },
        commentCount = dto.commentCount ?: 0,
        attachmentCount = dto.attachments?.size ?: 0,
        assigneeCount = dto.assignees?.size ?: 0,
        created = DateUtil.parse(dto.created),
        updated = DateUtil.parse(dto.updated),
        raw = toString(),
        syncStamp = stamp,
    )
}

fun TaskEntity.baseJson(): JsonObject? =
    raw?.let { runCatching { VikunjaJson.parseToJsonElement(it).jsonObject }.getOrNull() }

/** The task as the server last sent it, without local changes; null if it is not known. */
fun TaskEntity.serverVersion(): TaskEntity? = baseJson()?.toTaskEntity(syncStamp)

/** Labels are sent in a call of their own: put them into the stored server version as well. */
fun TaskEntity.withServerLabels(labels: List<LabelRef>): TaskEntity {
    val base = baseJson() ?: return copy(labels = labels)
    val array = buildJsonArray { labels.forEach { add(VikunjaJson.encodeToJsonElement(LabelDto.serializer(), it.toDto())) } }
    return copy(labels = labels, raw = JsonObject(base + ("labels" to array)).toString())
}

private fun dateJson(millis: Long?) = millis?.let { JsonPrimitive(DateUtil.format(it)) } ?: JsonNull

/** Builds the request body for create/update. Fields Taskunja does not edit are taken over from the last server state. */
fun TaskEntity.toJson(base: JsonObject? = baseJson()): JsonObject = buildJsonObject {
    base?.forEach { (k, v) -> put(k, v) }
    val baseProject = (base?.get("project_id") as? JsonPrimitive)?.longOrNull
    if (id > 0) put("id", id)
    put("title", title)
    put("description", description)
    put("done", done)
    put("due_date", dateJson(dueDate))
    put("start_date", dateJson(startDate))
    put("end_date", dateJson(endDate))
    put("priority", priority)
    put("percent_done", percentDone)
    put("hex_color", hexColor)
    put("is_favorite", isFavorite)
    put("repeat_after", repeatAfter)
    put("repeat_mode", repeatMode)
    put("project_id", projectId)
    if (baseProject != null && baseProject != projectId) put("bucket_id", 0) else if (bucketId > 0) put("bucket_id", bucketId)
    put("reminders", buildJsonArray {
        reminders.forEach { r ->
            add(buildJsonObject {
                if (r.relativeTo.isNullOrBlank()) {
                    put("reminder", dateJson(r.absolute))
                } else {
                    put("relative_period", r.relativePeriod)
                    put("relative_to", r.relativeTo)
                }
            })
        }
    })
    if (base == null) {
        // New task: labels are attached in a separate call after creation.
        put("labels", JsonArray(emptyList()))
    }
}

fun ProjectDto.toEntity(stamp: Long): ProjectEntity {
    val list = views?.firstOrNull { it.kind == "list" }
    val kanban = views?.firstOrNull { it.kind == "kanban" }
    return ProjectEntity(
        id = id,
        title = title,
        description = description,
        identifier = identifier,
        hexColor = hexColor.removePrefix("#"),
        parentId = parentProjectId,
        isArchived = isArchived,
        isFavorite = isFavorite,
        position = position,
        listViewId = list?.id ?: 0,
        kanbanViewId = kanban?.id ?: 0,
        doneBucketId = kanban?.doneBucketId ?: 0,
        syncStamp = stamp,
    )
}

fun LabelDto.toEntity(stamp: Long) = LabelEntity(id, title, description, hexColor.removePrefix("#"), stamp)

fun LabelRef.toDto() = LabelDto(id = id, title = title, hexColor = hexColor)
