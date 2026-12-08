package io.github.marvinramm.taskunja

import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import io.github.marvinramm.taskunja.notify.Notifications
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.TaskunjaNavHost
import io.github.marvinramm.taskunja.ui.theme.TaskunjaTheme
import io.github.marvinramm.taskunja.update.UpdateManager

class MainActivity : ComponentActivity() {
    private val vm: MainViewModel by viewModels()

    /** Task id requested by a notification / widget / shortcut; consumed by the nav host. */
    private val pendingTask = mutableLongStateOf(0L)
    private val pendingScreen = androidx.compose.runtime.mutableStateOf<String?>(null)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        handleIntent(intent)
        if (savedInstanceState == null) handleUpdateIntent(intent)
        setContent {
            val settings by vm.settings.collectAsStateWithLifecycle()
            TaskunjaTheme(settings) {
                TaskunjaNavHost(
                    vm = vm,
                    pendingTaskId = pendingTask.longValue,
                    onPendingTaskConsumed = { pendingTask.longValue = 0L },
                    pendingScreen = pendingScreen.value,
                    onPendingScreenConsumed = { pendingScreen.value = null },
                )
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleIntent(intent)
        handleUpdateIntent(intent)
    }

    /** The update notification was tapped: download and install the new version. */
    private fun handleUpdateIntent(intent: Intent?) {
        if (intent?.action == UpdateManager.ACTION_INSTALL_UPDATE) container.updates.install()
    }

    override fun onResume() {
        super.onResume()
        container.updates.checkAfterOpen()
        if (container.apiProvider.isLoggedIn()) vm.sync(silent = true)
    }

    private fun handleIntent(intent: Intent?) {
        intent ?: return
        val id = intent.getLongExtra(Notifications.EXTRA_TASK_ID, 0L).takeIf { it != 0L }
            ?: intent.data?.takeIf { it.scheme == "taskunja" && it.host == "task" }?.lastPathSegment?.toLongOrNull()
        if (id != null && id != 0L) pendingTask.longValue = id
        intent.getStringExtra(EXTRA_SCREEN)?.let { pendingScreen.value = it }
    }

    companion object {
        const val EXTRA_SCREEN = "io.github.marvinramm.taskunja.SCREEN"
    }
}
