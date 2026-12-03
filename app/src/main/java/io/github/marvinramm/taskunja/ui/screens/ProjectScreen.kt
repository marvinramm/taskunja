package io.github.marvinramm.taskunja.ui.screens

import android.app.Application
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.DriveFileMove
import androidx.compose.material.icons.automirrored.outlined.ViewList
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.Event
import androidx.compose.material.icons.outlined.MoreVert
import androidx.compose.material.icons.outlined.Sort
import androidx.compose.material.icons.outlined.TaskAlt
import androidx.compose.material.icons.outlined.ViewKanban
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.navigation.NavHostController
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.KanbanColumn
import io.github.marvinramm.taskunja.data.TaskFilters
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.remote.userMessage
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.Routes
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.EmptyState
import io.github.marvinramm.taskunja.ui.components.LabelChip
import io.github.marvinramm.taskunja.ui.components.QuickAddContent
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.ui.taskRows
import io.github.marvinramm.taskunja.ui.theme.OverdueColor
import io.github.marvinramm.taskunja.util.DateUtil
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

enum class ProjectSort { DUE, PRIORITY, TITLE, CREATED }

class ProjectViewModel(app: Application, handle: SavedStateHandle) : AndroidViewModel(app) {
    private val repo = app.container.repository
    val projectId: Long = handle.get<Long>("id") ?: 0L
    val isFilter = projectId < 0

    val project: StateFlow<ProjectEntity?> =
        repo.observeProject(projectId).stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)
    val localTasks: StateFlow<List<TaskEntity>> =
        repo.observeProjectTasks(projectId).stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), emptyList())

    val kanbanMode = MutableStateFlow(false)
    val sort = MutableStateFlow(ProjectSort.DUE)
    val showDone = MutableStateFlow(false)
    val doneTasks = MutableStateFlow<List<TaskEntity>>(emptyList())
    val remoteTasks = MutableStateFlow<List<TaskEntity>>(emptyList())
    val columns = MutableStateFlow<List<KanbanColumn>>(emptyList())
    val loading = MutableStateFlow(false)
    val error = MutableStateFlow<String?>(null)
    private var kanbanViewId = 0L

    fun refresh() = viewModelScope.launch {
        val p = project.value ?: repo.observeProject(projectId).first() ?: return@launch
        loading.value = true
        error.value = null
        runCatching {
            if (isFilter) remoteTasks.value = repo.remoteViewTasks(p, null).filter { !it.done }
            if (showDone.value) doneTasks.value = repo.remoteViewTasks(p, "done = true")
            if (kanbanMode.value) {
                val (viewId, cols) = repo.loadKanban(p)
                kanbanViewId = viewId
                columns.value = cols
            }
        }.onFailure { error.value = it.userMessage() }
        loading.value = false
    }

    fun toggleDone() {
        showDone.value = !showDone.value
        if (showDone.value) refresh() else doneTasks.value = emptyList()
    }

    fun setKanban(on: Boolean) {
        kanbanMode.value = on
        if (on) refresh()
    }

    fun moveTask(task: TaskEntity, bucketId: Long) = viewModelScope.launch {
        runCatching { repo.moveToBucket(projectId, kanbanViewId, task.id, bucketId) }
            .onFailure { error.value = it.userMessage() }
        refresh()
    }

    fun addBucket(title: String) = viewModelScope.launch {
        runCatching { repo.createBucket(projectId, kanbanViewId, title) }
            .onFailure { error.value = it.userMessage() }
        refresh()
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ProjectScreen(vm: MainViewModel, nav: NavHostController, snackbar: SnackbarHostState) {
    val pvm: ProjectViewModel = viewModel()
    val project by pvm.project.collectAsStateWithLifecycle()
    val local by pvm.localTasks.collectAsStateWithLifecycle()
    val remote by pvm.remoteTasks.collectAsStateWithLifecycle()
    val done by pvm.doneTasks.collectAsStateWithLifecycle()
    val showDone by pvm.showDone.collectAsStateWithLifecycle()
    val kanban by pvm.kanbanMode.collectAsStateWithLifecycle()
    val sort by pvm.sort.collectAsStateWithLifecycle()
    val loading by pvm.loading.collectAsStateWithLifecycle()
    val error by pvm.error.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    val settings by vm.settings.collectAsStateWithLifecycle()
    val byId = remember(projects) { projects.associateBy { it.id } }
    var sortMenu by remember { mutableStateOf(false) }
    var showQuickAdd by rememberSaveable { mutableStateOf(false) }
    var projectMenu by remember { mutableStateOf(false) }
    val projectActions = rememberProjectActions(vm, nav, onGone = { nav.popBackStack() })

    LaunchedEffect(project?.id) { if (project != null && (pvm.isFilter || showDone)) pvm.refresh() }
    LaunchedEffect(error) { error?.let { snackbar.showSnackbar(it) } }

    val base = if (pvm.isFilter) remote else local.filter { !it.done }
    val open = remember(base, sort) {
        when (sort) {
            ProjectSort.DUE -> base.sortedWith(TaskFilters.defaultOrder)
            ProjectSort.PRIORITY -> base.sortedWith(TaskFilters.priorityOrder)
            ProjectSort.TITLE -> base.sortedBy { it.title.lowercase() }
            ProjectSort.CREATED -> base.sortedByDescending { it.created ?: 0 }
        }
    }
    val locallyDone = local.filter { it.done }
    val doneList = (locallyDone + done.filter { d -> locallyDone.none { it.id == d.id } })
        .sortedByDescending { it.doneAt ?: 0 }

    Scaffold(
        topBar = {
            TopAppBar(
                navigationIcon = {
                    IconButton(onClick = { nav.popBackStack() }) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) }
                },
                title = {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        ColorDot(project?.hexColor, 14)
                        Spacer(Modifier.width(10.dp))
                        Text(project?.title ?: "", maxLines = 1, overflow = TextOverflow.Ellipsis)
                    }
                },
                actions = {
                    if (!pvm.isFilter && (project?.kanbanViewId ?: 0) > 0) {
                        IconButton(onClick = { pvm.setKanban(!kanban) }) {
                            Icon(
                                if (kanban) Icons.AutoMirrored.Outlined.ViewList else Icons.Outlined.ViewKanban,
                                stringResource(if (kanban) R.string.view_list else R.string.view_kanban),
                            )
                        }
                    }
                    if (!kanban) {
                        Box {
                            IconButton(onClick = { sortMenu = true }) { Icon(Icons.Outlined.Sort, stringResource(R.string.sort)) }
                            DropdownMenu(expanded = sortMenu, onDismissRequest = { sortMenu = false }) {
                                listOf(
                                    ProjectSort.DUE to R.string.sort_due,
                                    ProjectSort.PRIORITY to R.string.sort_priority,
                                    ProjectSort.TITLE to R.string.sort_title,
                                    ProjectSort.CREATED to R.string.sort_created,
                                ).forEach { (s, label) ->
                                    DropdownMenuItem(
                                        text = { Text(stringResource(label)) },
                                        onClick = { pvm.sort.value = s; sortMenu = false },
                                        trailingIcon = { if (s == sort) Icon(Icons.Outlined.CheckCircle, null) },
                                    )
                                }
                            }
                        }
                        if (!pvm.isFilter) {
                            IconButton(onClick = { pvm.toggleDone() }) {
                                Icon(
                                    Icons.Outlined.TaskAlt,
                                    stringResource(if (showDone) R.string.hide_done else R.string.show_done),
                                    tint = if (showDone) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.onSurfaceVariant,
                                )
                            }
                        }
                    }
                    val current = project
                    if (!pvm.isFilter && current != null) {
                        Box {
                            IconButton(onClick = { projectMenu = true }) { Icon(Icons.Outlined.MoreVert, stringResource(R.string.edit_project)) }
                            ProjectMenu(current, expanded = projectMenu, onDismiss = { projectMenu = false }, actions = projectActions)
                        }
                    }
                },
            )
        },
        floatingActionButton = {
            if (!pvm.isFilter) {
                FloatingActionButton(onClick = { showQuickAdd = true }) { Icon(Icons.Filled.Add, stringResource(R.string.new_task)) }
            }
        },
        snackbarHost = { SnackbarHost(snackbar) },
    ) { padding ->
        PullToRefreshBox(
            isRefreshing = loading,
            onRefresh = { vm.sync(); pvm.refresh() },
            modifier = Modifier.padding(padding).fillMaxSize(),
        ) {
            if (kanban) {
                KanbanBoard(pvm, nav)
            } else {
                LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
                    if (open.isEmpty() && !loading) {
                        item { EmptyState(Icons.Outlined.TaskAlt, stringResource(R.string.empty_project)) }
                    }
                    taskRows(open, byId, vm, nav, showProject = pvm.isFilter, keyPrefix = "p")
                    if (showDone && doneList.isNotEmpty()) {
                        item(key = "done-h") { SectionHeader(stringResource(R.string.section_done, doneList.size)) }
                        taskRows(doneList, byId, vm, nav, showProject = false, keyPrefix = "d")
                    }
                }
            }
        }
    }

    if (showQuickAdd) {
        ModalBottomSheet(
            onDismissRequest = { showQuickAdd = false },
            sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true),
        ) {
            QuickAddContent(
                initialText = "",
                initialProjectId = pvm.projectId,
                projects = projects,
                defaultHour = settings.defaultHour,
                onSubmit = { text, projectId ->
                    vm.quickAdd(text, projectId)
                    if (kanban) pvm.refresh()
                },
            )
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun KanbanBoard(pvm: ProjectViewModel, nav: NavHostController) {
    val columns by pvm.columns.collectAsStateWithLifecycle()
    val loading by pvm.loading.collectAsStateWithLifecycle()
    var newBucket by remember { mutableStateOf(false) }

    if (columns.isEmpty() && loading) {
        Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator() }
        return
    }
    LazyRow(
        Modifier.fillMaxSize(),
        contentPadding = PaddingValues(12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        items(columns, key = { it.bucket.id }) { col ->
            Card(
                modifier = Modifier.width(290.dp).fillMaxHeight(),
                colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainer),
            ) {
                Row(Modifier.padding(start = 16.dp, end = 8.dp, top = 12.dp, bottom = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                    Text(col.bucket.title, style = MaterialTheme.typography.titleSmall, modifier = Modifier.weight(1f))
                    val limit = if (col.bucket.limit > 0) "/${col.bucket.limit}" else ""
                    Text("${col.tasks.size}$limit", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                LazyColumn(contentPadding = PaddingValues(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    items(col.tasks, key = { it.id }) { task ->
                        KanbanCard(task, columns.filter { it.bucket.id != col.bucket.id }, pvm, onOpen = { nav.navigate(Routes.task(task.id)) })
                    }
                }
            }
        }
        item(key = "add") {
            TextButton(onClick = { newBucket = true }, modifier = Modifier.padding(top = 4.dp)) {
                Icon(Icons.Outlined.Add, null)
                Spacer(Modifier.width(6.dp))
                Text(stringResource(R.string.new_bucket))
            }
        }
    }

    if (newBucket) {
        var title by remember { mutableStateOf("") }
        AlertDialog(
            onDismissRequest = { newBucket = false },
            title = { Text(stringResource(R.string.new_bucket)) },
            text = { OutlinedTextField(value = title, onValueChange = { title = it }, singleLine = true, label = { Text(stringResource(R.string.title)) }) },
            confirmButton = {
                TextButton(enabled = title.isNotBlank(), onClick = { pvm.addBucket(title.trim()); newBucket = false }) { Text(stringResource(R.string.create)) }
            },
            dismissButton = { TextButton(onClick = { newBucket = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun KanbanCard(task: TaskEntity, targets: List<KanbanColumn>, pvm: ProjectViewModel, onOpen: () -> Unit) {
    var menu by remember { mutableStateOf(false) }
    Card(
        modifier = Modifier.fillMaxWidth().clickable(onClick = onOpen),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
        elevation = CardDefaults.cardElevation(defaultElevation = 1.dp),
    ) {
        Row(Modifier.padding(start = 12.dp, top = 10.dp, bottom = 10.dp), verticalAlignment = Alignment.Top) {
            Column(Modifier.weight(1f)) {
                Text(task.title, style = MaterialTheme.typography.bodyMedium, maxLines = 3, overflow = TextOverflow.Ellipsis)
                if (task.dueDate != null || task.labels.isNotEmpty()) {
                    Spacer(Modifier.height(6.dp))
                    FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        task.dueDate?.let {
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                val c = if (DateUtil.isOverdue(it) && !task.done) OverdueColor else MaterialTheme.colorScheme.onSurfaceVariant
                                Icon(Icons.Outlined.Event, null, tint = c, modifier = Modifier.size(14.dp))
                                Spacer(Modifier.width(3.dp))
                                Text(DateUtil.friendly(it), style = MaterialTheme.typography.labelSmall, color = c)
                            }
                        }
                        task.labels.forEach { LabelChip(it) }
                    }
                }
            }
            Box {
                IconButton(onClick = { menu = true }) { Icon(Icons.Outlined.MoreVert, stringResource(R.string.move_to)) }
                DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
                    Text(
                        stringResource(R.string.move_to),
                        style = MaterialTheme.typography.labelMedium,
                        modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp),
                    )
                    targets.forEach { col ->
                        DropdownMenuItem(
                            text = { Text(col.bucket.title) },
                            leadingIcon = { Icon(Icons.AutoMirrored.Outlined.DriveFileMove, null) },
                            onClick = { menu = false; pvm.moveTask(task, col.bucket.id) },
                        )
                    }
                }
            }
        }
    }
}
