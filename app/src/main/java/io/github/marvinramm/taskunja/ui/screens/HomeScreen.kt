package io.github.marvinramm.taskunja.ui.screens

import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.CalendarMonth
import androidx.compose.material.icons.filled.Folder
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Today
import androidx.compose.material.icons.outlined.CalendarMonth
import androidx.compose.material.icons.outlined.Celebration
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.EventAvailable
import androidx.compose.material.icons.outlined.Folder
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.SearchOff
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.Sync
import androidx.compose.material.icons.outlined.Today
import androidx.compose.material3.Badge
import androidx.compose.material3.BadgedBox
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavHostController
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.TaskFilters
import io.github.marvinramm.taskunja.ui.HomeTab
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.Routes
import io.github.marvinramm.taskunja.ui.components.EmptyState
import io.github.marvinramm.taskunja.ui.components.QuickAddContent
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.ui.taskRows
import io.github.marvinramm.taskunja.ui.theme.OverdueColor
import io.github.marvinramm.taskunja.util.DateUtil
import androidx.compose.ui.platform.LocalContext
import java.time.LocalDate
import java.time.LocalTime

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun HomeScreen(
    vm: MainViewModel,
    nav: NavHostController,
    snackbar: SnackbarHostState,
    tab: HomeTab,
    onTabChange: (HomeTab) -> Unit,
) {
    val syncing by vm.syncing.collectAsStateWithLifecycle()
    val refreshing by vm.refreshing.collectAsStateWithLifecycle()
    val pending by vm.pendingCount.collectAsStateWithLifecycle()
    val settings by vm.settings.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    var showQuickAdd by rememberSaveable { mutableStateOf(false) }
    val scrollBehavior = TopAppBarDefaults.enterAlwaysScrollBehavior()

    Scaffold(
        modifier = Modifier.nestedScroll(scrollBehavior.nestedScrollConnection),
        topBar = {
            TopAppBar(
                title = {
                    Text(
                        when (tab) {
                            HomeTab.TODAY -> stringResource(R.string.tab_today)
                            HomeTab.UPCOMING -> stringResource(R.string.tab_upcoming)
                            HomeTab.PROJECTS -> stringResource(R.string.tab_projects)
                            HomeTab.SEARCH -> stringResource(R.string.tab_search)
                        }
                    )
                },
                actions = {
                    IconButton(onClick = { vm.refresh() }) {
                        BadgedBox(badge = { if (pending > 0) Badge { Text(pending.toString()) } }) {
                            SyncIcon(spinning = syncing || refreshing, contentDescription = stringResource(R.string.sync_now))
                        }
                    }
                    IconButton(onClick = { nav.navigate(Routes.SETTINGS) }) {
                        Icon(Icons.Outlined.Settings, stringResource(R.string.settings))
                    }
                },
                scrollBehavior = scrollBehavior,
            )
        },
        bottomBar = {
            NavigationBar {
                NavItem(tab == HomeTab.TODAY, Icons.Filled.Today, Icons.Outlined.Today, stringResource(R.string.tab_today)) { onTabChange(HomeTab.TODAY) }
                NavItem(tab == HomeTab.UPCOMING, Icons.Filled.CalendarMonth, Icons.Outlined.CalendarMonth, stringResource(R.string.tab_upcoming)) { onTabChange(HomeTab.UPCOMING) }
                NavItem(tab == HomeTab.PROJECTS, Icons.Filled.Folder, Icons.Outlined.Folder, stringResource(R.string.tab_projects)) { onTabChange(HomeTab.PROJECTS) }
                NavItem(tab == HomeTab.SEARCH, Icons.Filled.Search, Icons.Outlined.Search, stringResource(R.string.tab_search)) { onTabChange(HomeTab.SEARCH) }
            }
        },
        floatingActionButton = {
            if (tab != HomeTab.PROJECTS) {
                FloatingActionButton(onClick = { showQuickAdd = true }) {
                    Icon(Icons.Filled.Add, stringResource(R.string.new_task))
                }
            }
        },
        snackbarHost = { SnackbarHost(snackbar) },
    ) { padding ->
        PullToRefreshBox(
            isRefreshing = refreshing,
            onRefresh = { vm.refresh() },
            modifier = Modifier.padding(padding).fillMaxSize(),
        ) {
            when (tab) {
                HomeTab.TODAY -> TodayTab(vm, nav)
                HomeTab.UPCOMING -> UpcomingTab(vm, nav)
                HomeTab.PROJECTS -> ProjectsTab(vm, nav)
                HomeTab.SEARCH -> SearchTab(vm, nav)
            }
        }
    }

    if (showQuickAdd) {
        ModalBottomSheet(
            onDismissRequest = { showQuickAdd = false },
            sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true),
        ) {
            QuickAddContent(
                initialText = if (tab == HomeTab.TODAY) stringResource(R.string.today_keyword) + " " else "",
                initialProjectId = settings.defaultProjectId,
                projects = projects,
                defaultHour = settings.defaultHour,
                onSubmit = { text, projectId -> vm.quickAdd(text, projectId) },
            )
        }
    }
}

@Composable
private fun androidx.compose.foundation.layout.RowScope.NavItem(
    selected: Boolean,
    filled: ImageVector,
    outlined: ImageVector,
    label: String,
    onClick: () -> Unit,
) {
    NavigationBarItem(
        selected = selected,
        onClick = onClick,
        icon = { Icon(if (selected) filled else outlined, null) },
        label = { Text(label) },
    )
}

// ------------------------------------------------------------------------------------------------
// Today
// ------------------------------------------------------------------------------------------------

@Composable
private fun TodayTab(vm: MainViewModel, nav: NavHostController) {
    val tasks by vm.openTasks.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    val session by vm.session.collectAsStateWithLifecycle()
    val byId = remember(projects) { projects.associateBy { it.id } }
    val overdue = remember(tasks) { TaskFilters.overdue(tasks) }
    val today = remember(tasks) { TaskFilters.dueToday(tasks) }
    val favorites = remember(tasks) { TaskFilters.open(tasks).filter { it.isFavorite && it.dueDate == null } }
    var overdueExpanded by rememberSaveable { mutableStateOf(true) }

    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
        item(key = "header") {
            TodayHeader(session?.displayName.orEmpty(), today.size, overdue.size)
        }
        if (overdue.isNotEmpty()) {
            item(key = "overdue-h") {
                SectionHeader(
                    stringResource(R.string.section_overdue, overdue.size),
                    color = OverdueColor,
                ) {
                    TextButton(onClick = { vm.rescheduleAll(overdue, LocalDate.now()) }) {
                        Text(stringResource(R.string.move_all_to_today))
                    }
                    TextButton(onClick = { overdueExpanded = !overdueExpanded }) {
                        Text(stringResource(if (overdueExpanded) R.string.collapse else R.string.expand))
                    }
                }
            }
            if (overdueExpanded) taskRows(overdue, byId, vm, nav, keyPrefix = "o")
        }
        item(key = "today-h") { SectionHeader(stringResource(R.string.section_today, today.size)) }
        if (today.isEmpty()) {
            item(key = "empty") {
                EmptyState(
                    Icons.Outlined.Celebration,
                    stringResource(R.string.empty_today_title),
                    stringResource(R.string.empty_today_subtitle),
                )
            }
        } else {
            taskRows(today, byId, vm, nav, keyPrefix = "t")
        }
        if (favorites.isNotEmpty()) {
            item(key = "fav-h") { SectionHeader(stringResource(R.string.section_favorites)) }
            taskRows(favorites, byId, vm, nav, keyPrefix = "f")
        }
    }
}

@Composable
private fun TodayHeader(name: String, today: Int, overdue: Int) {
    val hour = LocalTime.now().hour
    val greeting = stringResource(
        when (hour) {
            in 5..10 -> R.string.greeting_morning
            in 11..17 -> R.string.greeting_day
            else -> R.string.greeting_evening
        }
    )
    Card(
        modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.primaryContainer),
        shape = MaterialTheme.shapes.large,
    ) {
        Row(Modifier.padding(20.dp), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(
                    if (name.isBlank()) greeting else "$greeting, ${name.substringBefore(' ')}",
                    style = MaterialTheme.typography.headlineSmall,
                    color = MaterialTheme.colorScheme.onPrimaryContainer,
                )
                Spacer(Modifier.height(4.dp))
                Text(
                    DateUtil.dayHeader(LocalDate.now()),
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onPrimaryContainer.copy(alpha = 0.8f),
                )
                Spacer(Modifier.height(10.dp))
                Text(
                    pluralStringResource(R.plurals.today_summary, today, today) +
                        if (overdue > 0) " · " + pluralStringResource(R.plurals.overdue_summary, overdue, overdue) else "",
                    style = MaterialTheme.typography.labelLarge,
                    color = MaterialTheme.colorScheme.onPrimaryContainer,
                )
            }
            Box(
                Modifier.size(64.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    (today + overdue).toString(),
                    style = MaterialTheme.typography.headlineMedium,
                    color = MaterialTheme.colorScheme.onPrimary,
                )
            }
        }
    }
}

// ------------------------------------------------------------------------------------------------
// Upcoming
// ------------------------------------------------------------------------------------------------

@Composable
private fun UpcomingTab(vm: MainViewModel, nav: NavHostController) {
    val tasks by vm.openTasks.collectAsStateWithLifecycle()
    val projects by vm.projects.collectAsStateWithLifecycle()
    val byId = remember(projects) { projects.associateBy { it.id } }
    val days = remember(tasks) { TaskFilters.byDay(tasks, 14) }
    val overdue = remember(tasks) { TaskFilters.overdue(tasks) }
    val later = remember(tasks) { TaskFilters.later(tasks, 14) }
    val noDate = remember(tasks) { TaskFilters.open(tasks).filter { it.dueDate == null }.sortedWith(TaskFilters.priorityOrder) }
    var selected by rememberSaveable { mutableStateOf<String?>(null) }
    val selectedDate = selected?.let { LocalDate.parse(it) }

    Column(Modifier.fillMaxSize()) {
        // Week strip
        LazyRow(
            contentPadding = PaddingValues(horizontal = 12.dp, vertical = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            items(days, key = { it.first.toString() }) { (date, list) ->
                DayChip(date, list.size, date == selectedDate) {
                    selected = if (date == selectedDate) null else date.toString()
                }
            }
        }
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
            if (selectedDate == null && overdue.isNotEmpty()) {
                item(key = "o-h") { SectionHeader(stringResource(R.string.section_overdue, overdue.size), color = OverdueColor) }
                taskRows(overdue, byId, vm, nav, keyPrefix = "o")
            }
            days.filter { selectedDate == null || it.first == selectedDate }.forEach { (date, list) ->
                if (list.isNotEmpty() || selectedDate != null) {
                    item(key = "h$date") { SectionHeader(DateUtil.dayHeader(date)) }
                    if (list.isEmpty()) {
                        item(key = "e$date") {
                            EmptyState(Icons.Outlined.EventAvailable, stringResource(R.string.empty_day))
                        }
                    }
                    taskRows(list, byId, vm, nav, keyPrefix = "d$date-")
                }
            }
            if (selectedDate == null) {
                if (later.isNotEmpty()) {
                    item(key = "later-h") { SectionHeader(stringResource(R.string.section_later)) }
                    taskRows(later, byId, vm, nav, keyPrefix = "l")
                }
                if (noDate.isNotEmpty()) {
                    item(key = "nodate-h") { SectionHeader(stringResource(R.string.section_no_date)) }
                    taskRows(noDate, byId, vm, nav, keyPrefix = "n")
                }
                if (tasks.isEmpty()) {
                    item(key = "empty") {
                        EmptyState(Icons.Outlined.Celebration, stringResource(R.string.empty_all_title), stringResource(R.string.empty_all_subtitle))
                    }
                }
            }
        }
    }
}

@Composable
private fun DayChip(date: LocalDate, count: Int, selected: Boolean, onClick: () -> Unit) {
    val bg = if (selected) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.surfaceContainerHigh
    val fg = if (selected) MaterialTheme.colorScheme.onPrimary else MaterialTheme.colorScheme.onSurface
    val isToday = date == LocalDate.now()
    Column(
        Modifier.width(52.dp).clip(MaterialTheme.shapes.medium).background(bg)
            .clickable(onClick = onClick)
            .padding(vertical = 8.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Text(
            date.dayOfWeek.getDisplayName(java.time.format.TextStyle.SHORT, java.util.Locale.getDefault()),
            style = MaterialTheme.typography.labelSmall,
            color = if (isToday && !selected) MaterialTheme.colorScheme.primary else fg.copy(alpha = 0.8f),
        )
        Text(date.dayOfMonth.toString(), style = MaterialTheme.typography.titleMedium, color = fg)
        Box(
            Modifier.padding(top = 2.dp).size(6.dp).clip(CircleShape)
                .background(if (count > 0) (if (selected) fg else MaterialTheme.colorScheme.primary) else androidx.compose.ui.graphics.Color.Transparent)
        )
    }
}

// ------------------------------------------------------------------------------------------------
// Search
// ------------------------------------------------------------------------------------------------

@Composable
private fun SearchTab(vm: MainViewModel, nav: NavHostController) {
    val context = LocalContext.current
    var query by rememberSaveable { mutableStateOf("") }
    val projects by vm.projects.collectAsStateWithLifecycle()
    val byId = remember(projects) { projects.associateBy { it.id } }
    val repo = context.container.repository
    val results by remember(query) {
        if (query.isBlank()) kotlinx.coroutines.flow.flowOf(emptyList()) else repo.search(query.trim())
    }.collectAsState(initial = emptyList())

    Column(Modifier.fillMaxSize()) {
        OutlinedTextField(
            value = query,
            onValueChange = { query = it },
            modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp),
            placeholder = { Text(stringResource(R.string.search_hint)) },
            leadingIcon = { Icon(Icons.Outlined.Search, null) },
            trailingIcon = {
                if (query.isNotEmpty()) IconButton(onClick = { query = "" }) { Icon(Icons.Outlined.Close, null) }
            },
            singleLine = true,
            shape = MaterialTheme.shapes.extraLarge,
        )
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
            if (query.isNotBlank() && results.isEmpty()) {
                item { EmptyState(Icons.Outlined.SearchOff, stringResource(R.string.search_empty)) }
            }
            taskRows(results, byId, vm, nav, keyPrefix = "s")
        }
    }
}

/**
 * Sync arrows that turn while [spinning] is true. Every started turn is completed, so even a sync that is done
 * after 200 ms shows one full, smooth rotation instead of a barely visible twitch.
 */
@Composable
fun SyncIcon(spinning: Boolean, contentDescription: String?) {
    val rotation = remember { androidx.compose.animation.core.Animatable(0f) }
    val active by androidx.compose.runtime.rememberUpdatedState(spinning)
    LaunchedEffect(Unit) {
        androidx.compose.runtime.snapshotFlow { active }.collect { on ->
            if (!on) return@collect
            do {
                rotation.snapTo(0f)
                rotation.animateTo(-360f, tween(900, easing = LinearEasing))
            } while (active)
        }
    }
    Icon(Icons.Outlined.Sync, contentDescription, Modifier.rotate(rotation.value))
}
