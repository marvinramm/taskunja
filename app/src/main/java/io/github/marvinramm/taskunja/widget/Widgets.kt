package io.github.marvinramm.taskunja.widget

import android.content.Context
import android.content.Intent
import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.Shader
import android.net.Uri
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.longPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.glance.ColorFilter
import androidx.glance.GlanceId
import androidx.glance.GlanceModifier
import androidx.glance.GlanceTheme
import androidx.glance.Image
import androidx.glance.ImageProvider
import androidx.glance.LocalContext
import androidx.glance.LocalSize
import androidx.glance.action.ActionParameters
import androidx.glance.action.actionParametersOf
import androidx.glance.action.clickable
import androidx.glance.appwidget.CheckBox
import androidx.glance.appwidget.CheckboxDefaults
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
import io.github.marvinramm.taskunja.data.ListOptions
import io.github.marvinramm.taskunja.data.ListSort
import io.github.marvinramm.taskunja.data.TaskFilters
import io.github.marvinramm.taskunja.data.TaskListMode
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.notify.Notifications
import io.github.marvinramm.taskunja.util.DateUtil

object WidgetKeys {
    val mode = stringPreferencesKey("mode")
    val projectId = longPreferencesKey("project_id")
    val labelId = longPreferencesKey("label_id")
    val title = stringPreferencesKey("title")
    val includeNoDate = booleanPreferencesKey("include_no_date")
    val sort = stringPreferencesKey("sort")
    val minPriority = intPreferencesKey("min_priority")
    val showProject = booleanPreferencesKey("show_project")
    val showDate = booleanPreferencesKey("show_date")
    val showLabels = booleanPreferencesKey("show_labels")
    val compact = booleanPreferencesKey("compact")
    val opacity = intPreferencesKey("opacity")
    val projectIds = stringPreferencesKey("project_ids")
    val style = stringPreferencesKey("style")
    val textSize = stringPreferencesKey("text_size")
    val showHeader = booleanPreferencesKey("show_header")
    val showPriority = booleanPreferencesKey("show_priority")
    val taskId = ActionParameters.Key<Long>("task_id")
}

/** Color schemes of the task list widget. */
enum class WidgetStyle(val key: String) {
    SYSTEM("system"), TINTED("tinted"), CONTRAST("contrast"), LIGHT("light"), BLACK("black"), GRADIENT("gradient");

    companion object {
        fun fromKey(key: String?) = entries.firstOrNull { it.key == key } ?: SYSTEM
    }
}

enum class WidgetTextSize(val key: String, val scale: Float) {
    SMALL("small", 0.88f), NORMAL("normal", 1f), LARGE("large", 1.15f);

    companion object {
        fun fromKey(key: String?) = entries.firstOrNull { it.key == key } ?: NORMAL
    }
}

/** All settings of one task list widget. */
data class WidgetConfig(
    val list: ListOptions = ListOptions(),
    val title: String? = null,
    val showProject: Boolean = true,
    val showDate: Boolean = true,
    val showLabels: Boolean = false,
    val compact: Boolean = false,
    /** Background opacity in percent. */
    val opacity: Int = 100,
    val style: WidgetStyle = WidgetStyle.SYSTEM,
    val textSize: WidgetTextSize = WidgetTextSize.NORMAL,
    val showHeader: Boolean = true,
    /** "!" / "‼" in front of high / urgent tasks. */
    val showPriority: Boolean = true,
) {
    companion object {
        fun from(p: Preferences): WidgetConfig {
            val mode = TaskListMode.fromKey(p[WidgetKeys.mode])
            return WidgetConfig(
                list = ListOptions(
                    mode = mode,
                    projectId = p[WidgetKeys.projectId] ?: 0,
                    labelId = p[WidgetKeys.labelId] ?: 0,
                    includeNoDate = p[WidgetKeys.includeNoDate] ?: ListOptions.defaultIncludeNoDate(mode),
                    sort = ListSort.fromKey(p[WidgetKeys.sort]),
                    minPriority = p[WidgetKeys.minPriority] ?: 0,
                    projectIds = p[WidgetKeys.projectIds].orEmpty().split(',').mapNotNull { it.trim().toLongOrNull() }.toSet(),
                ),
                title = p[WidgetKeys.title],
                showProject = p[WidgetKeys.showProject] ?: true,
                showDate = p[WidgetKeys.showDate] ?: true,
                showLabels = p[WidgetKeys.showLabels] ?: false,
                compact = p[WidgetKeys.compact] ?: false,
                opacity = p[WidgetKeys.opacity] ?: 100,
                style = WidgetStyle.fromKey(p[WidgetKeys.style]),
                textSize = WidgetTextSize.fromKey(p[WidgetKeys.textSize]),
                showHeader = p[WidgetKeys.showHeader] ?: true,
                showPriority = p[WidgetKeys.showPriority] ?: true,
            )
        }
    }

    fun writeTo(p: androidx.datastore.preferences.core.MutablePreferences) {
        p[WidgetKeys.mode] = list.mode.key
        p[WidgetKeys.projectId] = list.projectId
        p[WidgetKeys.labelId] = list.labelId
        p[WidgetKeys.includeNoDate] = list.includeNoDate
        p[WidgetKeys.sort] = list.sort.key
        p[WidgetKeys.minPriority] = list.minPriority
        p[WidgetKeys.showProject] = showProject
        p[WidgetKeys.showDate] = showDate
        p[WidgetKeys.showLabels] = showLabels
        p[WidgetKeys.compact] = compact
        p[WidgetKeys.opacity] = opacity
        p[WidgetKeys.projectIds] = list.projectIds.joinToString(",")
        p[WidgetKeys.style] = style.key
        p[WidgetKeys.textSize] = textSize.key
        p[WidgetKeys.showHeader] = showHeader
        p[WidgetKeys.showPriority] = showPriority
        if (title.isNullOrBlank()) p.remove(WidgetKeys.title) else p[WidgetKeys.title] = title
    }
}

object WidgetUpdater {
    suspend fun updateAll(context: Context) {
        TaskListWidget().updateAll(context)
        CountWidget().updateAll(context)
    }
}

private val overdueColor = ColorProvider(Color(0xFFE53935))

/** Widgets follow the app setting: wallpaper colors (Material You) or the Taskunja colors. */
@Composable
private fun TaskunjaGlanceTheme(dynamic: Boolean, content: @Composable () -> Unit) {
    if (dynamic) {
        GlanceTheme(content = content)
    } else {
        GlanceTheme(
            colors = androidx.glance.material3.ColorProviders(
                light = io.github.marvinramm.taskunja.ui.theme.TaskunjaLightColors,
                dark = io.github.marvinramm.taskunja.ui.theme.TaskunjaDarkColors,
            ),
            content = content,
        )
    }
}

/** Same color with reduced alpha, resolved separately for light and dark mode. */
private fun ColorProvider.withAlpha(context: Context, percent: Int): ColorProvider {
    if (percent >= 100) return this
    fun resolve(night: Boolean): Color {
        val cfg = Configuration(context.resources.configuration).apply {
            uiMode = (uiMode and Configuration.UI_MODE_NIGHT_MASK.inv()) or
                (if (night) Configuration.UI_MODE_NIGHT_YES else Configuration.UI_MODE_NIGHT_NO)
        }
        return getColor(context.createConfigurationContext(cfg)).copy(alpha = percent / 100f)
    }
    return androidx.glance.color.ColorProvider(day = resolve(false), night = resolve(true))
}

/** Resolved colors of one widget design. */
private class WidgetColors(
    val background: ColorProvider?,
    val backgroundImage: ImageProvider?,
    val title: ColorProvider,
    val text: ColorProvider,
    val muted: ColorProvider,
    val buttonBackground: ColorProvider,
    val buttonIcon: ColorProvider,
    val check: ColorProvider,
    val star: ColorProvider,
    val overdue: ColorProvider,
)

@Composable
private fun widgetColors(context: Context, style: WidgetStyle, opacity: Int): WidgetColors {
    val c = GlanceTheme.colors
    fun fixed(argb: Long) = ColorProvider(Color(argb))
    return when (style) {
        WidgetStyle.SYSTEM -> WidgetColors(
            c.widgetBackground.withAlpha(context, opacity), null, c.primary, c.onSurface, c.onSurfaceVariant,
            c.primaryContainer, c.onPrimaryContainer, c.primary, c.tertiary, overdueColor,
        )
        WidgetStyle.TINTED -> WidgetColors(
            c.primaryContainer.withAlpha(context, opacity), null, c.onPrimaryContainer, c.onPrimaryContainer, c.onPrimaryContainer,
            c.primary, c.onPrimary, c.primary, c.tertiary, overdueColor,
        )
        WidgetStyle.CONTRAST -> WidgetColors(
            c.inverseSurface.withAlpha(context, opacity), null, c.inversePrimary, c.inverseOnSurface, c.inverseOnSurface,
            c.inversePrimary, c.inverseSurface, c.inversePrimary, c.inversePrimary, fixed(0xFFFF8A80),
        )
        WidgetStyle.LIGHT -> WidgetColors(
            fixed(0xFFFFFFFF).withAlpha(context, opacity), null, fixed(0xFF4F46E5), fixed(0xFF1B1B21), fixed(0xFF5F5E6B),
            fixed(0xFFE2E0FF), fixed(0xFF2A1FA8), fixed(0xFF4F46E5), fixed(0xFFFFB300), overdueColor,
        )
        WidgetStyle.BLACK -> WidgetColors(
            fixed(0xFF000000).withAlpha(context, opacity), null, fixed(0xFFB4B0FF), fixed(0xFFFFFFFF), fixed(0xFFB8B6C4),
            fixed(0xFF2B2A33), fixed(0xFFFFFFFF), fixed(0xFFB4B0FF), fixed(0xFFFFC94D), fixed(0xFFFF8A80),
        )
        WidgetStyle.GRADIENT -> WidgetColors(
            null,
            // Fully opaque: the drawable (rounded on every Android version); otherwise a translucent bitmap.
            if (opacity >= 100) ImageProvider(R.drawable.widget_bg_gradient) else ImageProvider(remember(opacity) { gradientBitmap(opacity) }),
            fixed(0xFFFFFFFF), fixed(0xFFFFFFFF), fixed(0xE6FFFFFF),
            fixed(0x40FFFFFF), fixed(0xFFFFFFFF), fixed(0xFFFFFFFF), fixed(0xFFFFE082), fixed(0xFFFFD0D0),
        )
    }
}

/** Same colors as widget_bg_gradient.xml (top left to bottom right), with [opacity] percent alpha. */
private fun gradientBitmap(opacity: Int): Bitmap {
    val size = 256
    val alpha = (opacity.coerceIn(0, 100) * 255 / 100) shl 24
    val colors = intArrayOf(0x4F46E5, 0x7C3AED, 0xC026D3).map { alpha or it }.toIntArray()
    val paint = Paint().apply {
        shader = LinearGradient(0f, 0f, size.toFloat(), size.toFloat(), colors, null, Shader.TileMode.CLAMP)
    }
    return Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888).also {
        Canvas(it).drawRect(0f, 0f, size.toFloat(), size.toFloat(), paint)
    }
}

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
        val initialLabels = context.container.db.labels().all()
        val initialSettings = context.container.settings.snapshot()
        provideContent {
            val appSettings by remember { context.container.settings.settings }.collectAsState(initialSettings)
            val cfg = WidgetConfig.from(currentState<Preferences>())
            val all by remember { repo.observeOpenTasks() }.collectAsState(initialTasks)
            val projects by remember { repo.observeProjects() }.collectAsState(initialProjects)
            val labels by remember { repo.observeLabels() }.collectAsState(initialLabels)
            val tasks = TaskFilters.apply(cfg.list, all)
            val ctx = LocalContext.current
            val title = cfg.title?.takeIf { it.isNotBlank() } ?: when (cfg.list.mode) {
                TaskListMode.PROJECT -> cfg.list.selectedProjects().mapNotNull { id -> projects.firstOrNull { it.id == id }?.title }
                    .takeIf { it.isNotEmpty() }?.joinToString(", ")
                TaskListMode.LABEL -> labels.firstOrNull { it.id == cfg.list.labelId }?.title
                else -> null
            } ?: defaultTitle(ctx, cfg.list.mode)
            TaskunjaGlanceTheme(appSettings.dynamicColor) {
                TaskListContent(
                    title = title,
                    tasks = tasks,
                    cfg = cfg,
                    projectNames = if (cfg.showProject && (cfg.list.mode != TaskListMode.PROJECT || cfg.list.projectIds.size > 1)) projects.associate { it.id to it.title } else emptyMap(),
                    quickAddProject = if (cfg.list.mode == TaskListMode.PROJECT) cfg.list.projectId else 0,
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
                TaskListMode.LABEL -> R.string.labels
            }
        )
    }
}

@Composable
private fun TaskListContent(
    title: String,
    tasks: List<TaskEntity>,
    cfg: WidgetConfig,
    projectNames: Map<Long, String>,
    quickAddProject: Long,
) {
    val context = LocalContext.current
    val colors = widgetColors(context, cfg.style, cfg.opacity)
    val scale = cfg.textSize.scale
    val base = when {
        colors.backgroundImage != null -> GlanceModifier.fillMaxSize().background(colors.backgroundImage)
        colors.background != null -> GlanceModifier.fillMaxSize().background(colors.background)
        else -> GlanceModifier.fillMaxSize()
    }
    Column(
        modifier = base
            .cornerRadius(24.dp)
            .padding(horizontal = 12.dp, vertical = 10.dp)
    ) {
        if (cfg.showHeader) {
            Row(modifier = GlanceModifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    text = title,
                    style = TextStyle(color = colors.title, fontWeight = FontWeight.Bold, fontSize = (16 * scale).sp),
                    maxLines = 1,
                    modifier = GlanceModifier.defaultWeight().clickable(actionStartActivity(Intent(context, MainActivity::class.java))),
                )
                Text(
                    text = tasks.size.toString(),
                    style = TextStyle(color = colors.muted, fontSize = (13 * scale).sp),
                    modifier = GlanceModifier.padding(end = 8.dp),
                )
                Box(
                    modifier = GlanceModifier.size(32.dp).cornerRadius(16.dp)
                        .background(colors.buttonBackground)
                        .clickable(actionStartActivity(quickAddIntent(context, quickAddProject))),
                    contentAlignment = Alignment.Center,
                ) {
                    Image(
                        provider = ImageProvider(R.drawable.ic_add),
                        contentDescription = context.getString(R.string.new_task),
                        colorFilter = ColorFilter.tint(colors.buttonIcon),
                        modifier = GlanceModifier.size(20.dp),
                    )
                }
            }
            Spacer(GlanceModifier.height(if (cfg.compact) 2.dp else 6.dp))
        }
        if (tasks.isEmpty()) {
            Box(modifier = GlanceModifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                Text(
                    text = context.getString(R.string.all_done),
                    style = TextStyle(color = colors.muted, fontSize = (14 * scale).sp),
                )
            }
        } else {
            LazyColumn(modifier = GlanceModifier.fillMaxSize()) {
                items(tasks, itemId = { it.id }) { task ->
                    TaskRow(task, projectNames[task.projectId], cfg, colors)
                }
            }
        }
    }
}

@Composable
private fun TaskRow(task: TaskEntity, projectName: String?, cfg: WidgetConfig, colors: WidgetColors) {
    val context = LocalContext.current
    val scale = cfg.textSize.scale
    val overdue = task.dueDate != null && task.dueDate < DateUtil.startOfDay()
    Row(
        modifier = GlanceModifier.fillMaxWidth().padding(vertical = if (cfg.compact) 0.dp else 3.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        CheckBox(
            checked = false,
            onCheckedChange = actionRunCallback<ToggleDoneAction>(actionParametersOf(WidgetKeys.taskId to task.id)),
            colors = CheckboxDefaults.colors(checkedColor = colors.check, uncheckedColor = colors.muted),
        )
        Column(
            modifier = GlanceModifier.defaultWeight()
                .clickable(actionStartActivity(openTaskIntent(context, task.id)))
        ) {
            val prefix = when {
                !cfg.showPriority -> ""
                task.priority >= 4 -> "‼ "
                task.priority == 3 -> "! "
                else -> ""
            }
            Text(
                text = prefix + task.title,
                maxLines = if (cfg.compact) 1 else 2,
                style = TextStyle(
                    color = colors.text,
                    fontSize = ((if (cfg.compact) 13 else 14) * scale).sp,
                    fontWeight = FontWeight.Medium,
                ),
            )
            val meta = listOfNotNull(
                task.dueDate?.takeIf { cfg.showDate }?.let { DateUtil.friendly(it) },
                projectName,
                task.labels.takeIf { cfg.showLabels && it.isNotEmpty() }?.joinToString(" ") { "#" + it.title },
            ).joinToString(" · ")
            if (meta.isNotEmpty() && !cfg.compact) {
                Text(
                    text = meta,
                    maxLines = 1,
                    style = TextStyle(
                        color = if (overdue && cfg.showDate) colors.overdue else colors.muted,
                        fontSize = (12 * scale).sp,
                    ),
                )
            }
        }
        if (cfg.compact && cfg.showDate && task.dueDate != null) {
            Spacer(GlanceModifier.width(8.dp))
            Text(
                text = DateUtil.friendly(task.dueDate),
                maxLines = 1,
                style = TextStyle(color = if (overdue) colors.overdue else colors.muted, fontSize = (11 * scale).sp),
            )
        }
        if (task.isFavorite) {
            Spacer(GlanceModifier.width(4.dp))
            Text("★", style = TextStyle(color = colors.star, fontSize = (13 * scale).sp))
        }
    }
}

class ToggleDoneAction : ActionCallback {
    override suspend fun onAction(context: Context, glanceId: GlanceId, parameters: ActionParameters) {
        val id = parameters[WidgetKeys.taskId] ?: return
        context.container.doneFeedback.taskDone()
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
    override val sizeMode = SizeMode.Exact

    override suspend fun provideGlance(context: Context, id: GlanceId) {
        val repo = context.container.repository
        val initial = context.container.db.tasks().openTasks()
        val initialSettings = context.container.settings.snapshot()
        provideContent {
            val appSettings by remember { context.container.settings.settings }.collectAsState(initialSettings)
            val all by remember { repo.observeOpenTasks() }.collectAsState(initial)
            val today = TaskFilters.dueToday(all).size
            val overdue = TaskFilters.overdue(all).size
            TaskunjaGlanceTheme(appSettings.dynamicColor) { CountContent(today, overdue) }
        }
    }
}

@Composable
private fun CountContent(today: Int, overdue: Int) {
    val context = LocalContext.current
    // Fit the text to the real widget height – a 1x1 cell is too small for number + two lines.
    val height = LocalSize.current.height
    val big = height >= 112.dp
    val small = height < 80.dp
    val numberSize = if (big) 34.sp else if (small) 24.sp else 28.sp
    val lineSize = if (big) 12.sp else 11.sp
    Column(
        modifier = GlanceModifier.fillMaxSize()
            .background(GlanceTheme.colors.primaryContainer)
            .cornerRadius(24.dp)
            .padding(if (big) 10.dp else 4.dp)
            .clickable(actionStartActivity(Intent(context, MainActivity::class.java))),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(
            text = (today + overdue).toString(),
            style = TextStyle(color = GlanceTheme.colors.onPrimaryContainer, fontSize = numberSize, fontWeight = FontWeight.Bold),
            maxLines = 1,
        )
        // Small widgets have room for one line only: the overdue count wins.
        if (!small || overdue == 0) {
            Text(
                text = context.getString(R.string.widget_open_today),
                style = TextStyle(color = GlanceTheme.colors.onPrimaryContainer, fontSize = lineSize),
                maxLines = 1,
            )
        }
        if (overdue > 0) {
            Text(
                text = context.getString(R.string.widget_overdue_count, overdue),
                style = TextStyle(color = overdueColor, fontSize = lineSize, fontWeight = FontWeight.Medium),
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
        val initialSettings = context.container.settings.snapshot()
        provideContent {
            val appSettings by remember { context.container.settings.settings }.collectAsState(initialSettings)
            TaskunjaGlanceTheme(appSettings.dynamicColor) {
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
