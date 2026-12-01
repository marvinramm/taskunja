package io.github.marvinramm.taskunja.ui.components

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Send
import androidx.compose.material.icons.outlined.Event
import androidx.compose.material.icons.outlined.Flag
import androidx.compose.material.icons.outlined.Folder
import androidx.compose.material.icons.outlined.HelpOutline
import androidx.compose.material.icons.outlined.Label
import androidx.compose.material.icons.outlined.Repeat
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.util.DateUtil
import io.github.marvinramm.taskunja.util.QuickAddParser
import java.time.LocalTime
import java.time.ZoneId

/**
 * Quick add input with a live preview of what Quick Add Magic recognised.
 */
@Composable
fun QuickAddContent(
    initialText: String,
    initialProjectId: Long,
    projects: List<ProjectEntity>,
    defaultHour: Int,
    onSubmit: (text: String, projectId: Long) -> Unit,
    keepOpen: Boolean = true,
    modifier: Modifier = Modifier,
) {
    // Cursor at the end so typing continues after a prefilled keyword such as "today ".
    var field by remember { mutableStateOf(TextFieldValue(initialText, TextRange(initialText.length))) }
    val text = field.text
    val realProjects = projects.filter { it.id > 0 }
    var projectId by remember { mutableLongStateOf(initialProjectId.takeIf { id -> realProjects.any { it.id == id } } ?: 0L) }
    var projectMenu by remember { mutableStateOf(false) }
    var showHelp by remember { mutableStateOf(false) }
    val focus = remember { FocusRequester() }
    LaunchedEffect(Unit) { runCatching { focus.requestFocus() } }

    val parsed = remember(text, defaultHour) { QuickAddParser.parse(text, defaultTime = LocalTime.of(defaultHour, 0)) }
    val magicProject = parsed.project?.let { name -> realProjects.firstOrNull { it.title.equals(name, true) } }
    val selectedProject = magicProject ?: realProjects.firstOrNull { it.id == projectId }

    fun submit() {
        if (text.isBlank()) return
        onSubmit(text.trim(), selectedProject?.id ?: 0)
        if (keepOpen) field = TextFieldValue("")
    }

    Column(modifier.fillMaxWidth().padding(horizontal = 16.dp).padding(bottom = 16.dp).imePadding()) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            OutlinedTextField(
                value = field,
                onValueChange = { field = it },
                placeholder = { Text(stringResource(R.string.quick_add_hint)) },
                modifier = Modifier.weight(1f).focusRequester(focus),
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences, imeAction = ImeAction.Send),
                keyboardActions = KeyboardActions(onSend = { submit() }),
                maxLines = 4,
                shape = MaterialTheme.shapes.large,
            )
            Spacer(Modifier.padding(4.dp))
            FilledIconButton(onClick = { submit() }, enabled = text.isNotBlank()) {
                Icon(Icons.AutoMirrored.Filled.Send, stringResource(R.string.add))
            }
        }
        Spacer(Modifier.height(10.dp))
        Row(
            Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Box {
                PillButton(
                    text = selectedProject?.title ?: stringResource(R.string.default_project),
                    icon = Icons.Outlined.Folder,
                    onClick = { projectMenu = true },
                    active = magicProject != null,
                )
                DropdownMenu(expanded = projectMenu, onDismissRequest = { projectMenu = false }) {
                    realProjects.forEach { p ->
                        DropdownMenuItem(
                            text = { Text(p.title) },
                            leadingIcon = { ColorDot(p.hexColor) },
                            onClick = { projectId = p.id; projectMenu = false },
                        )
                    }
                }
            }
            parsed.dueDate?.let {
                val millis = it.atZone(ZoneId.systemDefault()).toInstant().toEpochMilli()
                PillButton(DateUtil.friendly(millis), Icons.Outlined.Event, {}, active = true)
            }
            if (parsed.repeatAfterSeconds > 0 || parsed.repeatMode == 1) {
                PillButton(stringResource(R.string.repeating), Icons.Outlined.Repeat, {}, active = true)
            }
            if (parsed.priority > 0) PillButton("!${parsed.priority}", Icons.Outlined.Flag, {}, active = true)
            parsed.labels.forEach { PillButton(it, Icons.Outlined.Label, {}, active = true) }
            IconButton(onClick = { showHelp = !showHelp }) {
                Icon(Icons.Outlined.HelpOutline, stringResource(R.string.quick_add_help_title))
            }
        }
        if (showHelp) {
            Text(
                stringResource(R.string.quick_add_help),
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.padding(top = 8.dp),
            )
        }
    }
}
