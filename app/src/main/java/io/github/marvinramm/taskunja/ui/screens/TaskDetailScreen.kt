package io.github.marvinramm.taskunja.ui.screens

import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import android.widget.Toast
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.automirrored.filled.Send
import androidx.compose.material.icons.automirrored.outlined.Notes
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.AttachFile
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.Delete
import androidx.compose.material.icons.outlined.Event
import androidx.compose.material.icons.outlined.EventAvailable
import androidx.compose.material.icons.outlined.EventBusy
import androidx.compose.material.icons.outlined.Flag
import androidx.compose.material.icons.outlined.Folder
import androidx.compose.material.icons.outlined.InsertDriveFile
import androidx.compose.material.icons.outlined.Label
import androidx.compose.material.icons.outlined.MoreVert
import androidx.compose.material.icons.outlined.NotificationsNone
import androidx.compose.material.icons.outlined.OpenInBrowser
import androidx.compose.material.icons.outlined.Palette
import androidx.compose.material.icons.outlined.Percent
import androidx.compose.material.icons.outlined.Repeat
import androidx.compose.material.icons.outlined.Share
import androidx.compose.material.icons.outlined.StarBorder
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.InputChip
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TextField
import androidx.compose.material3.TextFieldDefaults
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.navigation.NavHostController
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.Reminder
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.remote.ApiProvider
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.ColorPickerRow
import io.github.marvinramm.taskunja.ui.components.ConfirmDialog
import io.github.marvinramm.taskunja.ui.components.DateTimePickerDialog
import io.github.marvinramm.taskunja.ui.components.LabelChip
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.ui.components.TaskCheck
import io.github.marvinramm.taskunja.ui.theme.PriorityColors
import io.github.marvinramm.taskunja.ui.theme.parseHex
import io.github.marvinramm.taskunja.util.DateUtil
import io.github.marvinramm.taskunja.util.HtmlText
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.util.DescriptionText
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.TextFieldValue

private enum class DateField { DUE, START, END, REMINDER }

@OptIn(ExperimentalMaterial3Api::class, ExperimentalLayoutApi::class)
@Composable
fun TaskDetailScreen(vm: MainViewModel, nav: NavHostController, snackbar: SnackbarHostState) {
    val dvm: TaskDetailViewModel = viewModel()
    val draft by dvm.draft.collectAsStateWithLifecycle()
    val missing by dvm.missing.collectAsStateWithLifecycle()
    val comments by dvm.comments.collectAsStateWithLifecycle()
    val attachments by dvm.attachments.collectAsStateWithLifecycle()
    val loading by dvm.onlineLoading.collectAsStateWithLifecycle()
    val message by dvm.message.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    val labels by vm.labels.collectAsStateWithLifecycle()
    val settings by vm.settings.collectAsStateWithLifecycle()
    val session by vm.session.collectAsStateWithLifecycle()
    val context = LocalContext.current

    var datePicker by remember { mutableStateOf<DateField?>(null) }
    var showReminderMenu by remember { mutableStateOf(false) }
    var showRepeat by remember { mutableStateOf(false) }
    var showLabels by remember { mutableStateOf(false) }
    var projectMenu by remember { mutableStateOf(false) }
    var overflow by remember { mutableStateOf(false) }
    var confirmDelete by remember { mutableStateOf(false) }

    val offlineText = stringResource(R.string.needs_sync_first)
    LaunchedEffect(message) {
        message?.let { snackbar.showSnackbar(if (it == "offline") offlineText else it) }
        dvm.message.value = null
    }

    fun back() {
        dvm.saveNow()
        nav.popBackStack()
    }
    BackHandler { back() }

    val picker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri: Uri? ->
        uri?.let { dvm.upload(it) }
    }

    val task = draft
    Scaffold(
        topBar = {
            TopAppBar(
                navigationIcon = { IconButton(onClick = { back() }) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) } },
                title = { Text(task?.identifier?.takeIf { it.isNotBlank() } ?: "") },
                actions = {
                    if (task != null) {
                        IconButton(onClick = { dvm.edit { it.copy(isFavorite = !it.isFavorite) } }) {
                            if (task.isFavorite) Icon(Icons.Filled.Star, stringResource(R.string.favorite), tint = Color(0xFFFFB300))
                            else Icon(Icons.Outlined.StarBorder, stringResource(R.string.favorite))
                        }
                        Box {
                            IconButton(onClick = { overflow = true }) { Icon(Icons.Outlined.MoreVert, null) }
                            DropdownMenu(expanded = overflow, onDismissRequest = { overflow = false }) {
                                DropdownMenuItem(
                                    text = { Text(stringResource(R.string.share)) },
                                    leadingIcon = { Icon(Icons.Outlined.Share, null) },
                                    onClick = {
                                        overflow = false
                                        val body = buildString {
                                            append(task.title)
                                            task.dueDate?.let { append("\n").append(DateUtil.friendly(it)) }
                                            val d = HtmlText.toPlain(task.description)
                                            if (d.isNotBlank()) append("\n\n").append(d)
                                        }
                                        context.startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).apply {
                                            type = "text/plain"; putExtra(Intent.EXTRA_TEXT, body)
                                        }, null))
                                    },
                                )
                                if (task.id > 0 && session != null) {
                                    DropdownMenuItem(
                                        text = { Text(stringResource(R.string.open_in_browser)) },
                                        leadingIcon = { Icon(Icons.Outlined.OpenInBrowser, null) },
                                        onClick = {
                                            overflow = false
                                            val url = ApiProvider.frontendUrl(session!!.apiUrl) + "/tasks/${task.id}"
                                            runCatching { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url))) }
                                        },
                                    )
                                }
                                DropdownMenuItem(
                                    text = { Text(stringResource(R.string.delete)) },
                                    leadingIcon = { Icon(Icons.Outlined.Delete, null) },
                                    onClick = { overflow = false; confirmDelete = true },
                                )
                            }
                        }
                    }
                },
            )
        },
        snackbarHost = { SnackbarHost(snackbar) },
    ) { padding ->
        if (task == null) {
            Box(Modifier.padding(padding).fillMaxSize(), contentAlignment = Alignment.Center) {
                if (missing && !loading) Text(stringResource(R.string.task_not_found)) else LinearProgressIndicator()
            }
            return@Scaffold
        }
        LazyColumn(
            Modifier.padding(padding).fillMaxSize().imePadding(),
            contentPadding = PaddingValues(bottom = 48.dp),
        ) {
            if (loading) item { LinearProgressIndicator(Modifier.fillMaxWidth()) }

            // Title + done
            item(key = "title") {
                Row(Modifier.padding(horizontal = 12.dp, vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                    TaskCheck(task.done, task.priority, onToggle = {
                        val done = !task.done
                        if (done) context.container.doneFeedback.taskDone()
                        dvm.edit { it.copy(done = done, doneAt = if (done) System.currentTimeMillis() else null) }
                    }, modifier = Modifier.padding(start = 4.dp))
                    var title by remember(task.id) { mutableStateOf(task.title) }
                    TextField(
                        value = title,
                        onValueChange = { v ->
                            title = v
                            if (v.isNotBlank()) dvm.edit { it.copy(title = v.trim()) }
                        },
                        textStyle = MaterialTheme.typography.headlineSmall,
                        colors = TextFieldDefaults.colors(
                            focusedContainerColor = Color.Transparent,
                            unfocusedContainerColor = Color.Transparent,
                            focusedIndicatorColor = Color.Transparent,
                            unfocusedIndicatorColor = Color.Transparent,
                        ),
                        keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
                        modifier = Modifier.weight(1f),
                    )
                }
            }

            // Project
            item(key = "project") {
                val project = projects.firstOrNull { it.id == task.projectId }
                Box {
                    PropertyRow(Icons.Outlined.Folder, stringResource(R.string.project), project?.title ?: "–", onClick = { projectMenu = true }) {
                        ColorDot(project?.hexColor)
                    }
                    DropdownMenu(expanded = projectMenu, onDismissRequest = { projectMenu = false }) {
                        projectTree(projects).forEach { (p, depth) ->
                            DropdownMenuItem(
                                text = { Text("  ".repeat(depth) + p.title) },
                                leadingIcon = { ColorDot(p.hexColor) },
                                onClick = { projectMenu = false; dvm.edit { it.copy(projectId = p.id, bucketId = 0) } },
                            )
                        }
                    }
                }
            }

            item(key = "due") {
                PropertyRow(
                    Icons.Outlined.Event, stringResource(R.string.due_date),
                    task.dueDate?.let { DateUtil.friendly(it) } ?: stringResource(R.string.not_set),
                    onClick = { datePicker = DateField.DUE },
                    onClear = if (task.dueDate != null) ({ dvm.edit { it.copy(dueDate = null) } }) else null,
                    highlight = task.dueDate != null && DateUtil.isOverdue(task.dueDate) && !task.done,
                )
            }
            item(key = "start") {
                PropertyRow(
                    Icons.Outlined.EventAvailable, stringResource(R.string.start_date),
                    task.startDate?.let { DateUtil.friendly(it) } ?: stringResource(R.string.not_set),
                    onClick = { datePicker = DateField.START },
                    onClear = if (task.startDate != null) ({ dvm.edit { it.copy(startDate = null) } }) else null,
                )
            }
            item(key = "end") {
                PropertyRow(
                    Icons.Outlined.EventBusy, stringResource(R.string.end_date),
                    task.endDate?.let { DateUtil.friendly(it) } ?: stringResource(R.string.not_set),
                    onClick = { datePicker = DateField.END },
                    onClear = if (task.endDate != null) ({ dvm.edit { it.copy(endDate = null) } }) else null,
                )
            }

            // Reminders
            item(key = "reminders") {
                Column {
                    Box {
                        PropertyRow(
                            Icons.Outlined.NotificationsNone, stringResource(R.string.reminders),
                            if (task.reminders.isEmpty()) stringResource(R.string.add_reminder) else "",
                            onClick = { showReminderMenu = true },
                        ) { Icon(Icons.Outlined.Add, stringResource(R.string.add_reminder)) }
                        DropdownMenu(expanded = showReminderMenu, onDismissRequest = { showReminderMenu = false }) {
                            val presets = listOf(
                                0L to R.string.reminder_at_due,
                                -15 * 60L to R.string.reminder_15_min,
                                -60 * 60L to R.string.reminder_1_hour,
                                -24 * 3600L to R.string.reminder_1_day,
                            )
                            presets.forEach { (period, label) ->
                                DropdownMenuItem(
                                    text = { Text(stringResource(label)) },
                                    enabled = task.dueDate != null,
                                    onClick = {
                                        showReminderMenu = false
                                        dvm.edit { it.copy(reminders = it.reminders + Reminder(relativePeriod = period, relativeTo = "due_date")) }
                                    },
                                )
                            }
                            DropdownMenuItem(
                                text = { Text(stringResource(R.string.reminder_custom)) },
                                onClick = { showReminderMenu = false; datePicker = DateField.REMINDER },
                            )
                        }
                    }
                    task.reminders.forEachIndexed { i, r ->
                        Row(Modifier.fillMaxWidth().padding(start = 56.dp, end = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                            Text(reminderText(r, task), style = MaterialTheme.typography.bodyMedium, modifier = Modifier.weight(1f))
                            IconButton(onClick = { dvm.edit { it.copy(reminders = it.reminders.filterIndexed { idx, _ -> idx != i }) } }) {
                                Icon(Icons.Outlined.Close, stringResource(R.string.remove), modifier = Modifier.size(18.dp))
                            }
                        }
                    }
                }
            }

            item(key = "repeat") {
                PropertyRow(Icons.Outlined.Repeat, stringResource(R.string.repeat), repeatText(task), onClick = { showRepeat = true })
            }

            // Priority
            item(key = "priority") {
                Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Outlined.Flag, null, tint = MaterialTheme.colorScheme.onSurfaceVariant)
                        Spacer(Modifier.width(24.dp))
                        Text(stringResource(R.string.priority), style = MaterialTheme.typography.bodyLarge)
                    }
                    FlowRow(Modifier.padding(start = 48.dp, top = 6.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        priorityNames().forEachIndexed { p, name ->
                            val dot = PriorityColors.forPriority(p)
                            FilterChip(
                                selected = task.priority == p,
                                onClick = { dvm.edit { it.copy(priority = p) } },
                                label = { Text(name) },
                                leadingIcon = if (dot != null) {
                                    { ColorDot(dot.toHexString(), 10) }
                                } else null,
                            )
                        }
                    }
                }
            }

            // Labels
            item(key = "labels") {
                Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Outlined.Label, null, tint = MaterialTheme.colorScheme.onSurfaceVariant)
                        Spacer(Modifier.width(24.dp))
                        Text(stringResource(R.string.labels), style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
                        IconButton(onClick = { showLabels = true }) { Icon(Icons.Outlined.Add, stringResource(R.string.add_label)) }
                    }
                    if (task.labels.isNotEmpty()) {
                        FlowRow(Modifier.padding(start = 48.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            task.labels.forEach { l ->
                                InputChip(
                                    selected = false,
                                    onClick = { dvm.edit { t -> t.copy(labels = t.labels - l) } },
                                    label = { Text(l.title) },
                                    leadingIcon = { ColorDot(l.hexColor, 10) },
                                    trailingIcon = { Icon(Icons.Outlined.Close, null, Modifier.size(16.dp)) },
                                )
                            }
                        }
                    }
                }
            }

            // Progress
            item(key = "progress") {
                Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Outlined.Percent, null, tint = MaterialTheme.colorScheme.onSurfaceVariant)
                        Spacer(Modifier.width(24.dp))
                        Text(stringResource(R.string.progress), style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
                        Text("${(task.percentDone * 100).toInt()} %", style = MaterialTheme.typography.labelLarge)
                    }
                    Slider(
                        value = task.percentDone.toFloat(),
                        onValueChange = { v -> dvm.edit { it.copy(percentDone = (Math.round(v * 10) / 10.0)) } },
                        steps = 9,
                        modifier = Modifier.padding(start = 48.dp),
                    )
                }
            }

            // Color
            item(key = "color") {
                Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Outlined.Palette, null, tint = parseHex(task.hexColor) ?: MaterialTheme.colorScheme.onSurfaceVariant)
                        Spacer(Modifier.width(24.dp))
                        Text(stringResource(R.string.color), style = MaterialTheme.typography.bodyLarge)
                    }
                    Box(Modifier.padding(start = 48.dp, top = 8.dp)) {
                        ColorPickerRow(task.hexColor) { hex -> dvm.edit { it.copy(hexColor = hex) } }
                    }
                }
            }

            // Description
            item(key = "desc") {
                var text by remember(task.id) { mutableStateOf(TextFieldValue(HtmlText.toPlain(task.description))) }
                Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.AutoMirrored.Outlined.Notes, null, tint = MaterialTheme.colorScheme.onSurfaceVariant)
                        Spacer(Modifier.width(24.dp))
                        Text(stringResource(R.string.description), style = MaterialTheme.typography.bodyLarge)
                    }
                    OutlinedTextField(
                        value = text,
                        onValueChange = { v ->
                            // "- " becomes a bullet point, Enter continues the list.
                            val (formatted, cursor) = DescriptionText.formatInput(text.text, v.text, v.selection.end)
                            val changed = formatted != text.text
                            text = if (formatted == v.text) v else TextFieldValue(formatted, TextRange(cursor))
                            if (changed) dvm.edit { it.copy(description = HtmlText.fromPlain(formatted)) }
                        },
                        modifier = Modifier.fillMaxWidth().padding(top = 8.dp),
                        minLines = 4,
                        placeholder = { Text(stringResource(R.string.description_hint)) },
                        keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
                    )
                }
            }

            // Attachments
            item(key = "att-h") {
                SectionHeader(stringResource(R.string.attachments_count, attachments.size)) {
                    IconButton(onClick = { if (task.id > 0) picker.launch(arrayOf("*/*")) else dvm.message.value = "offline" }) {
                        Icon(Icons.Outlined.AttachFile, stringResource(R.string.add_attachment))
                    }
                }
            }
            items(attachments, key = { "a${it.id}" }) { a ->
                Row(
                    Modifier.fillMaxWidth().clickable {
                        dvm.download(a) { file, mime ->
                            val uri = FileProvider.getUriForFile(context, "${context.packageName}.files", file)
                            try {
                                context.startActivity(Intent(Intent.ACTION_VIEW).apply {
                                    setDataAndType(uri, mime)
                                    addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                                })
                            } catch (e: ActivityNotFoundException) {
                                Toast.makeText(context, R.string.no_app_for_file, Toast.LENGTH_SHORT).show()
                            }
                        }
                    }.padding(horizontal = 16.dp, vertical = 6.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Icon(Icons.Outlined.InsertDriveFile, null, tint = MaterialTheme.colorScheme.primary)
                    Spacer(Modifier.width(16.dp))
                    Column(Modifier.weight(1f)) {
                        Text(a.file.name, style = MaterialTheme.typography.bodyMedium, maxLines = 1)
                        Text(formatSize(a.file.size), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    IconButton(onClick = { dvm.deleteAttachment(a) }) { Icon(Icons.Outlined.Delete, stringResource(R.string.delete)) }
                }
            }

            // Comments
            item(key = "com-h") { SectionHeader(stringResource(R.string.comments_count, comments.size)) }
            items(comments, key = { "c${it.id}" }) { c ->
                Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(c.author?.displayName ?: "", style = MaterialTheme.typography.labelLarge, modifier = Modifier.weight(1f))
                        Text(
                            DateUtil.parse(c.created)?.let { DateUtil.friendly(it) } ?: "",
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                        if (c.author?.username == session?.username) {
                            IconButton(onClick = { dvm.deleteComment(c) }, modifier = Modifier.size(32.dp)) {
                                Icon(Icons.Outlined.Delete, stringResource(R.string.delete), Modifier.size(16.dp))
                            }
                        }
                    }
                    Text(HtmlText.toPlain(c.comment), style = MaterialTheme.typography.bodyMedium)
                    HorizontalDivider(Modifier.padding(top = 8.dp))
                }
            }
            item(key = "com-new") {
                var text by rememberSaveable { mutableStateOf("") }
                Row(Modifier.padding(horizontal = 16.dp, vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                    OutlinedTextField(
                        value = text,
                        onValueChange = { text = it },
                        placeholder = { Text(stringResource(R.string.comment_hint)) },
                        modifier = Modifier.weight(1f),
                        maxLines = 5,
                    )
                    IconButton(enabled = text.isNotBlank(), onClick = { dvm.addComment(text.trim()); text = "" }) {
                        Icon(Icons.AutoMirrored.Filled.Send, stringResource(R.string.send))
                    }
                }
            }

            item(key = "footer") {
                Column(Modifier.padding(16.dp)) {
                    task.created?.let {
                        Text(stringResource(R.string.created_at, DateUtil.friendly(it)), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    task.updated?.let {
                        Text(stringResource(R.string.updated_at, DateUtil.friendly(it)), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    if (task.dirty || task.isLocalOnly) {
                        Text(stringResource(R.string.not_synced_yet), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.tertiary)
                    }
                }
            }
        }
    }

    // ---- Dialogs ----
    if (task != null) {
        datePicker?.let { field ->
            val initial = when (field) {
                DateField.DUE -> task.dueDate
                DateField.START -> task.startDate
                DateField.END -> task.endDate
                DateField.REMINDER -> task.dueDate
            }
            DateTimePickerDialog(
                initial = initial,
                defaultHour = settings.defaultHour,
                onDismiss = { datePicker = null },
                onConfirm = { millis ->
                    datePicker = null
                    dvm.edit {
                        when (field) {
                            DateField.DUE -> it.copy(dueDate = millis)
                            DateField.START -> it.copy(startDate = millis)
                            DateField.END -> it.copy(endDate = millis)
                            DateField.REMINDER -> it.copy(reminders = it.reminders + Reminder(absolute = millis))
                        }
                    }
                },
            )
        }
        if (showRepeat) RepeatDialog(task, onDismiss = { showRepeat = false }) { after, mode ->
            dvm.edit { it.copy(repeatAfter = after, repeatMode = mode, dueDate = it.dueDate ?: if (after > 0 || mode == 1) System.currentTimeMillis() else null) }
            showRepeat = false
        }
        if (showLabels) LabelPickerDialog(
            all = labels,
            selected = task.labels,
            onDismiss = { showLabels = false },
            onToggle = { l ->
                dvm.edit { t ->
                    if (t.labels.any { it.id == l.id }) t.copy(labels = t.labels.filter { it.id != l.id })
                    else t.copy(labels = t.labels + LabelRef(l.id, l.title, l.hexColor))
                }
            },
            onCreate = { title -> dvm.createLabel(title, "") { l -> dvm.edit { t -> t.copy(labels = t.labels + LabelRef(l.id, l.title, l.hexColor)) } } },
        )
        if (confirmDelete) ConfirmDialog(
            title = stringResource(R.string.delete_task_title),
            text = stringResource(R.string.delete_task_text, task.title),
            confirm = stringResource(R.string.delete),
            onDismiss = { confirmDelete = false },
            onConfirm = {
                vm.delete(task)
                nav.popBackStack()
            },
        )
    }
}

private fun Color.toHexString(): String {
    val r = (red * 255).toInt(); val g = (green * 255).toInt(); val b = (blue * 255).toInt()
    return "%02x%02x%02x".format(r, g, b)
}

@Composable
private fun PropertyRow(
    icon: ImageVector,
    label: String,
    value: String,
    onClick: () -> Unit,
    onClear: (() -> Unit)? = null,
    highlight: Boolean = false,
    trailing: @Composable (() -> Unit)? = null,
) {
    Row(
        Modifier.fillMaxWidth().clickable(onClick = onClick).padding(horizontal = 16.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(icon, null, tint = MaterialTheme.colorScheme.onSurfaceVariant)
        Spacer(Modifier.width(24.dp))
        Text(label, style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
        if (value.isNotEmpty()) {
            Text(
                value,
                style = MaterialTheme.typography.bodyMedium,
                color = if (highlight) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
        trailing?.let { Spacer(Modifier.width(8.dp)); it() }
        if (onClear != null) {
            IconButton(onClick = onClear, modifier = Modifier.size(32.dp)) {
                Icon(Icons.Outlined.Close, stringResource(R.string.remove), Modifier.size(18.dp))
            }
        }
    }
}

@Composable
private fun priorityNames() = listOf(
    stringResource(R.string.priority_0),
    stringResource(R.string.priority_1),
    stringResource(R.string.priority_2),
    stringResource(R.string.priority_3),
    stringResource(R.string.priority_4),
    stringResource(R.string.priority_5),
)

@Composable
private fun reminderText(r: Reminder, task: TaskEntity): String {
    if (r.relativeTo.isNullOrBlank()) return r.absolute?.let { DateUtil.friendly(it) } ?: "–"
    val minutes = r.relativePeriod / 60
    val base = when (r.relativeTo) {
        "start_date" -> stringResource(R.string.start_date)
        "end_date" -> stringResource(R.string.end_date)
        else -> stringResource(R.string.due_date)
    }
    val rel = when {
        minutes == 0L -> stringResource(R.string.reminder_at, base)
        minutes < 0 -> stringResource(R.string.reminder_before, formatDuration(-minutes), base)
        else -> stringResource(R.string.reminder_after, formatDuration(minutes), base)
    }
    val resolved = r.resolve(task)?.let { " (${DateUtil.friendly(it)})" } ?: ""
    return rel + resolved
}

private fun formatDuration(minutes: Long): String = when {
    minutes % (24 * 60) == 0L -> "${minutes / (24 * 60)} d"
    minutes % 60 == 0L -> "${minutes / 60} h"
    else -> "$minutes min"
}

@Composable
private fun repeatText(task: TaskEntity): String {
    if (task.repeatMode == 1) return stringResource(R.string.repeat_monthly)
    val s = task.repeatAfter
    val base = when {
        s <= 0 -> return stringResource(R.string.repeat_none)
        s == 86_400L -> stringResource(R.string.repeat_daily)
        s == 7 * 86_400L -> stringResource(R.string.repeat_weekly)
        s == 14 * 86_400L -> stringResource(R.string.repeat_biweekly)
        s == 365 * 86_400L -> stringResource(R.string.repeat_yearly)
        s % 86_400L == 0L -> stringResource(R.string.repeat_every_n_days, (s / 86_400L).toInt())
        else -> stringResource(R.string.repeat_every_n_hours, (s / 3600L).toInt())
    }
    return if (task.repeatMode == 2) base + " · " + stringResource(R.string.repeat_from_done) else base
}

@Composable
private fun RepeatDialog(task: TaskEntity, onDismiss: () -> Unit, onSave: (Long, Int) -> Unit) {
    val options = listOf(
        0L to stringResource(R.string.repeat_none),
        86_400L to stringResource(R.string.repeat_daily),
        7 * 86_400L to stringResource(R.string.repeat_weekly),
        14 * 86_400L to stringResource(R.string.repeat_biweekly),
        -1L to stringResource(R.string.repeat_monthly),
        365 * 86_400L to stringResource(R.string.repeat_yearly),
    )
    val initial = if (task.repeatMode == 1) -1L else task.repeatAfter
    var selected by remember { mutableStateOf(if (options.any { it.first == initial }) initial else -2L) }
    var customDays by remember { mutableStateOf(if (selected == -2L) (task.repeatAfter / 86_400L).toString() else "3") }
    var fromDone by remember { mutableStateOf(task.repeatMode == 2) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.repeat)) },
        text = {
            Column {
                options.forEach { (value, label) ->
                    Row(Modifier.fillMaxWidth().clickable { selected = value }, verticalAlignment = Alignment.CenterVertically) {
                        RadioButton(selected = selected == value, onClick = { selected = value })
                        Text(label)
                    }
                }
                Row(Modifier.fillMaxWidth().clickable { selected = -2L }, verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = selected == -2L, onClick = { selected = -2L })
                    Text(stringResource(R.string.repeat_custom_prefix))
                    Spacer(Modifier.width(8.dp))
                    OutlinedTextField(
                        value = customDays,
                        onValueChange = { v -> customDays = v.filter { it.isDigit() }.take(4); selected = -2L },
                        singleLine = true,
                        modifier = Modifier.width(80.dp),
                        keyboardOptions = KeyboardOptions(keyboardType = androidx.compose.ui.text.input.KeyboardType.Number),
                    )
                    Spacer(Modifier.width(8.dp))
                    Text(stringResource(R.string.days))
                }
                if (selected != 0L && selected != -1L) {
                    Row(Modifier.fillMaxWidth().clickable { fromDone = !fromDone }, verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = fromDone, onCheckedChange = { fromDone = it })
                        Text(stringResource(R.string.repeat_from_done))
                    }
                }
            }
        },
        confirmButton = {
            TextButton(onClick = {
                when (selected) {
                    -1L -> onSave(0, 1)
                    -2L -> onSave((customDays.toLongOrNull() ?: 1L).coerceAtLeast(1) * 86_400L, if (fromDone) 2 else 0)
                    0L -> onSave(0, 0)
                    else -> onSave(selected, if (fromDone) 2 else 0)
                }
            }) { Text(stringResource(R.string.ok)) }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
private fun LabelPickerDialog(
    all: List<LabelEntity>,
    selected: List<LabelRef>,
    onDismiss: () -> Unit,
    onToggle: (LabelEntity) -> Unit,
    onCreate: (String) -> Unit,
) {
    var query by remember { mutableStateOf("") }
    val filtered = all.filter { query.isBlank() || it.title.contains(query, true) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.labels)) },
        text = {
            Column {
                OutlinedTextField(
                    value = query,
                    onValueChange = { query = it },
                    placeholder = { Text(stringResource(R.string.label_search_or_create)) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                Spacer(Modifier.height(8.dp))
                LazyColumn(Modifier.height(280.dp)) {
                    if (query.isNotBlank() && all.none { it.title.equals(query.trim(), true) }) {
                        item {
                            TextButton(onClick = { onCreate(query.trim()); query = "" }) {
                                Icon(Icons.Outlined.Add, null)
                                Spacer(Modifier.width(6.dp))
                                Text(stringResource(R.string.create_label, query.trim()))
                            }
                        }
                    }
                    items(filtered, key = { it.id }) { l ->
                        Row(Modifier.fillMaxWidth().clickable { onToggle(l) }, verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(checked = selected.any { it.id == l.id }, onCheckedChange = { onToggle(l) })
                            LabelChip(LabelRef(l.id, l.title, l.hexColor))
                        }
                    }
                }
            }
        },
        confirmButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.done)) } },
    )
}

private fun formatSize(bytes: Long): String = when {
    bytes >= 1_048_576 -> "%.1f MB".format(bytes / 1_048_576.0)
    bytes >= 1024 -> "%.0f KB".format(bytes / 1024.0)
    else -> "$bytes B"
}
