package io.github.marvinramm.taskunja.notify

import android.Manifest
import android.app.AlarmManager
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import io.github.marvinramm.taskunja.MainActivity
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.container
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.AppSettings
import io.github.marvinramm.taskunja.util.DateUtil
import io.github.marvinramm.taskunja.util.HtmlText
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

object Notifications {
    const val CHANNEL_REMINDERS = "reminders"
    const val CHANNEL_UPDATES = "updates"
    const val EXTRA_TASK_ID = "io.github.marvinramm.taskunja.TASK_ID"

    fun createChannels(context: Context) {
        val nm = context.getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL_REMINDERS, context.getString(R.string.channel_reminders), NotificationManager.IMPORTANCE_HIGH).apply {
                description = context.getString(R.string.channel_reminders_desc)
            }
        )
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL_UPDATES, context.getString(R.string.channel_updates), NotificationManager.IMPORTANCE_DEFAULT)
        )
    }

    fun notificationId(taskId: Long): Int = (taskId xor (taskId ushr 32)).toInt()

    fun openTaskIntent(context: Context, taskId: Long): PendingIntent {
        val intent = Intent(context, MainActivity::class.java).apply {
            action = Intent.ACTION_VIEW
            data = Uri.parse("taskunja://task/$taskId")
            putExtra(EXTRA_TASK_ID, taskId)
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }
        return PendingIntent.getActivity(context, 0, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    private fun actionIntent(context: Context, taskId: Long, action: String): PendingIntent {
        val intent = Intent(context, NotificationActionReceiver::class.java).apply {
            this.action = action
            data = Uri.parse("taskunja://action/$action/$taskId")
            putExtra(EXTRA_TASK_ID, taskId)
        }
        return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    fun showReminder(context: Context, task: TaskEntity) {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) return
        val text = buildString {
            task.dueDate?.let { append(context.getString(R.string.due_at, DateUtil.friendly(it))) }
            val desc = HtmlText.toPlain(task.description)
            if (desc.isNotBlank()) {
                if (isNotEmpty()) append(" · ")
                append(desc.take(200))
            }
        }
        val n = NotificationCompat.Builder(context, CHANNEL_REMINDERS)
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(task.title)
            .setContentText(text)
            .setStyle(NotificationCompat.BigTextStyle().bigText(text))
            .setCategory(NotificationCompat.CATEGORY_REMINDER)
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setAutoCancel(true)
            .setContentIntent(openTaskIntent(context, task.id))
            .addAction(R.drawable.ic_check, context.getString(R.string.action_done), actionIntent(context, task.id, NotificationActionReceiver.ACTION_DONE))
            .addAction(R.drawable.ic_snooze, context.getString(R.string.action_snooze_15), actionIntent(context, task.id, NotificationActionReceiver.ACTION_SNOOZE_15))
            .addAction(R.drawable.ic_snooze, context.getString(R.string.action_snooze_60), actionIntent(context, task.id, NotificationActionReceiver.ACTION_SNOOZE_60))
            .build()
        NotificationManagerCompat.from(context).notify(notificationId(task.id), n)
    }
}

/** Schedules one alarm per upcoming reminder (and optionally per due date). */
object ReminderScheduler {
    private const val PREFS = "taskunja_alarms"
    private const val KEY = "scheduled"
    private const val MAX_ALARMS = 100

    private data class Alarm(val taskId: Long, val time: Long) {
        fun key() = "$taskId@$time"
    }

    fun reschedule(context: Context, tasks: List<TaskEntity>, settings: AppSettings) {
        val now = System.currentTimeMillis()
        val wanted: List<Alarm> = if (!settings.notifications) emptyList() else tasks
            .filter { !it.done && !it.pendingDelete }
            .flatMap { t ->
                val times = t.reminders.mapNotNull { it.resolve(t) }.toMutableList()
                if (settings.dueNotifications && times.isEmpty() && t.dueDate != null) times += t.dueDate
                times.filter { it > now }.distinct().map { Alarm(t.id, it) }
            }
            .sortedBy { it.time }
            .take(MAX_ALARMS)

        val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val previous = prefs.getStringSet(KEY, emptySet()).orEmpty()
        val wantedKeys = wanted.map { it.key() }.toSet()
        val am = context.getSystemService(AlarmManager::class.java)

        previous.filter { it !in wantedKeys }.forEach { key ->
            val (id, time) = key.split("@").let { it[0].toLong() to it[1].toLong() }
            am.cancel(alarmIntent(context, Alarm(id, time)))
        }
        val exact = Build.VERSION.SDK_INT < Build.VERSION_CODES.S || am.canScheduleExactAlarms()
        wanted.filter { it.key() !in previous }.forEach { alarm ->
            val pi = alarmIntent(context, alarm)
            if (exact) am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, alarm.time, pi)
            else am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, alarm.time, pi)
        }
        prefs.edit().putStringSet(KEY, wantedKeys).apply()
    }

    private fun alarmIntent(context: Context, alarm: Alarm): PendingIntent {
        val intent = Intent(context, ReminderReceiver::class.java).apply {
            data = Uri.parse("taskunja://reminder/${alarm.taskId}/${alarm.time}")
            putExtra(Notifications.EXTRA_TASK_ID, alarm.taskId)
        }
        return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }
}

private val receiverScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)

private fun BroadcastReceiver.runAsync(block: suspend () -> Unit) {
    val pending = goAsync()
    receiverScope.launch {
        try {
            block()
        } finally {
            pending.finish()
        }
    }
}

class ReminderReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val id = intent.getLongExtra(Notifications.EXTRA_TASK_ID, 0)
        runAsync {
            val task = context.container.repository.getTask(id) ?: return@runAsync
            if (!task.done && !task.pendingDelete) Notifications.showReminder(context, task)
        }
    }
}

class NotificationActionReceiver : BroadcastReceiver() {
    companion object {
        const val ACTION_DONE = "io.github.marvinramm.taskunja.DONE"
        const val ACTION_SNOOZE_15 = "io.github.marvinramm.taskunja.SNOOZE_15"
        const val ACTION_SNOOZE_60 = "io.github.marvinramm.taskunja.SNOOZE_60"
    }

    override fun onReceive(context: Context, intent: Intent) {
        val id = intent.getLongExtra(Notifications.EXTRA_TASK_ID, 0)
        NotificationManagerCompat.from(context).cancel(Notifications.notificationId(id))
        runAsync {
            val repo = context.container.repository
            when (intent.action) {
                ACTION_DONE -> repo.setDone(id, true)
                ACTION_SNOOZE_15 -> repo.snooze(id, 15)
                ACTION_SNOOZE_60 -> repo.snooze(id, 60)
            }
        }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        runAsync {
            context.getSharedPreferences("taskunja_alarms", Context.MODE_PRIVATE).edit().clear().apply()
            context.container.refreshDerivedState()
        }
    }
}
