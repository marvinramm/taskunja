package io.github.marvinramm.taskunja.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.FilterAlt
import androidx.compose.material.icons.outlined.FolderOff
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavHostController
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.Routes
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.ColorPickerRow
import io.github.marvinramm.taskunja.ui.components.EmptyState
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.material.icons.outlined.Archive
import androidx.compose.material.icons.outlined.CreateNewFolder
import androidx.compose.material.icons.outlined.Delete
import androidx.compose.material.icons.outlined.Edit
import androidx.compose.material.icons.outlined.StarOutline
import androidx.compose.material3.HorizontalDivider
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalHapticFeedback
import io.github.marvinramm.taskunja.ui.UiEvent

/** Flattens the project tree into (project, depth) pairs in display order. */
fun projectTree(projects: List<ProjectEntity>): List<Pair<ProjectEntity, Int>> {
    val real = projects.filter { it.id > 0 }
    val ids = real.map { it.id }.toSet()
    val children = real.groupBy { if (it.parentId in ids) it.parentId else 0L }
    val out = mutableListOf<Pair<ProjectEntity, Int>>()
    fun walk(parent: Long, depth: Int) {
        children[parent].orEmpty().sortedWith(compareBy({ it.position }, { it.title.lowercase() })).forEach {
            out += it to depth
            walk(it.id, depth + 1)
        }
    }
    walk(0, 0)
    return out
}

@Composable
fun ProjectsTab(vm: MainViewModel, nav: NavHostController) {
    val projects by vm.projects.collectAsStateWithLifecycle()
    val counts by vm.counts.collectAsStateWithLifecycle()
    val tree = remember(projects) { projectTree(projects) }
    val favorites = remember(projects) { projects.filter { it.isFavorite && it.id > 0 } }
    val filters = remember(projects) { projects.filter { it.id < -1 } }
    val actions = rememberProjectActions(vm, nav)

    Box(Modifier.fillMaxSize()) {
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
            if (projects.isEmpty()) {
                item { EmptyState(Icons.Outlined.FolderOff, stringResource(R.string.no_projects), stringResource(R.string.no_projects_hint)) }
            }
            if (favorites.isNotEmpty()) {
                item(key = "fav-h") { SectionHeader(stringResource(R.string.section_favorites)) }
                items(favorites, key = { "f${it.id}" }) { p ->
                    ProjectRow(p, 0, counts[p.id] ?: 0, actions, favorite = true) { nav.navigate(Routes.project(p.id)) }
                }
            }
            if (tree.isNotEmpty()) {
                item(key = "all-h") { SectionHeader(stringResource(R.string.tab_projects)) }
                items(tree, key = { "p${it.first.id}" }) { (p, depth) ->
                    ProjectRow(p, depth, counts[p.id] ?: 0, actions) { nav.navigate(Routes.project(p.id)) }
                }
            }
            if (filters.isNotEmpty()) {
                item(key = "filter-h") { SectionHeader(stringResource(R.string.saved_filters)) }
                items(filters, key = { "s${it.id}" }) { p ->
                    ListItem(
                        headlineContent = { Text(p.title) },
                        leadingContent = { Icon(Icons.Outlined.FilterAlt, null) },
                        modifier = Modifier.clickable { nav.navigate(Routes.project(p.id)) },
                    )
                }
            }
        }
        ExtendedFloatingActionButton(
            onClick = { actions.onNew(0) },
            icon = { Icon(Icons.Outlined.Add, null) },
            text = { Text(stringResource(R.string.new_project)) },
            modifier = Modifier.align(Alignment.BottomEnd).padding(16.dp),
        )
    }
}

/** Callbacks of the project menu (long press in the list, ⋮ in the project screen). */
class ProjectActions(
    val onNew: (parentId: Long) -> Unit,
    val onEdit: (ProjectEntity) -> Unit,
    val onFavorite: (ProjectEntity) -> Unit,
    val onArchive: (ProjectEntity) -> Unit,
    val onDelete: (ProjectEntity) -> Unit,
)

/**
 * Shows the create / edit / delete dialogs for projects and returns the actions that open them.
 * [onGone] runs after a project was archived or deleted (the project screen closes itself then).
 */
@Composable
fun rememberProjectActions(vm: MainViewModel, nav: NavHostController, onGone: (ProjectEntity) -> Unit = {}): ProjectActions {
    val projects by vm.projects.collectAsStateWithLifecycle()
    val tree = remember(projects) { projectTree(projects).map { it.first } }
    var createParent by rememberSaveable { mutableStateOf<Long?>(null) }
    var editing by remember { mutableStateOf<ProjectEntity?>(null) }
    var deleting by remember { mutableStateOf<ProjectEntity?>(null) }
    val context = LocalContext.current

    createParent?.let { parentId ->
        ProjectDialog(
            heading = stringResource(if (parentId > 0) R.string.new_subproject else R.string.new_project),
            confirm = stringResource(R.string.create),
            projects = tree,
            initialParent = parentId,
            onDismiss = { createParent = null },
            onSave = { title, color, parent ->
                vm.createProject(title, color, parent) { nav.navigate(Routes.project(it.id)) }
                createParent = null
            },
        )
    }

    editing?.let { project ->
        // A project cannot be moved below itself or one of its subprojects.
        val excluded = remember(project, tree) { descendantIds(project.id, tree) + project.id }
        ProjectDialog(
            heading = stringResource(R.string.edit_project),
            confirm = stringResource(R.string.save),
            projects = tree.filter { it.id !in excluded },
            initialTitle = project.title,
            initialColor = project.hexColor,
            initialParent = project.parentId,
            onDismiss = { editing = null },
            onSave = { title, color, parent ->
                vm.updateProject(project.copy(title = title, hexColor = color, parentId = parent))
                editing = null
            },
        )
    }

    deleting?.let { project ->
        DeleteProjectDialog(project, onDismiss = { deleting = null }) {
            deleting = null
            vm.deleteProject(project) {
                vm.emit(UiEvent.Message(context.getString(R.string.project_deleted, project.title)))
                onGone(project)
            }
        }
    }

    return ProjectActions(
        onNew = { createParent = it },
        onEdit = { editing = it },
        onFavorite = { vm.updateProject(it.copy(isFavorite = !it.isFavorite)) },
        onArchive = { p ->
            vm.updateProject(p.copy(isArchived = true)) {
                vm.emit(UiEvent.Message(context.getString(R.string.project_archived, p.title)))
                onGone(p)
            }
        },
        onDelete = { deleting = it },
    )
}

fun descendantIds(id: Long, projects: List<ProjectEntity>): Set<Long> {
    val out = mutableSetOf<Long>()
    val queue = ArrayDeque(listOf(id))
    while (queue.isNotEmpty()) {
        val parent = queue.removeFirst()
        projects.filter { it.parentId == parent && out.add(it.id) }.forEach { queue += it.id }
    }
    return out
}

@OptIn(ExperimentalFoundationApi::class)
@Composable
private fun ProjectRow(p: ProjectEntity, depth: Int, count: Int, actions: ProjectActions, favorite: Boolean = false, onClick: () -> Unit) {
    var menu by remember { mutableStateOf(false) }
    val haptics = LocalHapticFeedback.current
    Box {
        ListItem(
            headlineContent = { Text(p.title) },
            leadingContent = { ColorDot(p.hexColor, 14) },
            trailingContent = {
                androidx.compose.foundation.layout.Row(verticalAlignment = Alignment.CenterVertically) {
                    if (favorite) Icon(Icons.Filled.Star, null, tint = Color(0xFFFFB300), modifier = Modifier.padding(end = 6.dp))
                    if (count > 0) Text(count.toString(), style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            },
            modifier = Modifier
                .combinedClickable(
                    onClick = onClick,
                    onLongClick = {
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        menu = true
                    },
                )
                .padding(start = (depth * 20).dp),
        )
        ProjectMenu(p, expanded = menu, onDismiss = { menu = false }, actions = actions)
    }
}

/** Long-press menu of a project (also used by the project screen's top bar). */
@Composable
fun ProjectMenu(p: ProjectEntity, expanded: Boolean, onDismiss: () -> Unit, actions: ProjectActions) {
    DropdownMenu(expanded = expanded, onDismissRequest = onDismiss) {
        fun run(action: (ProjectEntity) -> Unit) { onDismiss(); action(p) }
        DropdownMenuItem(
            text = { Text(stringResource(R.string.edit_project)) },
            leadingIcon = { Icon(Icons.Outlined.Edit, null) },
            onClick = { run(actions.onEdit) },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.new_subproject)) },
            leadingIcon = { Icon(Icons.Outlined.CreateNewFolder, null) },
            onClick = { onDismiss(); actions.onNew(p.id) },
        )
        DropdownMenuItem(
            text = { Text(stringResource(if (p.isFavorite) R.string.remove_favorite else R.string.add_favorite)) },
            leadingIcon = { Icon(if (p.isFavorite) Icons.Filled.Star else Icons.Outlined.StarOutline, null) },
            onClick = { run(actions.onFavorite) },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.archive_project)) },
            leadingIcon = { Icon(Icons.Outlined.Archive, null) },
            onClick = { run(actions.onArchive) },
        )
        HorizontalDivider()
        DropdownMenuItem(
            text = { Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) },
            leadingIcon = { Icon(Icons.Outlined.Delete, null, tint = MaterialTheme.colorScheme.error) },
            onClick = { run(actions.onDelete) },
        )
    }
}

@Composable
fun DeleteProjectDialog(project: ProjectEntity, onDismiss: () -> Unit, onConfirm: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.delete_project_title)) },
        text = { Text(stringResource(R.string.delete_project_text, project.title)) },
        confirmButton = {
            TextButton(onClick = onConfirm) { Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

/** Create or edit a project: title, parent and color. */
@Composable
fun ProjectDialog(
    heading: String,
    confirm: String,
    projects: List<ProjectEntity>,
    onDismiss: () -> Unit,
    onSave: (String, String, Long) -> Unit,
    initialTitle: String = "",
    initialColor: String = "",
    initialParent: Long = 0L,
) {
    var title by remember { mutableStateOf(initialTitle) }
    var color by remember { mutableStateOf(initialColor) }
    var parent by remember { mutableLongStateOf(initialParent) }
    var parentMenu by remember { mutableStateOf(false) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(heading) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                OutlinedTextField(
                    value = title,
                    onValueChange = { title = it },
                    label = { Text(stringResource(R.string.title)) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                Box {
                    OutlinedButton(onClick = { parentMenu = true }) {
                        Text(projects.firstOrNull { it.id == parent }?.title ?: stringResource(R.string.no_parent_project))
                    }
                    DropdownMenu(expanded = parentMenu, onDismissRequest = { parentMenu = false }) {
                        DropdownMenuItem(text = { Text(stringResource(R.string.no_parent_project)) }, onClick = { parent = 0; parentMenu = false })
                        projects.forEach { p ->
                            DropdownMenuItem(text = { Text(p.title) }, leadingIcon = { ColorDot(p.hexColor) }, onClick = { parent = p.id; parentMenu = false })
                        }
                    }
                }
                Spacer(Modifier.height(4.dp))
                ColorPickerRow(color) { color = it }
            }
        },
        confirmButton = {
            TextButton(onClick = { onSave(title.trim(), color, parent) }, enabled = title.isNotBlank()) {
                Text(confirm)
            }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}
