package io.github.marvinramm.taskunja.data.remote

import io.github.marvinramm.taskunja.BuildConfig
import io.github.marvinramm.taskunja.data.prefs.SettingsRepository
import kotlinx.serialization.json.Json
import okhttp3.Interceptor
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.logging.HttpLoggingInterceptor
import retrofit2.HttpException
import retrofit2.Retrofit
import retrofit2.converter.kotlinx.serialization.asConverterFactory
import java.io.IOException
import java.util.concurrent.TimeUnit

val VikunjaJson = Json {
    ignoreUnknownKeys = true
    explicitNulls = false
    encodeDefaults = true
    coerceInputValues = true
    isLenient = true
}

class NotLoggedInException : IllegalStateException("Not logged in")

class ApiProvider(private val settings: SettingsRepository) {

    private val baseClient: OkHttpClient by lazy {
        OkHttpClient.Builder()
            .connectTimeout(20, TimeUnit.SECONDS)
            .readTimeout(60, TimeUnit.SECONDS)
            .apply {
                if (BuildConfig.DEBUG) {
                    addInterceptor(HttpLoggingInterceptor().apply { level = HttpLoggingInterceptor.Level.BASIC })
                }
            }
            .build()
    }

    @Volatile private var cached: Pair<String, VikunjaApi>? = null

    /** Used by the screenshot tests: every network call fails immediately as if offline. */
    @Volatile var forceOffline = false

    /** API bound to the logged-in session; the token is read on every request. */
    fun api(): VikunjaApi {
        if (forceOffline) throw IOException("offline")
        val session = settings.currentSession ?: throw NotLoggedInException()
        cached?.let { (url, api) -> if (url == session.apiUrl) return api }
        val api = build(session.apiUrl) { settings.currentSession?.token }
        cached = session.apiUrl to api
        return api
    }

    fun isLoggedIn() = settings.currentSession != null

    /** Unbound API used during login. */
    fun apiFor(apiUrl: String, token: String? = null): VikunjaApi = build(apiUrl) { token }

    /** Authorized client for streaming downloads (attachments). */
    fun authorizedClient(): OkHttpClient = baseClient.newBuilder()
        .addInterceptor(authInterceptor { settings.currentSession?.token })
        .build()

    private fun authInterceptor(token: () -> String?) = Interceptor { chain ->
        val t = token()
        val req = chain.request().newBuilder().header("Accept", "application/json")
        if (!t.isNullOrBlank()) req.header("Authorization", "Bearer $t")
        chain.proceed(req.build())
    }

    private fun build(apiUrl: String, token: () -> String?): VikunjaApi {
        val client = baseClient.newBuilder().addInterceptor(authInterceptor(token)).build()
        return Retrofit.Builder()
            .baseUrl(apiUrl)
            .client(client)
            .addConverterFactory(VikunjaJson.asConverterFactory("application/json".toMediaType()))
            .build()
            .create(VikunjaApi::class.java)
    }

    companion object {
        /** "tasks.example.com" -> "https://tasks.example.com/api/v1/" */
        fun normalizeServerUrl(input: String): String {
            var url = input.trim().trimEnd('/')
            if (!url.startsWith("http://", true) && !url.startsWith("https://", true)) url = "https://$url"
            url = url.removeSuffix("/api/v1").trimEnd('/')
            return "$url/api/v1/"
        }

        /** Web frontend URL derived from the API url. */
        fun frontendUrl(apiUrl: String): String = apiUrl.removeSuffix("/").removeSuffix("/api/v1")
    }
}

/** Translates network errors to short, user facing messages. */
fun Throwable.userMessage(german: Boolean = java.util.Locale.getDefault().language == "de"): String = when (this) {
    is NotLoggedInException -> if (german) "Nicht angemeldet" else "Not logged in"
    is HttpException -> {
        val body = runCatching { response()?.errorBody()?.string() }.getOrNull()
        val msg = body?.let { runCatching { VikunjaJson.decodeFromString(MessageDto.serializer(), it).message }.getOrNull() }
        when {
            code() == 401 -> if (german) "Anmeldung abgelaufen – bitte erneut anmelden" else "Session expired – please sign in again"
            !msg.isNullOrBlank() -> "${code()}: $msg"
            else -> "HTTP ${code()}"
        }
    }
    is IOException -> if (german) "Keine Verbindung zum Server" else "Cannot reach the server"
    else -> message ?: javaClass.simpleName
}
