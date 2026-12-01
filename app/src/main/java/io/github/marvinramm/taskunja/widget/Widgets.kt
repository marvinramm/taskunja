package io.github.marvinramm.taskunja.widget

import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.longPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.glance.ColorFilter
import androidx.glance.GlanceId
import androidx.glance.GlanceModifier
import androidx.glance.GlanceTheme
import androidx.glance.Image
import androidx.glance.ImageProvider
import androidx.glance.LocalContext
import androidx.glance.action.ActionParameters
import androidx.glance.action.actionParametersOf
import androidx.glance.action.clickable
import androidx.glance.appwidget.CheckBox
import androidx.glance.appwidget.GlanceAppWidget
import androidx.glance.appwidget.GlanceAppWidgetManager
import androidx.glance.appwidget.GlanceAppWidgetReceiver
import androidx.glance.appwidget.SizeMode
import androidx.glance.appwidget.action.ActionCallback
import androidx.glance.appwidget.action.actionRunCallback
import androidx.glance.appwidget.action.actionStartActivity
import androidx.glance.appwidget.cornerRadius
import androidx.glance.appwidget.lazy.LazyColumn
import androidx.glance.appwidget.lazy.items
import androidx.glance.appwidget.provideContent
import androidx.glance.appwidget.updateAll
import androidx.glance.background
import androidx.glance.currentState
import androidx.glance.layout.Alignment
import androidx.glance.layout.Box
import androidx.glance.layout.Column
import androidx.glance.layout.Row
import androidx.glance.layout.Spacer
import androidx.glance.layout.fillMaxSize
import androidx.glance.layout.fillMaxWidth
import androidx.glance.layout.height
import androidx.glance.layout.padding
import androidx.glance.layout.size
import androidx.glance.layout.width
import androidx.glance.state.PreferencesGlanceStateDefinition
import androidx.glance.text.FontWeight
import androidx.glance.text.Text
import androidx.glance.text.TextStyle
import androidx.glance.unit.ColorProvider
import io.github.marvinramm.taskunja.MainActivity
import io.github.marvinramm.taskunja.QuickAddActivity
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.TaskFilters
import io.github.marvinramm.taskunja.data.TaskListMode
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.notify.Notifications
import io.github.marvinramm.taskunja.util.DateUtil

object WidgetKeys {
    val mode = stringPreferencesKey("mode")
    val projectId = longPreferencesKey("project_id")
    val title = stringPreferencesKey("title")
    val taskId = ActionParameters.Key<Long>("task_id")
}

object WidgetUpdater {
    suspend fun updateAll(context: Context) {
        TaskListWidget().updateAll(context)
        CountWidget().updateAll(context)
    }
}

private val overdueColor = ColorProvider(Color(0xFFD93025))

private fun openTaskIntent(context: Context, taskId: Long) = Intent(context, MainActivity::class.java).apply {
    action = Intent.ACTION_VIEW
    data = Uri.parse("taskunja://task/$taskId")
    putExtra(Notifications.EXTRA_TASK_ID, taskId)
    flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
}

private fun quickAddIntent(context: Context, projectId: Long = 0) = Intent(context, QuickAddActivity::class.java).apply {
    data = Uri.parse("taskunja://quickadd/$projectId")
    putExtra(QuickAddActivity.EXTRA_PROJECT_ID, projectId)
    flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
}

// ---------------------------------------------------------------------------------------------
// Task list widget
// ---------------------------------------------------------------------------------------------

class TaskListWidget : GlanceAppWidget() {
    override val stateDefinition = PreferencesGlanceStateDefinition
    override val sizeMode = SizeMode.Exact

    override suspend fun provideGlance(context: Context, id: GlanceId) {
        val repo = context.container.repository
        val initialTasks = context.container.db.tasks().openTasks()
        val initialProjects = context.container.db.projects().all()
        provideContent {
            val prefs = currentState<Preferences>()
            val mode = TaskListMode.fromKey(prefs[WidgetKeys.mode])
            val projectId = prefs[WidgetKeys.projectId] ?: 0L
            val customTitle = prefs[WidgetKeys.title]
            val all by remember { repo.observeOpenTasks() }.collectAsState(initialTasks)
            val projects by remember { repo.observeProjects() }.collectAsState(initialProjects)
            val tasks = TaskFilters.apply(mode, all, projectId)
            val projectNames = projects.associate { it.id to it.title }
            GlanceTheme {
                TaskListContent(
                    title = customTitle ?: defaultTitle(LocalContext.current, mode),
                    tasks = tasks,
                    projectNames = if (mode == TaskListMode.PROJECT) emptyMap() else projectNames,
                    quickAddProject = if (mode == TaskListMode.PROJECT) projectId else 0,
                )
            }
        }
    }

    companion object {
        fun defaultTitle(context: Context, mode: TaskListMode) = context.getString(
            when (mode) {
                TaskListMode.TODAY -> R.string.list_today
                TaskListMode.UPCOMING -> R.string.list_next_7_days
                TaskListMode.ALL -> R.string.list_all
                TaskListMode.FAVORITES -> R.string.list_favorites
                TaskListMode.NO_DATE -> R.string.list_no_date
                TaskListMode.PROJECT -> R.string.list_project
            }
        )
    }
}

@Composable
private fun TaskListContent(title: String, tasks: List<TaskEntity>, projectNames: Map<Long, String>, quickAddProject: Long) {
    val context = LocalContext.current
    Column(
        modifier = GlanceModifier.fillMaxSize()
            .background(GlanceTheme.colors.widgetBackground)
            .cornerRadius(24.dp)
            .padding(horizontal = 12.dp, vertical = 10.dp)
    ) {
        Row(modifier = GlanceModifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Text(
                text = title,
                style = TextStyle(color = GlanceTheme.colors.primary, fontWeight = FontWeight.Bold, fontSize = 16.sp),
                maxLines = 1,
                modifier = GlanceModifier.defaultWeight().clickable(actionStartActivity(Intent(context, MainActivity::class.java))),
            )
            Text(
                text = tasks.size.toString(),
                style = TextStyle(color = GlanceTheme.colors.onSurfaceVariant, fontSize = 13.sp),
                modifier = GlanceModifier.padding(end = 8.dp),
            )
            Box(
                modifier = GlanceModifier.size(32.dp).cornerRadius(16.dp)
                    .background(GlanceTheme.colors.primaryContainer)
                    .clickable(actionStartActivity(quickAddIntent(context, quickAddProject))),
                contentAlignment = Alignment.Center,
            ) {
                Image(
                    provider = ImageProvider(R.drawable.ic_add),
                    contentDescription = context.getString(R.string.new_task),
                    colorFilter = ColorFilter.tint(GlanceTheme.colors.onPrimaryContainer),
                    modifier = GlanceModifier.size(20.dp),
                )
            }
        }
        Spacer(GlanceModifier.height(6.dp))
        if (tasks.isEmpty()) {
            Box(modifier = GlanceModifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                Text(
                    text = context.getString(R.string.all_done),
                    style = TextStyle(color = GlanceTheme.colors.onSurfaceVariant, fontSize = 14.sp),
                )
            }
        } else {
            LazyColumn(modifier = GlanceModifier.fillMaxSize()) {
                items(tasks, itemId = { it.id }) { task ->
                    TaskRow(task, projectNames[task.projectId])
                }
            }
        }
    }
}

@Composable
private fun TaskRow(task: TaskEntity, projectName: String?) {
    val context = LocalContext.current
    val overdue = task.dueDate != null && task.dueDate < DateUtil.startOfDay()
    Row(
        modifier = GlanceModifier.fillMaxWidth().padding(vertical = 3.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        CheckBox(
            checked = false,
            onCheckedChange = actionRunCallback<ToggleDoneAction>(actionParametersOf(WidgetKeys.taskId to task.id)),
        )
        Column(
            modifier = GlanceModifier.defaultWeight()
                .clickable(actionStartActivity(openTaskIntent(context, task.id)))
        ) {
            val prefix = when {
                task.priority >= 4 -> "‼ "
                task.priority == 3 -> "! "
                else -> ""
            }
            Text(
                text = prefix + task.title,
                maxLines = 1,
                style = TextStyle(color = GlanceTheme.colors.onSurface, fontSize = 14.sp, fontWeight = FontWeight.Medium),
            )
            val meta = listOfNotNull(task.dueDate?.let { DateUtil.friendly(it) }, projectName).joinToString(" · ")
            if (meta.isNotEmpty()) {
                Text(
                    text = meta,
                    maxLines = 1,
                    style = TextStyle(
                        color = if (overdue) overdueColor else GlanceTheme.colors.onSurfaceVariant,
                        fontSize = 12.sp,
                    ),
                )
            }
        }
        if (task.isFavorite) {
            Spacer(GlanceModifier.width(4.dp))
            Text("★", style = TextStyle(color = GlanceTheme.colors.tertiary, fontSize = 13.sp))
        }
    }
}

class ToggleDoneAction : ActionCallback {
    override suspend fun onAction(context: Context, glanceId: GlanceId, parameters: ActionParameters) {
        val id = parameters[WidgetKeys.taskId] ?: return
        context.container.repository.setDone(id, true)
    }
}

class TaskListWidgetReceiver : GlanceAppWidgetReceiver() {
    override val glanceAppWidget: GlanceAppWidget = TaskListWidget()
}

// ---------------------------------------------------------------------------------------------
// Counter widget
// ---------------------------------------------------------------------------------------------

class CountWidget : GlanceAppWidget() {
    override suspend fun provideGlance(context: Context, id: GlanceId) {
        val repo = context.container.repository
        val initial = context.container.db.tasks().openTasks()
        provideContent {
            val all by remember { repo.observeOpenTasks() }.collectAsState(initial)
            val today = TaskFilters.dueToday(all).size
            val overdue = TaskFilters.overdue(all).size
            GlanceTheme { CountContent(today, overdue) }
        }
    }
}

@Composable
private fun CountContent(today: Int, overdue: Int) {
    val context = LocalContext.current
    Column(
        modifier = GlanceModifier.fillMaxSize()
            .background(GlanceTheme.colors.primaryContainer)
            .cornerRadius(24.dp)
            .padding(10.dp)
            .clickable(actionStartActivity(Intent(context, MainActivity::class.java))),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(
            text = (today + overdue).toString(),
            style = TextStyle(color = GlanceTheme.colors.onPrimaryContainer, fontSize = 34.sp, fontWeight = FontWeight.Bold),
        )
        Text(
            text = context.getString(R.string.widget_open_today),
            style = TextStyle(color = GlanceTheme.colors.onPrimaryContainer, fontSize = 12.sp),
            maxLines = 1,
        )
        if (overdue > 0) {
            Text(
                text = context.getString(R.string.widget_overdue_count, overdue),
                style = TextStyle(color = overdueColor, fontSize = 12.sp, fontWeight = FontWeight.Medium),
                maxLines = 1,
            )
        }
    }
}

class CountWidgetReceiver : GlanceAppWidgetReceiver() {
    override val glanceAppWidget: GlanceAppWidget = CountWidget()
}

// ---------------------------------------------------------------------------------------------
// Quick add widget
// ---------------------------------------------------------------------------------------------

class QuickAddWidget : GlanceAppWidget() {
    override suspend fun provideGlance(context: Context, id: GlanceId) {
        provideContent {
            GlanceTheme {
                Row(
                    modifier = GlanceModifier.fillMaxSize()
                        .background(GlanceTheme.colors.primary)
                        .cornerRadius(28.dp)
                        .padding(horizontal = 14.dp)
                        .clickable(actionStartActivity(quickAddIntent(context))),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalAlignment = Alignment.CenterHorizontally,
                ) {
                    Image(
                        provider = ImageProvider(R.drawable.ic_add),
                        contentDescription = null,
                        colorFilter = ColorFilter.tint(GlanceTheme.colors.onPrimary),
                        modifier = GlanceModifier.size(24.dp),
                    )
                    Spacer(GlanceModifier.width(8.dp))
                    Text(
                        text = context.getString(R.string.new_task),
                        maxLines = 1,
                        style = TextStyle(color = GlanceTheme.colors.onPrimary, fontSize = 15.sp, fontWeight = FontWeight.Medium),
                    )
                }
            }
        }
    }
}

class QuickAddWidgetReceiver : GlanceAppWidgetReceiver() {
    override val glanceAppWidget: GlanceAppWidget = QuickAddWidget()
}

suspend fun glanceIdFor(context: Context, appWidgetId: Int): GlanceId =
    GlanceAppWidgetManager(context).getGlanceIdBy(appWidgetId)
