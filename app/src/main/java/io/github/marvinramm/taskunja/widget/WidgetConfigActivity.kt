package io.github.marvinramm.taskunja.widget

import android.appwidget.AppWidgetManager
import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.AllInbox
import androidx.compose.material.icons.outlined.CalendarMonth
import androidx.compose.material.icons.outlined.EventBusy
import androidx.compose.material.icons.outlined.Star
import androidx.compose.material.icons.outlined.Today
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.glance.appwidget.state.updateAppWidgetState
import androidx.glance.state.PreferencesGlanceStateDefinition
import androidx.lifecycle.lifecycleScope
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.TaskListMode
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.ui.components.ColorDot
import io.github.marvinramm.taskunja.ui.components.SectionHeader
import io.github.marvinramm.taskunja.ui.screens.projectTree
import io.github.marvinramm.taskunja.ui.theme.TaskunjaTheme
import kotlinx.coroutines.launch

/** Lets the user pick which list a task list widget shows. */
class WidgetConfigActivity : ComponentActivity() {

    @OptIn(ExperimentalMaterial3Api::class)
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val appWidgetId = intent?.extras?.getInt(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
            ?: AppWidgetManager.INVALID_APPWIDGET_ID
        setResult(RESULT_CANCELED, Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, appWidgetId))
        if (appWidgetId == AppWidgetManager.INVALID_APPWIDGET_ID) { finish(); return }

        val c = container
        setContent {
            val settings by c.settings.settings.collectAsState(initial = AppSettings())
            val projects by c.repository.observeProjects().collectAsState(initial = emptyList())
            TaskunjaTheme(settings) {
                Scaffold(topBar = { TopAppBar(title = { Text(stringResource(R.string.widget_choose_list)) }) }) { padding ->
                    LazyColumn(Modifier.padding(padding).fillMaxSize()) {
                        val modes = listOf(
                            Triple(TaskListMode.TODAY, R.string.list_today, Icons.Outlined.Today),
                            Triple(TaskListMode.UPCOMING, R.string.list_next_7_days, Icons.Outlined.CalendarMonth),
                            Triple(TaskListMode.ALL, R.string.list_all, Icons.Outlined.AllInbox),
                            Triple(TaskListMode.FAVORITES, R.string.list_favorites, Icons.Outlined.Star),
                            Triple(TaskListMode.NO_DATE, R.string.list_no_date, Icons.Outlined.EventBusy),
                        )
                        items(modes) { (mode, label, icon) ->
                            val title = stringResource(label)
                            Option(title, icon) { save(appWidgetId, mode, 0, title) }
                        }
                        item { SectionHeader(stringResource(R.string.tab_projects)) }
                        items(projectTree(projects)) { (p, depth) ->
                            ListItem(
                                headlineContent = { Text("  ".repeat(depth) + p.title) },
                                leadingContent = { ColorDot(p.hexColor, 14) },
                                modifier = Modifier.clickable { save(appWidgetId, TaskListMode.PROJECT, p.id, p.title) },
                            )
                        }
                    }
                }
            }
        }
    }

    @androidx.compose.runtime.Composable
    private fun Option(title: String, icon: ImageVector, onClick: () -> Unit) {
        ListItem(
            headlineContent = { Text(title) },
            leadingContent = { Icon(icon, null) },
            modifier = Modifier.clickable(onClick = onClick),
        )
    }

    private fun save(appWidgetId: Int, mode: TaskListMode, projectId: Long, title: String) {
        lifecycleScope.launch {
            val glanceId = glanceIdFor(this@WidgetConfigActivity, appWidgetId)
            updateAppWidgetState(this@WidgetConfigActivity, PreferencesGlanceStateDefinition, glanceId) { prefs ->
                prefs.toMutablePreferences().apply {
                    this[WidgetKeys.mode] = mode.key
                    this[WidgetKeys.projectId] = projectId
                    this[WidgetKeys.title] = title
                }
            }
            TaskListWidget().update(this@WidgetConfigActivity, glanceId)
            setResult(RESULT_OK, Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, appWidgetId))
            finish()
        }
    }
}
