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
import io.github.marvinramm.taskunja.update.Updater
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private val vm: MainViewModel by viewModels()

    /** Task id requested by a notification / widget / shortcut; consumed by the nav host. */
    private val pendingTask = mutableLongStateOf(0L)
    private val pendingScreen = androidx.compose.runtime.mutableStateOf<String?>(null)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        if (savedInstanceState == null) handleIntent(intent)
        // Once per app start, a little later so it never slows down the first screen.
        container.appScope.launch {
            delay(8_000)
            Updater.checkAfterStart(applicationContext)
        }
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
    }

    override fun onResume() {
        super.onResume()
        if (container.apiProvider.isLoggedIn()) vm.sync(silent = true)
    }

    private fun handleIntent(intent: Intent?) {
        intent ?: return
        if (intent.action == Updater.ACTION_INSTALL) {
            vm.installUpdate()
            return
        }
        val id = intent.getLongExtra(Notifications.EXTRA_TASK_ID, 0L).takeIf { it != 0L }
            ?: intent.data?.takeIf { it.scheme == "taskunja" && it.host == "task" }?.lastPathSegment?.toLongOrNull()
        if (id != null && id != 0L) pendingTask.longValue = id
        intent.getStringExtra(EXTRA_SCREEN)?.let { pendingScreen.value = it }
    }

    companion object {
        const val EXTRA_SCREEN = "io.github.marvinramm.taskunja.SCREEN"
    }
}
