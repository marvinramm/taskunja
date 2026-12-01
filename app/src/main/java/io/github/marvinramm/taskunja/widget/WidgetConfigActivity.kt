package io.github.marvinramm.taskunja.widget

import android.appwidget.AppWidgetManager
import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.outlined.AllInbox
import androidx.compose.material.icons.outlined.CalendarMonth
import androidx.compose.material.icons.outlined.EventBusy
import androidx.compose.material.icons.outlined.Star
import androidx.compose.material.icons.outlined.Today
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.ListItemDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.glance.appwidget.state.getAppWidgetState
import androidx.glance.appwidget.state.updateAppWidgetState
import androidx.glance.state.PreferencesGlanceStateDefinition
import androidx.lifecycle.lifecycleScope
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.ListSort
import io.github.marvinramm.taskunja.data.TaskListMode
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.ui.screens.projectTree
import io.github.marvinramm.taskunja.ui.theme.TaskunjaTheme
import kotlinx.coroutines.launch

/** Configures a task list widget: which list, which tasks and how they look. */
class WidgetConfigActivity : ComponentActivity() {

    private val config = mutableStateOf(WidgetConfig())

    @OptIn(ExperimentalMaterial3Api::class, ExperimentalLayoutApi::class)
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val appWidgetId = intent?.extras?.getInt(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
            ?: AppWidgetManager.INVALID_APPWIDGET_ID
        setResult(RESULT_CANCELED, Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, appWidgetId))
        if (appWidgetId == AppWidgetManager.INVALID_APPWIDGET_ID) { finish(); return }

        // Reconfiguring an existing widget: start from its current settings.
        lifecycleScope.launch {
            runCatching {
                val prefs = getAppWidgetState(this@WidgetConfigActivity, PreferencesGlanceStateDefinition, glanceIdFor(this@WidgetConfigActivity, appWidgetId))
                if (prefs.asMap().isNotEmpty()) config.value = WidgetConfig.from(prefs)
            }
        }

        val c = container
        setContent {
            val settings by c.settings.settings.collectAsState(initial = AppSettings())
            val projects by c.repository.observeProjects().collectAsState(initial = emptyList())
            val labels by c.repository.observeLabels().collectAsState(initial = emptyList())
            var cfg by config
            val list = cfg.list

            fun select(mode: TaskListMode, projectId: Long = 0, labelId: Long = 0) {
                val modeChanged = mode != list.mode
                cfg = cfg.copy(
                    list = list.copy(
                        mode = mode, projectId = projectId, labelId = labelId,
                        includeNoDate = if (modeChanged) io.github.marvinramm.taskunja.data.ListOptions.defaultIncludeNoDate(mode) else list.includeNoDate,
                    )
                )
            }

            TaskunjaTheme(settings) {
                Scaffold(
                    topBar = { TopAppBar(title = { Text(stringResource(R.string.widget_settings)) }) },
                    floatingActionButton = {
                        ExtendedFloatingActionButton(
                            onClick = { save(appWidgetId, cfg) },
                            icon = { Icon(Icons.Filled.Check, null) },
                            text = { Text(stringResource(R.string.save)) },
                        )
                    },
                ) { padding ->
                    LazyColumn(Modifier.padding(padding).fillMaxSize(), contentPadding = PaddingValues(bottom = 96.dp)) {
                        // ---- Which list ----
                        item { SectionHeader(stringResource(R.string.widget_list)) }
                        val modes = listOf(
                            Triple(TaskListMode.TODAY, R.string.list_today, Icons.Outlined.Today),
                            Triple(TaskListMode.UPCOMING, R.string.list_next_7_days, Icons.Outlined.CalendarMonth),
                            Triple(TaskListMode.ALL, R.string.list_all, Icons.Outlined.AllInbox),
                            Triple(TaskListMode.FAVORITES, R.string.list_favorites, Icons.Outlined.Star),
                            Triple(TaskListMode.NO_DATE, R.string.list_no_date, Icons.Outlined.EventBusy),
                        )
                        items(modes) { (mode, label, icon) ->
                            Choice(stringResource(label), selected = list.mode == mode, icon = icon) { select(mode) }
                        }
                        if (projects.any { it.id > 0 }) {
                            item { SectionHeader(stringResource(R.string.tab_projects)) }
                            items(projectTree(projects)) { (p, depth) ->
                                Choice(
                                    "  ".repeat(depth) + p.title,
                                    selected = list.mode == TaskListMode.PROJECT && list.projectId == p.id,
                                    leading = { ColorDot(p.hexColor, 14) },
                                ) { select(TaskListMode.PROJECT, projectId = p.id) }
                            }
                        }
                        if (labels.isNotEmpty()) {
                            item { SectionHeader(stringResource(R.string.labels)) }
                            items(labels) { l ->
                                Choice(
                                    l.title,
                                    selected = list.mode == TaskListMode.LABEL && list.labelId == l.id,
                                    leading = { ColorDot(l.hexColor, 14) },
                                ) { select(TaskListMode.LABEL, labelId = l.id) }
                            }
                        }

                        // ---- Which tasks ----
                        item {
                            SectionHeader(stringResource(R.string.widget_tasks))
                            if (list.mode != TaskListMode.NO_DATE) {
                                SwitchItem(
                                    stringResource(R.string.widget_include_no_date),
                                    stringResource(R.string.widget_include_no_date_desc),
                                    list.includeNoDate,
                                ) { cfg = cfg.copy(list = list.copy(includeNoDate = it)) }
                            }
                            Text(
                                stringResource(R.string.widget_min_priority),
                                style = MaterialTheme.typography.bodyLarge,
                                modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
                            )
                            FlowRow(Modifier.padding(horizontal = 16.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                listOf(
                                    0 to R.string.widget_priority_all,
                                    2 to R.string.widget_priority_medium_up,
                                    3 to R.string.widget_priority_high_up,
                                    4 to R.string.widget_priority_urgent_up,
                                ).forEach { (p, label) ->
                                    FilterChip(
                                        selected = list.minPriority == p,
                                        onClick = { cfg = cfg.copy(list = list.copy(minPriority = p)) },
                                        label = { Text(stringResource(label)) },
                                    )
                                }
                            }
                            Text(
                                stringResource(R.string.sort),
                                style = MaterialTheme.typography.bodyLarge,
                                modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
                            )
                            SingleChoiceSegmentedButtonRow(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
                                val sorts = listOf(ListSort.DUE to R.string.sort_due, ListSort.PRIORITY to R.string.sort_priority, ListSort.TITLE to R.string.sort_title)
                                sorts.forEachIndexed { i, (s, label) ->
                                    SegmentedButton(
                                        selected = list.sort == s,
                                        onClick = { cfg = cfg.copy(list = list.copy(sort = s)) },
                                        shape = SegmentedButtonDefaults.itemShape(i, sorts.size),
                                    ) { Text(stringResource(label)) }
                                }
                            }
                        }

                        // ---- Look ----
                        item {
                            SectionHeader(stringResource(R.string.widget_appearance))
                            OutlinedTextField(
                                value = cfg.title.orEmpty(),
                                onValueChange = { cfg = cfg.copy(title = it) },
                                label = { Text(stringResource(R.string.widget_custom_title)) },
                                singleLine = true,
                                modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 4.dp),
                            )
                            SwitchItem(stringResource(R.string.widget_show_date), null, cfg.showDate) { cfg = cfg.copy(showDate = it) }
                            SwitchItem(stringResource(R.string.widget_show_project), null, cfg.showProject) { cfg = cfg.copy(showProject = it) }
                            SwitchItem(stringResource(R.string.widget_show_labels), null, cfg.showLabels) { cfg = cfg.copy(showLabels = it) }
                            SwitchItem(stringResource(R.string.widget_compact), stringResource(R.string.widget_compact_desc), cfg.compact) { cfg = cfg.copy(compact = it) }
                            Text(
                                stringResource(R.string.widget_opacity),
                                style = MaterialTheme.typography.bodyLarge,
                                modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
                            )
                            SingleChoiceSegmentedButtonRow(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
                                val values = listOf(100, 85, 60, 30, 0)
                                values.forEachIndexed { i, v ->
                                    SegmentedButton(
                                        selected = cfg.opacity == v,
                                        onClick = { cfg = cfg.copy(opacity = v) },
                                        shape = SegmentedButtonDefaults.itemShape(i, values.size),
                                    ) { Text("$v %") }
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    @Composable
    private fun Choice(
        title: String,
        selected: Boolean,
        icon: ImageVector? = null,
        leading: (@Composable () -> Unit)? = null,
        onClick: () -> Unit,
    ) {
        ListItem(
            headlineContent = { Text(title) },
            leadingContent = {
                Row {
                    if (icon != null) Icon(icon, null) else leading?.invoke()
                }
            },
            trailingContent = { RadioButton(selected = selected, onClick = onClick) },
            colors = ListItemDefaults.colors(),
            modifier = Modifier.clickable(onClick = onClick),
        )
    }

    @Composable
    private fun SwitchItem(title: String, subtitle: String?, checked: Boolean, onChange: (Boolean) -> Unit) {
        ListItem(
            headlineContent = { Text(title) },
            supportingContent = if (subtitle != null) {
                { Text(subtitle) }
            } else null,
            trailingContent = { Switch(checked = checked, onCheckedChange = onChange) },
            modifier = Modifier.clickable { onChange(!checked) },
        )
    }

    private fun save(appWidgetId: Int, cfg: WidgetConfig) {
        lifecycleScope.launch {
            val glanceId = glanceIdFor(this@WidgetConfigActivity, appWidgetId)
            updateAppWidgetState(this@WidgetConfigActivity, PreferencesGlanceStateDefinition, glanceId) { prefs ->
                prefs.toMutablePreferences().apply { cfg.writeTo(this) }
            }
            TaskListWidget().update(this@WidgetConfigActivity, glanceId)
            setResult(RESULT_OK, Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, appWidgetId))
            finish()
        }
    }
}
