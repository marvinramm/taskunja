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
import androidx.compose.foundation.clickable
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.combinedClickable
import androidx.compose.material.icons.outlined.Archive
import androidx.compose.material.icons.outlined.Delete
import androidx.compose.material.icons.outlined.Edit
import androidx.compose.material.icons.outlined.StarOutline
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback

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
    var showCreate by rememberSaveable { mutableStateOf(false) }
    val tree = remember(projects) { projectTree(projects) }
    val favorites = remember(projects) { projects.filter { it.isFavorite && it.id > 0 } }
    val filters = remember(projects) { projects.filter { it.id < -1 } }

    Box(Modifier.fillMaxSize()) {
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
            if (projects.isEmpty()) {
                item { EmptyState(Icons.Outlined.FolderOff, stringResource(R.string.no_projects), stringResource(R.string.no_projects_hint)) }
            }
            if (favorites.isNotEmpty()) {
                item(key = "fav-h") { SectionHeader(stringResource(R.string.section_favorites)) }
                items(favorites, key = { "f${it.id}" }) { p ->
                    ProjectRow(p, 0, counts[p.id] ?: 0, vm, favorite = true) { nav.navigate(Routes.project(p.id)) }
                }
            }
            if (tree.isNotEmpty()) {
                item(key = "all-h") { SectionHeader(stringResource(R.string.tab_projects)) }
                items(tree, key = { "p${it.first.id}" }) { (p, depth) ->
                    ProjectRow(p, depth, counts[p.id] ?: 0, vm) { nav.navigate(Routes.project(p.id)) }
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
            onClick = { showCreate = true },
            icon = { Icon(Icons.Outlined.Add, null) },
            text = { Text(stringResource(R.string.new_project)) },
            modifier = Modifier.align(Alignment.BottomEnd).padding(16.dp),
        )
    }

    if (showCreate) {
        CreateProjectDialog(
            projects = tree.map { it.first },
            onDismiss = { showCreate = false },
            onCreate = { title, color, parent ->
                vm.createProject(title, color, parent) { nav.navigate(Routes.project(it.id)) }
                showCreate = false
            },
        )
    }
}

@OptIn(ExperimentalFoundationApi::class)
@Composable
private fun ProjectRow(p: ProjectEntity, depth: Int, count: Int, vm: MainViewModel, favorite: Boolean = false, onClick: () -> Unit) {
    val haptics = LocalHapticFeedback.current
    var menu by remember { mutableStateOf(false) }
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
        ProjectMenu(p, expanded = menu, onDismiss = { menu = false }, vm = vm)
    }
}

/** Long press menu of a project: favorite, edit, archive, delete. Also used by the project screen. */
@Composable
fun ProjectMenu(p: ProjectEntity, expanded: Boolean, onDismiss: () -> Unit, vm: MainViewModel, onRemoved: () -> Unit = {}) {
    var edit by remember { mutableStateOf(false) }
    var confirmDelete by remember { mutableStateOf(false) }
    DropdownMenu(expanded = expanded, onDismissRequest = onDismiss) {
        DropdownMenuItem(
            text = { Text(stringResource(if (p.isFavorite) R.string.project_favorite_remove else R.string.project_favorite_add)) },
            leadingIcon = { Icon(if (p.isFavorite) Icons.Filled.Star else Icons.Outlined.StarOutline, null) },
            onClick = { onDismiss(); vm.toggleProjectFavorite(p) },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.project_edit)) },
            leadingIcon = { Icon(Icons.Outlined.Edit, null) },
            onClick = { onDismiss(); edit = true },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.project_archive)) },
            leadingIcon = { Icon(Icons.Outlined.Archive, null) },
            onClick = { onDismiss(); vm.archiveProject(p); onRemoved() },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) },
            leadingIcon = { Icon(Icons.Outlined.Delete, null, tint = MaterialTheme.colorScheme.error) },
            onClick = { onDismiss(); confirmDelete = true },
        )
    }
    if (edit) {
        EditProjectDialog(p, onDismiss = { edit = false }) { title, color ->
            vm.editProject(p, title, color)
            edit = false
        }
    }
    if (confirmDelete) {
        AlertDialog(
            onDismissRequest = { confirmDelete = false },
            title = { Text(stringResource(R.string.project_delete_title)) },
            text = { Text(stringResource(R.string.project_delete_text, p.title)) },
            confirmButton = {
                TextButton(onClick = { confirmDelete = false; vm.deleteProject(p); onRemoved() }) {
                    Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error)
                }
            },
            dismissButton = { TextButton(onClick = { confirmDelete = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
private fun EditProjectDialog(p: ProjectEntity, onDismiss: () -> Unit, onSave: (String, String) -> Unit) {
    var title by remember { mutableStateOf(p.title) }
    var color by remember { mutableStateOf(p.hexColor) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.project_edit)) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                OutlinedTextField(
                    value = title,
                    onValueChange = { title = it },
                    label = { Text(stringResource(R.string.title)) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                ColorPickerRow(color) { color = it }
            }
        },
        confirmButton = {
            TextButton(onClick = { onSave(title.trim(), color) }, enabled = title.isNotBlank()) { Text(stringResource(R.string.save)) }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
private fun CreateProjectDialog(projects: List<ProjectEntity>, onDismiss: () -> Unit, onCreate: (String, String, Long) -> Unit) {
    var title by remember { mutableStateOf("") }
    var color by remember { mutableStateOf("") }
    var parent by remember { mutableLongStateOf(0L) }
    var parentMenu by remember { mutableStateOf(false) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.new_project)) },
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
            TextButton(onClick = { onCreate(title.trim(), color, parent) }, enabled = title.isNotBlank()) {
                Text(stringResource(R.string.create))
            }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}
