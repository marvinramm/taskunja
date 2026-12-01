package io.github.marvinramm.taskunja.ui.screens

import android.app.Application
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.Dns
import androidx.compose.material.icons.outlined.Key
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material.icons.outlined.Person
import androidx.compose.material.icons.outlined.Pin
import androidx.compose.material.icons.outlined.TaskAlt
import androidx.compose.material.icons.outlined.Visibility
import androidx.compose.material.icons.outlined.VisibilityOff
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.PrimaryTabRow
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Tab
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.remote.InfoDto
import io.github.marvinramm.taskunja.data.remote.userMessage
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch

class LoginViewModel(app: Application) : AndroidViewModel(app) {
    private val auth = app.container.auth
    val loading = MutableStateFlow(false)
    val error = MutableStateFlow<String?>(null)
    val server = MutableStateFlow<Pair<String, InfoDto>?>(null)

    fun check(url: String) = viewModelScope.launch {
        loading.value = true; error.value = null
        runCatching { auth.checkServer(url) }
            .onSuccess { server.value = it }
            .onFailure { error.value = it.userMessage() }
        loading.value = false
    }

    fun loginPassword(user: String, pass: String, totp: String, createToken: Boolean, onDone: () -> Unit) = viewModelScope.launch {
        val url = server.value?.first ?: return@launch
        loading.value = true; error.value = null
        runCatching { auth.loginWithPassword(url, user, pass, totp, createToken) }
            .onSuccess { onDone() }
            .onFailure { error.value = it.userMessage() }
        loading.value = false
    }

    fun loginToken(token: String, onDone: () -> Unit) = viewModelScope.launch {
        val url = server.value?.first ?: return@launch
        loading.value = true; error.value = null
        runCatching { auth.loginWithToken(url, token) }
            .onSuccess { onDone() }
            .onFailure { error.value = it.userMessage() }
        loading.value = false
    }

    fun reset() { server.value = null; error.value = null }
}

@OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class)
@Composable
fun LoginScreen(onLoggedIn: () -> Unit) {
    val lvm: LoginViewModel = viewModel()
    val loading by lvm.loading.collectAsStateWithLifecycle()
    val error by lvm.error.collectAsStateWithLifecycle()
    val server by lvm.server.collectAsStateWithLifecycle()

    var url by rememberSaveable { mutableStateOf("") }
    var user by rememberSaveable { mutableStateOf("") }
    var pass by rememberSaveable { mutableStateOf("") }
    var totp by rememberSaveable { mutableStateOf("") }
    var token by rememberSaveable { mutableStateOf("") }
    var createToken by rememberSaveable { mutableStateOf(true) }
    var showPass by rememberSaveable { mutableStateOf(false) }
    var tab by rememberSaveable { mutableIntStateOf(0) }

    Scaffold { padding ->
        Box(Modifier.padding(padding).fillMaxSize().systemBarsPadding().imePadding(), contentAlignment = Alignment.TopCenter) {
            Column(
                Modifier.widthIn(max = 480.dp).fillMaxWidth().verticalScroll(rememberScrollState()).padding(24.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(14.dp),
            ) {
                Spacer(Modifier.height(24.dp))
                Box(
                    Modifier.size(88.dp).clip(RoundedCornerShape(28.dp)).background(MaterialTheme.colorScheme.primary),
                    contentAlignment = Alignment.Center,
                ) {
                    Icon(Icons.Outlined.TaskAlt, null, tint = MaterialTheme.colorScheme.onPrimary, modifier = Modifier.size(52.dp))
                }
                Text("Taskunja", style = MaterialTheme.typography.headlineLarge)
                Text(
                    stringResource(R.string.login_subtitle),
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    textAlign = TextAlign.Center,
                )
                Spacer(Modifier.height(8.dp))

                OutlinedTextField(
                    value = url,
                    onValueChange = { url = it; if (server != null) lvm.reset() },
                    label = { Text(stringResource(R.string.server_url)) },
                    placeholder = { Text("tasks.example.com") },
                    leadingIcon = { Icon(Icons.Outlined.Dns, null) },
                    trailingIcon = { if (server != null) Icon(Icons.Outlined.CheckCircle, null, tint = MaterialTheme.colorScheme.primary) },
                    singleLine = true,
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri, imeAction = ImeAction.Go),
                    keyboardActions = androidx.compose.foundation.text.KeyboardActions(onGo = { if (url.isNotBlank()) lvm.check(url) }),
                    modifier = Modifier.fillMaxWidth(),
                )

                server?.let { (_, info) ->
                    Card(
                        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.secondaryContainer),
                        modifier = Modifier.fillMaxWidth(),
                    ) {
                        Column(Modifier.padding(14.dp)) {
                            Text(stringResource(R.string.server_found, info.version.ifBlank { "?" }), style = MaterialTheme.typography.labelLarge)
                            if (info.motd.isNotBlank()) Text(info.motd, style = MaterialTheme.typography.bodySmall)
                            val oidc = info.auth?.openId?.providers.orEmpty()
                            if (info.auth?.openId?.enabled == true && oidc.isNotEmpty()) {
                                Text(stringResource(R.string.oidc_hint, oidc.joinToString { it.name }), style = MaterialTheme.typography.bodySmall)
                            }
                        }
                    }
                }

                if (server == null) {
                    Button(onClick = { lvm.check(url) }, enabled = url.isNotBlank() && !loading, modifier = Modifier.fillMaxWidth()) {
                        Text(stringResource(R.string.connect))
                    }
                }

                AnimatedVisibility(server != null) {
                    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        PrimaryTabRow(selectedTabIndex = tab) {
                            Tab(selected = tab == 0, onClick = { tab = 0 }, text = { Text(stringResource(R.string.login_password)) })
                            Tab(selected = tab == 1, onClick = { tab = 1 }, text = { Text(stringResource(R.string.login_token)) })
                        }
                        if (tab == 0) {
                            OutlinedTextField(
                                value = user, onValueChange = { user = it },
                                label = { Text(stringResource(R.string.username)) },
                                leadingIcon = { Icon(Icons.Outlined.Person, null) },
                                singleLine = true, modifier = Modifier.fillMaxWidth(),
                            )
                            OutlinedTextField(
                                value = pass, onValueChange = { pass = it },
                                label = { Text(stringResource(R.string.password)) },
                                leadingIcon = { Icon(Icons.Outlined.Lock, null) },
                                trailingIcon = {
                                    IconButton(onClick = { showPass = !showPass }) {
                                        Icon(if (showPass) Icons.Outlined.VisibilityOff else Icons.Outlined.Visibility, null)
                                    }
                                },
                                visualTransformation = if (showPass) VisualTransformation.None else PasswordVisualTransformation(),
                                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                                singleLine = true, modifier = Modifier.fillMaxWidth(),
                            )
                            OutlinedTextField(
                                value = totp, onValueChange = { totp = it.filter(Char::isDigit).take(6) },
                                label = { Text(stringResource(R.string.totp_optional)) },
                                leadingIcon = { Icon(Icons.Outlined.Pin, null) },
                                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
                                singleLine = true, modifier = Modifier.fillMaxWidth(),
                            )
                            Row(
                                Modifier.fillMaxWidth().clickable { createToken = !createToken },
                                verticalAlignment = Alignment.CenterVertically,
                            ) {
                                Checkbox(checked = createToken, onCheckedChange = { createToken = it })
                                Column {
                                    Text(stringResource(R.string.create_api_token), style = MaterialTheme.typography.bodyMedium)
                                    Text(
                                        stringResource(R.string.create_api_token_desc),
                                        style = MaterialTheme.typography.bodySmall,
                                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                                    )
                                }
                            }
                            Button(
                                onClick = { lvm.loginPassword(user, pass, totp, createToken, onLoggedIn) },
                                enabled = user.isNotBlank() && pass.isNotBlank() && !loading,
                                modifier = Modifier.fillMaxWidth(),
                            ) { Text(stringResource(R.string.login)) }
                        } else {
                            OutlinedTextField(
                                value = token, onValueChange = { token = it.trim() },
                                label = { Text(stringResource(R.string.api_token)) },
                                leadingIcon = { Icon(Icons.Outlined.Key, null) },
                                singleLine = true, modifier = Modifier.fillMaxWidth(),
                            )
                            Text(
                                stringResource(R.string.api_token_hint),
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                            Button(
                                onClick = { lvm.loginToken(token, onLoggedIn) },
                                enabled = token.isNotBlank() && !loading,
                                modifier = Modifier.fillMaxWidth(),
                            ) { Text(stringResource(R.string.login)) }
                        }
                        TextButton(onClick = { lvm.reset() }, modifier = Modifier.align(Alignment.CenterHorizontally)) {
                            Text(stringResource(R.string.change_server))
                        }
                    }
                }

                if (loading) CircularProgressIndicator()
                error?.let { Text(it, color = MaterialTheme.colorScheme.error, textAlign = TextAlign.Center) }

                Spacer(Modifier.height(16.dp))
                Text(
                    stringResource(R.string.made_by),
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
    }
}
