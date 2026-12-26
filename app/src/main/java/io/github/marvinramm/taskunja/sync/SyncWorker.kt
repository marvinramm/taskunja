package io.github.marvinramm.taskunja.sync

import android.content.Context
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.SyncRejectedException
import java.io.IOException
import java.util.concurrent.TimeUnit

class SyncWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
    override suspend fun doWork(): Result {
        val result = applicationContext.container.syncManager.sync()
        val error = result.exceptionOrNull() ?: return Result.success()
        if (error is SyncRejectedException) return Result.success() // tried again with the next sync
        return if (error is IOException && runAttemptCount < 5) Result.retry() else Result.failure()
    }
}

object SyncScheduler {
    private const val PERIODIC = "taskunja-sync-periodic"
    private const val NOW = "taskunja-sync-now"

    private val constraints = Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()

    /** WorkManager may be unavailable (e.g. in tests or during early process start); syncing then waits for the next trigger. */
    private inline fun withWorkManager(context: Context, block: (WorkManager) -> Unit) {
        val wm = try {
            WorkManager.getInstance(context)
        } catch (e: IllegalStateException) {
            return
        }
        block(wm)
    }

    /** Pushes local changes soon; queued behind a running sync so no change is lost. */
    fun requestSync(context: Context) {
        val request = OneTimeWorkRequestBuilder<SyncWorker>()
            .setConstraints(constraints)
            .setInitialDelay(1, TimeUnit.SECONDS)
            .build()
        withWorkManager(context) { it.enqueueUniqueWork(NOW, ExistingWorkPolicy.APPEND_OR_REPLACE, request) }
    }

    fun schedulePeriodic(context: Context, minutes: Int) {
        val request = PeriodicWorkRequestBuilder<SyncWorker>(minutes.coerceAtLeast(15).toLong(), TimeUnit.MINUTES)
            .setConstraints(constraints)
            .build()
        withWorkManager(context) { it.enqueueUniquePeriodicWork(PERIODIC, ExistingPeriodicWorkPolicy.UPDATE, request) }
    }

    fun cancel(context: Context) {
        withWorkManager(context) {
            it.cancelUniqueWork(PERIODIC)
            it.cancelUniqueWork(NOW)
        }
    }
}
