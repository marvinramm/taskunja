package io.github.marvinramm.taskunja.data.remote

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.intOrNull

@Serializable
data class InfoDto(
    val version: String = "",
    @SerialName("frontend_url") val frontendUrl: String = "",
    val motd: String = "",
    @SerialName("caldav_enabled") val caldavEnabled: Boolean = false,
    @SerialName("task_attachments_enabled") val attachmentsEnabled: Boolean = true,
    @SerialName("task_comments_enabled") val commentsEnabled: Boolean = true,
    @SerialName("totp_enabled") val totpEnabled: Boolean = false,
    val auth: AuthInfoDto? = null,
)

@Serializable
data class AuthInfoDto(
    val local: LocalAuthDto? = null,
    @SerialName("openid_connect") val openId: OpenIdDto? = null,
)

@Serializable
data class LocalAuthDto(val enabled: Boolean = true)

@Serializable
data class OpenIdDto(val enabled: Boolean = false, val providers: List<OpenIdProviderDto>? = null)

@Serializable
data class OpenIdProviderDto(val key: String = "", val name: String = "")

@Serializable
data class LoginRequest(
    val username: String,
    val password: String,
    @SerialName("long_token") val longToken: Boolean = true,
    @SerialName("totp_passcode") val totpPasscode: String? = null,
)

@Serializable
data class TokenResponse(val token: String = "")

@Serializable
data class UserDto(
    val id: Long = 0,
    val username: String = "",
    val name: String = "",
    val email: String? = null,
    val settings: UserSettingsDto? = null,
) {
    val displayName: String get() = name.ifBlank { username }
}

@Serializable
data class UserSettingsDto(
    @SerialName("default_project_id") val defaultProjectId: Long = 0,
    val timezone: String = "",
)

@Serializable
data class ProjectDto(
    val id: Long = 0,
    val title: String = "",
    val description: String = "",
    val identifier: String = "",
    @SerialName("hex_color") val hexColor: String = "",
    @SerialName("parent_project_id") val parentProjectId: Long = 0,
    @SerialName("is_archived") val isArchived: Boolean = false,
    @SerialName("is_favorite") val isFavorite: Boolean = false,
    val position: Double = 0.0,
    val views: List<ProjectViewDto>? = null,
)

@Serializable
data class ProjectViewDto(
    val id: Long = 0,
    val title: String = "",
    @SerialName("project_id") val projectId: Long = 0,
    /** String ("list", "kanban", …) on current servers; older builds used ints. */
    @SerialName("view_kind") val viewKind: JsonElement? = null,
    val position: Double = 0.0,
    @SerialName("done_bucket_id") val doneBucketId: Long = 0,
    @SerialName("default_bucket_id") val defaultBucketId: Long = 0,
) {
    val kind: String
        get() {
            val p = viewKind as? JsonPrimitive ?: return "list"
            return p.intOrNull?.let { listOf("list", "gantt", "table", "kanban").getOrElse(it) { "list" } }
                ?: p.content
        }
}

@Serializable
data class ProjectCreate(
    val title: String,
    @SerialName("hex_color") val hexColor: String = "",
    @SerialName("parent_project_id") val parentProjectId: Long = 0,
)

/** Full project body for POST /projects/{id} (Vikunja overwrites every field it receives). */
@Serializable
data class ProjectUpdate(
    val id: Long,
    val title: String,
    val description: String,
    val identifier: String,
    @SerialName("hex_color") val hexColor: String,
    @SerialName("parent_project_id") val parentProjectId: Long,
    @SerialName("is_archived") val isArchived: Boolean,
    @SerialName("is_favorite") val isFavorite: Boolean,
    val position: Double,
)

@Serializable
data class LabelDto(
    val id: Long = 0,
    val title: String = "",
    val description: String = "",
    @SerialName("hex_color") val hexColor: String = "",
)

@Serializable
data class ReminderDto(
    val reminder: String? = null,
    @SerialName("relative_period") val relativePeriod: Long = 0,
    @SerialName("relative_to") val relativeTo: String = "",
)

/** Typed view of a task. The raw JSON object is kept separately so updates never drop unknown fields. */
@Serializable
data class TaskDto(
    val id: Long = 0,
    val title: String = "",
    val description: String = "",
    val done: Boolean = false,
    @SerialName("done_at") val doneAt: String? = null,
    @SerialName("due_date") val dueDate: String? = null,
    @SerialName("start_date") val startDate: String? = null,
    @SerialName("end_date") val endDate: String? = null,
    val priority: Int = 0,
    @SerialName("percent_done") val percentDone: Double = 0.0,
    @SerialName("hex_color") val hexColor: String = "",
    @SerialName("is_favorite") val isFavorite: Boolean = false,
    @SerialName("repeat_after") val repeatAfter: Long = 0,
    @SerialName("repeat_mode") val repeatMode: Int = 0,
    @SerialName("project_id") val projectId: Long = 0,
    @SerialName("bucket_id") val bucketId: Long = 0,
    val position: Double = 0.0,
    val identifier: String = "",
    val index: Long = 0,
    val labels: List<LabelDto>? = null,
    val reminders: List<ReminderDto>? = null,
    val assignees: List<UserDto>? = null,
    val attachments: List<JsonObject>? = null,
    @SerialName("comment_count") val commentCount: Int? = null,
    val created: String? = null,
    val updated: String? = null,
)

@Serializable
data class BucketDto(
    val id: Long = 0,
    val title: String = "",
    val limit: Int = 0,
    val position: Double = 0.0,
    val count: Int = 0,
    @SerialName("project_view_id") val projectViewId: Long = 0,
    val tasks: List<JsonObject>? = null,
)

@Serializable
data class BucketCreate(val title: String)

@Serializable
data class TaskBucketRequest(
    @SerialName("task_id") val taskId: Long,
    @SerialName("bucket_id") val bucketId: Long,
    @SerialName("project_view_id") val projectViewId: Long,
)

@Serializable
data class LabelBulkRequest(val labels: List<LabelDto>)

@Serializable
data class CommentDto(
    val id: Long = 0,
    val comment: String = "",
    val author: UserDto? = null,
    val created: String? = null,
    val updated: String? = null,
)

@Serializable
data class CommentCreate(val comment: String)

@Serializable
data class FileDto(
    val id: Long = 0,
    val name: String = "",
    val mime: String = "",
    val size: Long = 0,
)

@Serializable
data class AttachmentDto(
    val id: Long = 0,
    @SerialName("task_id") val taskId: Long = 0,
    val file: FileDto = FileDto(),
    val created: String? = null,
)

@Serializable
data class ApiTokenCreate(
    val title: String,
    val permissions: Map<String, List<String>>,
    @SerialName("expires_at") val expiresAt: String,
)

@Serializable
data class ApiTokenDto(
    val id: Long = 0,
    val title: String = "",
    val token: String = "",
)

@Serializable
data class MessageDto(val message: String = "")
