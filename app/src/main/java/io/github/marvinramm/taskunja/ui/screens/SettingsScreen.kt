package io.github.marvinramm.taskunja.ui.screens

import android.app.AlarmManager
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.Logout
import androidx.compose.material.icons.outlined.AccessTime
import androidx.compose.material.icons.outlined.AccountCircle
import androidx.compose.material.icons.outlined.Alarm
import androidx.compose.material.icons.outlined.Code
import androidx.compose.material.icons.outlined.ColorLens
import androidx.compose.material.icons.outlined.DarkMode
import androidx.compose.material.icons.outlined.Folder
import androidx.compose.material.icons.outlined.Gavel
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material.icons.outlined.Language
import androidx.compose.material.icons.outlined.NewReleases
import androidx.compose.material.icons.outlined.Notifications
import androidx.compose.material.icons.outlined.NotificationsActive
import androidx.compose.material.icons.outlined.Palette
import androidx.compose.material.icons.outlined.Sync
import androidx.compose.material.icons.outlined.SystemUpdate
import androidx.compose.material.icons.outlined.Widgets
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ListItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavHostController
import io.github.marvinramm.taskunja.BuildConfig
import io.github.marvinramm.taskunja.feedback.DoneTone
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.showThirdPartyNotices
import androidx.compose.material3.RadioButton
import androidx.compose.material.icons.outlined.Vibration
import androidx.compose.material.icons.outlined.MusicNote
import androidx.compose.material.icons.automirrored.outlined.VolumeUp
import io.github.marvinramm.taskunja.update.UpdateState
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.prefs.ThemeMode
import io.github.marvinramm.taskunja.data.remote.ApiProvider
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.ConfirmDialog
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.util.DateUtil

const val GITHUB_URL = "https://github.com/marvinramm/taskunja"

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsScreen(vm: MainViewModel, nav: NavHostController) {
    val settings by vm.settings.collectAsStateWithLifecycle()
    val session by vm.session.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    val pending by vm.pendingCount.collectAsStateWithLifecycle()
    val syncing by vm.syncing.collectAsStateWithLifecycle()
    val update by vm.update.collectAsStateWithLifecycle()
    val context = LocalContext.current
    var confirmLogout by remember { mutableStateOf(false) }
    var projectMenu by remember { mutableStateOf(false) }
    var hourMenu by remember { mutableStateOf(false) }
    var toneMenu by remember { mutableStateOf(false) }
    var intervalMenu by remember { mutableStateOf(false) }

    fun open(url: String) = runCatching { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url))) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.settings)) },
                navigationIcon = { IconButton(onClick = { nav.popBackStack() }) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) } },
            )
        },
    ) { padding ->
        LazyColumn(Modifier.padding(padding).fillMaxSize(), contentPadding = PaddingValues(bottom = 32.dp)) {
            // Account
            item {
                SectionHeader(stringResource(R.string.account))
                ListItem(
                    headlineContent = { Text(session?.displayName?.ifBlank { session?.username } ?: "") },
                    supportingContent = {
                        Column {
                            Text(session?.apiUrl?.let { ApiProvider.frontendUrl(it) } ?: "")
                            Text(
                                stringResource(if ((session?.tokenId ?: 0) > 0) R.string.auth_api_token_auto else R.string.auth_token),
                                style = MaterialTheme.typography.labelSmall,
                            )
                        }
                    },
                    leadingContent = { Icon(Icons.Outlined.AccountCircle, null) },
                )
            }

            // Appearance
            item {
                SectionHeader(stringResource(R.string.appearance))
                Row(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    SingleChoiceSegmentedButtonRow(Modifier.fillMaxWidth()) {
                        val modes = listOf(
                            ThemeMode.SYSTEM to R.string.theme_system,
                            ThemeMode.LIGHT to R.string.theme_light,
                            ThemeMode.DARK to R.string.theme_dark,
                        )
                        modes.forEachIndexed { i, (mode, label) ->
                            SegmentedButton(
                                selected = settings.theme == mode,
                                onClick = { vm.updateSettings { it.copy(theme = mode) } },
                                shape = SegmentedButtonDefaults.itemShape(i, modes.size),
                            ) { Text(stringResource(label)) }
                        }
                    }
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                    SwitchRow(Icons.Outlined.Palette, stringResource(R.string.dynamic_color), stringResource(R.string.dynamic_color_desc), settings.dynamicColor) { v ->
                        vm.updateSettings { it.copy(dynamicColor = v) }
                    }
                }
                SwitchRow(Icons.Outlined.DarkMode, stringResource(R.string.amoled), stringResource(R.string.amoled_desc), settings.amoled) { v ->
                    vm.updateSettings { it.copy(amoled = v) }
                }
                LanguageRow()
            }

            // Tasks
            item {
                SectionHeader(stringResource(R.string.tasks))
                Box {
                    val p = projects.firstOrNull { it.id == settings.defaultProjectId }
                    ListItem(
                        headlineContent = { Text(stringResource(R.string.default_project)) },
                        supportingContent = { Text(p?.title ?: stringResource(R.string.not_set)) },
                        leadingContent = { Icon(Icons.Outlined.Folder, null) },
                        modifier = Modifier.clickable { projectMenu = true },
                    )
                    DropdownMenu(expanded = projectMenu, onDismissRequest = { projectMenu = false }) {
                        projectTree(projects).forEach { (proj, depth) ->
                            DropdownMenuItem(
                                text = { Text("  ".repeat(depth) + proj.title) },
                                leadingIcon = { ColorDot(proj.hexColor) },
                                onClick = { projectMenu = false; vm.updateSettings { it.copy(defaultProjectId = proj.id) } },
                            )
                        }
                    }
                }
                Box {
                    ListItem(
                        headlineContent = { Text(stringResource(R.string.default_time)) },
                        supportingContent = { Text("%02d:00".format(settings.defaultHour)) },
                        leadingContent = { Icon(Icons.Outlined.AccessTime, null) },
                        modifier = Modifier.clickable { hourMenu = true },
                    )
                    DropdownMenu(expanded = hourMenu, onDismissRequest = { hourMenu = false }) {
                        listOf(6, 7, 8, 9, 10, 12, 14, 16, 18, 20).forEach { h ->
                            DropdownMenuItem(text = { Text("%02d:00".format(h)) }, onClick = { hourMenu = false; vm.updateSettings { it.copy(defaultHour = h) } })
                        }
                    }
                }
            }

            // Sound & vibration when a task is ticked off
            item {
                SectionHeader(stringResource(R.string.sounds))
                SwitchRow(Icons.AutoMirrored.Outlined.VolumeUp, stringResource(R.string.done_sound), stringResource(R.string.done_sound_desc), settings.doneSound) { v ->
                    vm.updateSettings { it.copy(doneSound = v) }
                }
                if (settings.doneSound) {
                    Box {
                        val tone = DoneTone.of(settings.doneTone)
                        ListItem(
                            headlineContent = { Text(stringResource(R.string.done_tone)) },
                            supportingContent = { Text(stringResource(tone.label)) },
                            leadingContent = { Icon(Icons.Outlined.MusicNote, null) },
                            modifier = Modifier.clickable { toneMenu = true },
                        )
                        DropdownMenu(expanded = toneMenu, onDismissRequest = { toneMenu = false }) {
                            DoneTone.entries.forEach { t ->
                                DropdownMenuItem(
                                    text = { Text(stringResource(t.label)) },
                                    leadingIcon = { RadioButton(selected = t == tone, onClick = null) },
                                    onClick = {
                                        toneMenu = false
                                        context.container.doneFeedback.play(t) // preview
                                        vm.updateSettings { it.copy(doneTone = t.key) }
                                    },
                                )
                            }
                        }
                    }
                }
                SwitchRow(Icons.Outlined.Vibration, stringResource(R.string.done_vibrate), stringResource(R.string.done_vibrate_desc), settings.doneVibrate) { v ->
                    vm.updateSettings { it.copy(doneVibrate = v) }
                }
            }

            // Notifications
            item {
                SectionHeader(stringResource(R.string.notifications))
                SwitchRow(Icons.Outlined.Notifications, stringResource(R.string.reminder_notifications), null, settings.notifications) { v ->
                    vm.updateSettings { it.copy(notifications = v) }
                }
                SwitchRow(Icons.Outlined.NotificationsActive, stringResource(R.string.due_notifications), stringResource(R.string.due_notifications_desc), settings.dueNotifications) { v ->
                    vm.updateSettings { it.copy(dueNotifications = v) }
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                    val am = context.getSystemService(AlarmManager::class.java)
                    if (!am.canScheduleExactAlarms()) {
                        ListItem(
                            headlineContent = { Text(stringResource(R.string.exact_alarms)) },
                            supportingContent = { Text(stringResource(R.string.exact_alarms_desc)) },
                            leadingContent = { Icon(Icons.Outlined.Alarm, null) },
                            modifier = Modifier.clickable {
                                runCatching {
                                    context.startActivity(Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM, Uri.parse("package:${context.packageName}")))
                                }
                            },
                        )
                    }
                }
            }

            // Sync
            item {
                SectionHeader(stringResource(R.string.sync))
                Box {
                    ListItem(
                        headlineContent = { Text(stringResource(R.string.sync_interval)) },
                        supportingContent = { Text(stringResource(R.string.every_n_minutes, settings.syncIntervalMinutes)) },
                        leadingContent = { Icon(Icons.Outlined.AccessTime, null) },
                        modifier = Modifier.clickable { intervalMenu = true },
                    )
                    DropdownMenu(expanded = intervalMenu, onDismissRequest = { intervalMenu = false }) {
                        listOf(15, 30, 60, 120, 240).forEach { m ->
                            DropdownMenuItem(
                                text = { Text(stringResource(R.string.every_n_minutes, m)) },
                                onClick = { intervalMenu = false; vm.updateSettings { it.copy(syncIntervalMinutes = m) } },
                            )
                        }
                    }
                }
                ListItem(
                    headlineContent = { Text(stringResource(if (syncing) R.string.syncing else R.string.sync_now)) },
                    supportingContent = {
                        Column {
                            Text(
                                if (settings.lastSync > 0) stringResource(R.string.last_sync, DateUtil.friendly(settings.lastSync))
                                else stringResource(R.string.never_synced)
                            )
                            if (pending > 0) Text(stringResource(R.string.pending_changes, pending))
                            settings.lastSyncError?.let { Text(it, color = MaterialTheme.colorScheme.error) }
                        }
                    },
                    leadingContent = { Icon(Icons.Outlined.Sync, null) },
                    modifier = Modifier.clickable(enabled = !syncing) { vm.sync() },
                )
            }

            // Updates (GitHub releases)
            item {
                SectionHeader(stringResource(R.string.updates))
                val available = update as? UpdateState.Available
                ListItem(
                    headlineContent = {
                        Text(
                            if (available != null) stringResource(R.string.update_install)
                            else stringResource(R.string.update_check),
                            color = if (available != null) MaterialTheme.colorScheme.primary else androidx.compose.ui.graphics.Color.Unspecified,
                        )
                    },
                    supportingContent = {
                        Text(
                            when (val u = update) {
                                UpdateState.Checking -> stringResource(R.string.update_checking)
                                UpdateState.UpToDate -> stringResource(R.string.update_up_to_date)
                                is UpdateState.Available -> stringResource(R.string.update_available_text, u.version)
                                is UpdateState.Downloading -> stringResource(R.string.update_downloading, u.version)
                                is UpdateState.Failed -> stringResource(R.string.update_failed, u.message)
                                UpdateState.Idle -> stringResource(R.string.update_installed_version, BuildConfig.VERSION_NAME)
                            }
                        )
                    },
                    leadingContent = { Icon(Icons.Outlined.SystemUpdate, null) },
                    modifier = Modifier.clickable(enabled = update != UpdateState.Checking && update !is UpdateState.Downloading) {
                        if (available != null) vm.installUpdate() else vm.checkForUpdate()
                    },
                )
                SwitchRow(Icons.Outlined.NewReleases, stringResource(R.string.update_auto), stringResource(R.string.update_auto_desc), settings.checkUpdates) { v ->
                    vm.updateSettings { it.copy(checkUpdates = v) }
                }
            }

            // About
            item {
                SectionHeader(stringResource(R.string.about))
                ListItem(
                    headlineContent = { Text("Taskunja") },
                    supportingContent = { Text(stringResource(R.string.version_by, BuildConfig.VERSION_NAME)) },
                    leadingContent = { Icon(Icons.Outlined.Info, null) },
                )
                ListItem(
                    headlineContent = { Text(stringResource(R.string.source_code)) },
                    supportingContent = { Text("github.com/marvinramm/taskunja") },
                    leadingContent = { Icon(Icons.Outlined.Code, null) },
                    modifier = Modifier.clickable { open(GITHUB_URL) },
                )
                ListItem(
                    headlineContent = { Text(stringResource(R.string.license)) },
                    supportingContent = { Text(stringResource(R.string.license_desc)) },
                    leadingContent = { Icon(Icons.Outlined.Gavel, null) },
                    modifier = Modifier.clickable { open("$GITHUB_URL/blob/main/LICENSE") },
                )
                ListItem(
                    headlineContent = { Text(stringResource(R.string.open_source_licenses)) },
                    leadingContent = { Icon(Icons.Outlined.Gavel, null) },
                    modifier = Modifier.clickable { showThirdPartyNotices(context) },
                )
                ListItem(
                    headlineContent = { Text(stringResource(R.string.widgets)) },
                    supportingContent = { Text(stringResource(R.string.widgets_desc)) },
                    leadingContent = { Icon(Icons.Outlined.Widgets, null) },
                )
                ListItem(
                    headlineContent = { Text(stringResource(R.string.not_affiliated)) },
                    leadingContent = { Icon(Icons.Outlined.ColorLens, null) },
                )
            }

            item {
                ListItem(
                    headlineContent = { Text(stringResource(R.string.logout), color = MaterialTheme.colorScheme.error) },
                    leadingContent = { Icon(Icons.AutoMirrored.Outlined.Logout, null, tint = MaterialTheme.colorScheme.error) },
                    modifier = Modifier.clickable { confirmLogout = true },
                )
            }
        }
    }

    if (confirmLogout) {
        ConfirmDialog(
            title = stringResource(R.string.logout),
            text = stringResource(if (pending > 0) R.string.logout_confirm_pending else R.string.logout_confirm, pending),
            confirm = stringResource(R.string.logout),
            onDismiss = { confirmLogout = false },
            onConfirm = { vm.logout() },
        )
    }
}

/** Languages shipped with the app. The system language is used unless the user picks one (Android 13+). */
val SUPPORTED_LANGUAGES = listOf("en", "de", "es", "fr", "it", "nl", "pt-BR", "pl")

@Composable
private fun LanguageRow() {
    val context = LocalContext.current
    var menu by remember { mutableStateOf(false) }
    val systemLabel = stringResource(R.string.language_system)
    if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) {
        ListItem(
            headlineContent = { Text(stringResource(R.string.language)) },
            supportingContent = { Text(systemLabel) },
            leadingContent = { Icon(Icons.Outlined.Language, null) },
        )
        return
    }
    val lm = context.getSystemService(android.app.LocaleManager::class.java)
    val current = lm.applicationLocales.takeIf { !it.isEmpty }?.get(0)
    fun nativeName(tag: String): String {
        val l = java.util.Locale.forLanguageTag(tag)
        return l.getDisplayName(l).replaceFirstChar { it.titlecase(l) }
    }
    Box {
        ListItem(
            headlineContent = { Text(stringResource(R.string.language)) },
            supportingContent = { Text(current?.let { nativeName(it.toLanguageTag()) } ?: systemLabel) },
            leadingContent = { Icon(Icons.Outlined.Language, null) },
            modifier = Modifier.clickable { menu = true },
        )
        DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
            DropdownMenuItem(
                text = { Text(systemLabel) },
                onClick = { menu = false; lm.applicationLocales = android.os.LocaleList.getEmptyLocaleList() },
            )
            SUPPORTED_LANGUAGES.forEach { tag ->
                DropdownMenuItem(
                    text = { Text(nativeName(tag)) },
                    onClick = { menu = false; lm.applicationLocales = android.os.LocaleList.forLanguageTags(tag) },
                )
            }
        }
    }
}

@Composable
private fun SwitchRow(icon: ImageVector, title: String, subtitle: String?, checked: Boolean, onChange: (Boolean) -> Unit) {
    ListItem(
        headlineContent = { Text(title) },
        supportingContent = if (subtitle != null) {
            { Text(subtitle) }
        } else null,
        leadingContent = { Icon(icon, null) },
        trailingContent = { Switch(checked = checked, onCheckedChange = onChange) },
        modifier = Modifier.clickable { onChange(!checked) },
    )
}
