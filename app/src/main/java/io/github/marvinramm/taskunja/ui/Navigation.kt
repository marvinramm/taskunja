package io.github.marvinramm.taskunja.ui

import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.SnackbarDuration
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.SnackbarResult
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavHostController
import androidx.navigation.NavType
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import androidx.navigation.navArgument
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.sync.SyncScheduler
import io.github.marvinramm.taskunja.ui.components.SwipeTaskItem
import io.github.marvinramm.taskunja.ui.components.TaskMenuActions
import io.github.marvinramm.taskunja.ui.screens.HomeScreen
import io.github.marvinramm.taskunja.ui.screens.LoginScreen
import io.github.marvinramm.taskunja.ui.screens.ProjectScreen
import io.github.marvinramm.taskunja.ui.screens.SettingsScreen
import io.github.marvinramm.taskunja.ui.screens.TaskDetailScreen
import io.github.marvinramm.taskunja.ui.theme.parseHex
import java.time.LocalDate

object Routes {
    const val HOME = "home"
    const val PROJECT = "project/{id}"
    const val TASK = "task/{id}"
    const val SETTINGS = "settings"
    fun project(id: Long) = "project/$id"
    fun task(id: Long) = "task/$id"
}

enum class HomeTab { TODAY, UPCOMING, PROJECTS, SEARCH }

@Composable
fun TaskunjaNavHost(
    vm: MainViewModel,
    pendingTaskId: Long,
    onPendingTaskConsumed: () -> Unit,
    pendingScreen: String?,
    onPendingScreenConsumed: () -> Unit,
) {
    val session by vm.session.collectAsStateWithLifecycle()
    val context = LocalContext.current
    UpdateDialogs(vm)
    if (session == null) {
        LoginScreen(onLoggedIn = {
            vm.sync()
            SyncScheduler.schedulePeriodic(context, vm.settings.value.syncIntervalMinutes)
        })
        return
    }

    // Android 13+: ask once for the notification permission needed for reminders.
    val notificationPermission = androidx.activity.compose.rememberLauncherForActivityResult(
        androidx.activity.result.contract.ActivityResultContracts.RequestPermission()
    ) { granted -> if (granted) vm.refreshAlarms() }
    LaunchedEffect(Unit) {
        if (android.os.Build.VERSION.SDK_INT >= 33 &&
            androidx.core.content.ContextCompat.checkSelfPermission(context, android.Manifest.permission.POST_NOTIFICATIONS) !=
            android.content.pm.PackageManager.PERMISSION_GRANTED
        ) {
            notificationPermission.launch(android.Manifest.permission.POST_NOTIFICATIONS)
        }
    }

    val nav = rememberNavController()
    val snackbar = remember { SnackbarHostState() }
    var tab by rememberSaveable { mutableIntStateOf(HomeTab.TODAY.ordinal) }

    LaunchedEffect(pendingTaskId) {
        if (pendingTaskId != 0L) {
            nav.navigate(Routes.task(pendingTaskId)) { launchSingleTop = true }
            onPendingTaskConsumed()
        }
    }
    LaunchedEffect(pendingScreen) {
        when (pendingScreen) {
            "today" -> tab = HomeTab.TODAY.ordinal
            "upcoming" -> tab = HomeTab.UPCOMING.ordinal
            "search" -> tab = HomeTab.SEARCH.ordinal
        }
        if (pendingScreen != null) {
            nav.popBackStack(Routes.HOME, inclusive = false)
            onPendingScreenConsumed()
        }
    }

    // Snackbars with undo for destructive / quick actions
    LaunchedEffect(Unit) {
        vm.events.collect { e ->
            val res = context.resources
            when (e) {
                is UiEvent.Message -> snackbar.showSnackbar(e.text, duration = SnackbarDuration.Short)
                is UiEvent.Created -> snackbar.showSnackbar(res.getString(R.string.task_created), duration = SnackbarDuration.Short)
                is UiEvent.Completed -> {
                    val msg = if (e.task.isRepeating) res.getString(R.string.task_done_repeat, e.task.title)
                    else res.getString(R.string.task_done, e.task.title)
                    if (snackbar.showSnackbar(msg, res.getString(R.string.undo), duration = SnackbarDuration.Short) == SnackbarResult.ActionPerformed) {
                        vm.restore(e.task)
                    }
                }
                is UiEvent.Rescheduled -> {
                    if (snackbar.showSnackbar(res.getString(R.string.task_rescheduled), res.getString(R.string.undo), duration = SnackbarDuration.Short) == SnackbarResult.ActionPerformed) {
                        vm.restore(e.task)
                    }
                }
                is UiEvent.Deleted -> {
                    if (snackbar.showSnackbar(res.getString(R.string.task_deleted), res.getString(R.string.undo), duration = SnackbarDuration.Long) == SnackbarResult.ActionPerformed) {
                        vm.undoDelete(e.task)
                    }
                }
            }
        }
    }

    NavHost(navController = nav, startDestination = Routes.HOME) {
        composable(Routes.HOME) {
            HomeScreen(
                vm = vm,
                nav = nav,
                snackbar = snackbar,
                tab = HomeTab.entries[tab],
                onTabChange = { tab = it.ordinal },
            )
        }
        composable(Routes.PROJECT, arguments = listOf(navArgument("id") { type = NavType.LongType })) {
            ProjectScreen(vm = vm, nav = nav, snackbar = snackbar)
        }
        composable(Routes.TASK, arguments = listOf(navArgument("id") { type = NavType.LongType })) {
            TaskDetailScreen(vm = vm, nav = nav, snackbar = snackbar)
        }
        composable(Routes.SETTINGS) {
            SettingsScreen(vm = vm, nav = nav)
        }
    }
}

/** Shared list rendering for task rows with swipe actions. */
fun LazyListScope.taskRows(
    tasks: List<TaskEntity>,
    projects: Map<Long, ProjectEntity>,
    vm: MainViewModel,
    nav: NavHostController,
    showProject: Boolean = true,
    keyPrefix: String = "",
) {
    items(tasks, key = { keyPrefix + it.id }) { task ->
        val project = projects[task.projectId]
        SwipeTaskItem(
            task = task,
            projectName = if (showProject) project?.title else null,
            projectColor = parseHex(project?.hexColor),
            onToggle = { vm.setDone(task, !task.done) },
            onTomorrow = { vm.reschedule(task, LocalDate.now().plusDays(1)) },
            onClick = { nav.navigate(Routes.task(task.id)) },
            modifier = Modifier.animateItem(),
            menuActions = TaskMenuActions(
                onToday = { vm.reschedule(task, LocalDate.now()) },
                onFavorite = { vm.toggleFavorite(task) },
                onDelete = { vm.delete(task) },
            ),
        )
    }
}

/** Download progress and errors of an app update started from the notification or the settings. */
@Composable
private fun UpdateDialogs(vm: MainViewModel) {
    val state by vm.update.collectAsStateWithLifecycle()
    when (val s = state) {
        is UpdateState.Downloading -> androidx.compose.material3.AlertDialog(
            onDismissRequest = {},
            title = { androidx.compose.material3.Text(androidx.compose.ui.res.stringResource(R.string.update_downloading)) },
            text = {
                androidx.compose.foundation.layout.Column {
                    androidx.compose.material3.Text("Taskunja ${s.info.version}")
                    androidx.compose.foundation.layout.Spacer(Modifier.height(16.dp))
                    if (s.progress < 0f) androidx.compose.material3.LinearProgressIndicator(Modifier.fillMaxWidth())
                    else androidx.compose.material3.LinearProgressIndicator(progress = { s.progress }, modifier = Modifier.fillMaxWidth())
                }
            },
            confirmButton = {},
            dismissButton = {
                androidx.compose.material3.TextButton(onClick = { vm.cancelUpdate() }) {
                    androidx.compose.material3.Text(androidx.compose.ui.res.stringResource(R.string.cancel))
                }
            },
        )
        is UpdateState.Failed -> androidx.compose.material3.AlertDialog(
            onDismissRequest = { vm.clearUpdateState() },
            text = { androidx.compose.material3.Text(androidx.compose.ui.res.stringResource(R.string.update_failed, s.message)) },
            confirmButton = {
                androidx.compose.material3.TextButton(onClick = { vm.clearUpdateState() }) {
                    androidx.compose.material3.Text(androidx.compose.ui.res.stringResource(R.string.ok))
                }
            },
        )
        else -> {}
    }
}
