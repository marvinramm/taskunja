package io.github.marvinramm.taskunja.data.remote

import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import okhttp3.MultipartBody
import okhttp3.ResponseBody
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.Multipart
import retrofit2.http.POST
import retrofit2.http.PUT
import retrofit2.http.Part
import retrofit2.http.Path
import retrofit2.http.Query
import retrofit2.http.Streaming

/** Vikunja REST API (base path /api/v1). Requires Vikunja 0.24 or newer (project views). */
interface VikunjaApi {

    @GET("info")
    suspend fun info(): InfoDto

    @POST("login")
    suspend fun login(@Body body: LoginRequest): TokenResponse

    @GET("user")
    suspend fun user(): UserDto

    @GET("routes")
    suspend fun routes(): Map<String, Map<String, JsonElement>>

    @PUT("tokens")
    suspend fun createToken(@Body body: ApiTokenCreate): ApiTokenDto

    @DELETE("tokens/{id}")
    suspend fun deleteToken(@Path("id") id: Long): MessageDto

    // Projects
    @GET("projects")
    suspend fun projects(
        @Query("page") page: Int,
        @Query("per_page") perPage: Int = 100,
        @Query("is_archived") archived: Boolean = false,
    ): Response<List<ProjectDto>>

    @PUT("projects")
    suspend fun createProject(@Body body: ProjectCreate): ProjectDto

    /** Raw project JSON – updates send the full object back so no field gets lost. */
    @GET("projects/{id}")
    suspend fun project(@Path("id") id: Long): JsonObject

    @POST("projects/{id}")
    suspend fun updateProject(@Path("id") id: Long, @Body body: JsonObject): ProjectDto

    @DELETE("projects/{id}")
    suspend fun deleteProject(@Path("id") id: Long): MessageDto

    @GET("projects/{id}/views")
    suspend fun projectViews(@Path("id") id: Long): List<ProjectViewDto>

    @GET("projects/{id}/views/{view}/tasks")
    suspend fun viewTasks(
        @Path("id") projectId: Long,
        @Path("view") viewId: Long,
        @Query("page") page: Int = 1,
        @Query("per_page") perPage: Int = 100,
        @Query("filter") filter: String? = null,
    ): JsonArray

    @PUT("projects/{id}/views/{view}/buckets")
    suspend fun createBucket(
        @Path("id") projectId: Long,
        @Path("view") viewId: Long,
        @Body body: BucketCreate,
    ): BucketDto

    @POST("projects/{id}/views/{view}/buckets/{bucket}/tasks")
    suspend fun moveTaskToBucket(
        @Path("id") projectId: Long,
        @Path("view") viewId: Long,
        @Path("bucket") bucketId: Long,
        @Body body: TaskBucketRequest,
    ): ResponseBody

    // Tasks
    @GET("tasks")
    suspend fun tasks(
        @Query("page") page: Int,
        @Query("per_page") perPage: Int = 250,
        @Query("filter") filter: String? = null,
        @Query("s") search: String? = null,
        @Query("sort_by") sortBy: String = "due_date",
        @Query("order_by") orderBy: String = "asc",
    ): Response<JsonArray>

    /** Endpoint name used by Vikunja < 1.0. */
    @GET("tasks/all")
    suspend fun tasksLegacy(
        @Query("page") page: Int,
        @Query("per_page") perPage: Int = 250,
        @Query("filter") filter: String? = null,
        @Query("s") search: String? = null,
        @Query("sort_by") sortBy: String = "due_date",
        @Query("order_by") orderBy: String = "asc",
    ): Response<JsonArray>

    @GET("tasks/{id}")
    suspend fun task(@Path("id") id: Long): JsonObject

    @PUT("projects/{id}/tasks")
    suspend fun createTask(@Path("id") projectId: Long, @Body body: JsonObject): JsonObject

    @POST("tasks/{id}")
    suspend fun updateTask(@Path("id") id: Long, @Body body: JsonObject): JsonObject

    @DELETE("tasks/{id}")
    suspend fun deleteTask(@Path("id") id: Long): MessageDto

    // Labels
    @GET("labels")
    suspend fun labels(@Query("page") page: Int, @Query("per_page") perPage: Int = 100): Response<List<LabelDto>>

    @PUT("labels")
    suspend fun createLabel(@Body body: LabelDto): LabelDto

    @POST("tasks/{id}/labels/bulk")
    suspend fun setTaskLabels(@Path("id") taskId: Long, @Body body: LabelBulkRequest): ResponseBody

    // Comments
    @GET("tasks/{id}/comments")
    suspend fun comments(@Path("id") taskId: Long): List<CommentDto>

    @PUT("tasks/{id}/comments")
    suspend fun addComment(@Path("id") taskId: Long, @Body body: CommentCreate): CommentDto

    @DELETE("tasks/{id}/comments/{cid}")
    suspend fun deleteComment(@Path("id") taskId: Long, @Path("cid") commentId: Long): MessageDto

    // Attachments
    @GET("tasks/{id}/attachments")
    suspend fun attachments(@Path("id") taskId: Long): List<AttachmentDto>

    @Multipart
    @PUT("tasks/{id}/attachments")
    suspend fun uploadAttachment(@Path("id") taskId: Long, @Part file: MultipartBody.Part): ResponseBody

    @Streaming
    @GET("tasks/{id}/attachments/{aid}")
    suspend fun downloadAttachment(@Path("id") taskId: Long, @Path("aid") attachmentId: Long): ResponseBody

    @DELETE("tasks/{id}/attachments/{aid}")
    suspend fun deleteAttachment(@Path("id") taskId: Long, @Path("aid") attachmentId: Long): MessageDto
}
