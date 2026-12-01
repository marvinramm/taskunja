package com.vta.vikunja.data

import android.os.Build
import com.vta.vikunja.data.prefs.Session
import com.vta.vikunja.data.prefs.SettingsRepository
import com.vta.vikunja.data.remote.ApiProvider
import com.vta.vikunja.data.remote.ApiTokenCreate
import com.vta.vikunja.data.remote.InfoDto
import com.vta.vikunja.data.remote.LoginRequest
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

class AuthRepository(
    private val apiProvider: ApiProvider,
    private val settings: SettingsRepository,
) {
    suspend fun checkServer(input: String): Pair<String, InfoDto> = withContext(Dispatchers.IO) {
        val url = ApiProvider.normalizeServerUrl(input)
        url to apiProvider.apiFor(url).info()
    }

    /**
     * Logs in with username/password. If [createApiToken] is set, VTA creates a long-lived API token for
     * itself so the session does not expire after the JWT lifetime. Falls back to the JWT if that fails.
     */
    suspend fun loginWithPassword(
        apiUrl: String,
        username: String,
        password: String,
        totp: String?,
        createApiToken: Boolean,
    ): Session = withContext(Dispatchers.IO) {
        val jwt = apiProvider.apiFor(apiUrl).login(
            LoginRequest(username.trim(), password, longToken = true, totpPasscode = totp?.takeIf { it.isNotBlank() })
        ).token
        val authed = apiProvider.apiFor(apiUrl, jwt)
        val user = authed.user()
        var token = jwt
        var tokenId = 0L
        if (createApiToken) {
            runCatching {
                val permissions = authed.routes().mapValues { (_, routes) -> routes.keys.toList() }
                val created = authed.createToken(
                    ApiTokenCreate(
                        title = "VTA Android (${Build.MANUFACTURER} ${Build.MODEL})".take(250),
                        permissions = permissions,
                        expiresAt = "2099-12-31T23:59:59Z",
                    )
                )
                if (created.token.isNotBlank()) {
                    // Verify the token actually works before relying on it.
                    apiProvider.apiFor(apiUrl, created.token).user()
                    token = created.token
                    tokenId = created.id
                }
            }
        }
        val session = Session(apiUrl, token, tokenId, user.username, user.displayName)
        settings.saveSession(session)
        session
    }

    suspend fun loginWithToken(apiUrl: String, token: String): Session = withContext(Dispatchers.IO) {
        val user = apiProvider.apiFor(apiUrl, token.trim()).user()
        val session = Session(apiUrl, token.trim(), 0, user.username, user.displayName)
        settings.saveSession(session)
        session
    }

    /** Revokes the token VTA created (best effort) and clears the session. */
    suspend fun logout() = withContext(Dispatchers.IO) {
        val s = settings.currentSession
        if (s != null && s.tokenId > 0) runCatching { apiProvider.api().deleteToken(s.tokenId) }
        settings.clearSession()
    }
}
