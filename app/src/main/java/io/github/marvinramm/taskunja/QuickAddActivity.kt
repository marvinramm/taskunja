package io.github.marvinramm.taskunja

import android.content.Intent
import android.os.Bundle
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.data.remote.userMessage
import io.github.marvinramm.taskunja.ui.components.QuickAddContent
import io.github.marvinramm.taskunja.ui.theme.TaskunjaTheme
import kotlinx.coroutines.launch

/**
 * Floating quick add sheet. Started from widgets, the quick settings tile, app shortcuts
 * and the Android share menu (text shared from other apps becomes the task title).
 */
class QuickAddActivity : ComponentActivity() {

    @OptIn(ExperimentalMaterial3Api::class)
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val c = container
        if (!c.apiProvider.isLoggedIn()) {
            Toast.makeText(this, R.string.please_login_first, Toast.LENGTH_LONG).show()
            startActivity(Intent(this, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            finish()
            return
        }
        val shared = sharedText(intent)
        val projectId = intent.getLongExtra(EXTRA_PROJECT_ID, 0L)

        setContent {
            val settings by c.settings.settings.collectAsState(initial = AppSettings())
            val projects by c.repository.observeProjects().collectAsState(initial = emptyList())
            TaskunjaTheme(settings) {
                ModalBottomSheet(
                    onDismissRequest = { finish() },
                    sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true),
                ) {
                    Column {
                        Text(
                            stringResource(R.string.new_task),
                            style = MaterialTheme.typography.titleMedium,
                            modifier = Modifier.padding(start = 20.dp, bottom = 8.dp),
                        )
                        QuickAddContent(
                            initialText = shared,
                            initialProjectId = projectId.takeIf { it > 0 } ?: settings.defaultProjectId,
                            projects = projects,
                            defaultHour = settings.defaultHour,
                            keepOpen = false,
                            onSubmit = { text, pid -> submit(text, pid) },
                        )
                    }
                }
            }
        }
    }

    private fun submit(text: String, projectId: Long) {
        // Saved in the app scope so closing the sheet immediately does not cancel the insert.
        val app = applicationContext
        container.appScope.launch {
            val result = runCatching { app.container.repository.quickAdd(text, projectId) }
            withContext(Dispatchers.Main) {
                result.onSuccess { Toast.makeText(applicationContext, R.string.task_created, Toast.LENGTH_SHORT).show() }
                    .onFailure { Toast.makeText(applicationContext, it.userMessage(), Toast.LENGTH_LONG).show() }
            }
        }
        finish()
    }

    private fun sharedText(intent: Intent?): String {
        if (intent?.action != Intent.ACTION_SEND) return ""
        val subject = intent.getStringExtra(Intent.EXTRA_SUBJECT).orEmpty()
        val text = intent.getStringExtra(Intent.EXTRA_TEXT).orEmpty()
        return listOf(subject, text).filter { it.isNotBlank() }.distinct().joinToString(" – ").take(500)
    }

    companion object {
        const val EXTRA_PROJECT_ID = "io.github.marvinramm.taskunja.PROJECT_ID"
    }
}
