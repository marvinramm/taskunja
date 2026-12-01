package io.github.marvinramm.taskunja.screenshots

import io.github.marvinramm.taskunja.AppContainer
import io.github.marvinramm.taskunja.data.local.LabelEntity
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.ProjectEntity
import io.github.marvinramm.taskunja.data.local.Reminder
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.data.prefs.Session
import io.github.marvinramm.taskunja.data.prefs.ThemeMode
import io.github.marvinramm.taskunja.util.DateUtil
import java.time.LocalDate
import java.time.LocalTime

/** Realistic sample data for the README renderings (no server involved). */
object DemoData {
    private val today = LocalDate.now()
    private fun at(days: Long, h: Int = 12, m: Int = 0) = DateUtil.toMillis(today.plusDays(days), LocalTime.of(h, m))

    val home = ProjectEntity(1, "Home", hexColor = "43a047", position = 1.0, isFavorite = true)
    val work = ProjectEntity(2, "Work", hexColor = "4f46e5", position = 2.0, kanbanViewId = 0)
    val website = ProjectEntity(3, "Website relaunch", hexColor = "8e24aa", parentId = 2, position = 1.0)
    val shopping = ProjectEntity(4, "Shopping", hexColor = "fb8c00", position = 3.0)
    val fitness = ProjectEntity(5, "Fitness", hexColor = "00897b", position = 4.0)
    val travel = ProjectEntity(6, "Trip to Lisbon", hexColor = "039be5", position = 5.0, isFavorite = true)

    private val urgent = LabelRef(1, "urgent", "e53935")
    private val errands = LabelRef(2, "errands", "fb8c00")
    private val ideas = LabelRef(3, "ideas", "8e24aa")
    private val meeting = LabelRef(4, "meeting", "039be5")
    private val health = LabelRef(5, "health", "43a047")

    private fun t(
        id: Long, project: ProjectEntity, title: String, due: Long? = null, priority: Int = 0,
        labels: List<LabelRef> = emptyList(), favorite: Boolean = false, repeat: Long = 0,
        reminders: List<Reminder> = emptyList(), comments: Int = 0, attachments: Int = 0, progress: Double = 0.0,
        description: String = "",
    ) = TaskEntity(
        id = id, projectId = project.id, title = title, dueDate = due, priority = priority, labels = labels,
        isFavorite = favorite, repeatAfter = repeat, reminders = reminders, commentCount = comments,
        attachmentCount = attachments, percentDone = progress, description = description,
        identifier = "#$id", created = at(-10), updated = at(-1),
    )

    val tasks = listOf(
        t(101, work, "Send invoice to Müller GmbH", at(-1, 17), priority = 4, labels = listOf(urgent)),
        t(102, home, "Water the plants", at(-1, 9), repeat = 3 * 86_400L),
        t(103, work, "Prepare quarterly report", at(0, 10), priority = 3, labels = listOf(meeting), comments = 3,
            attachments = 2, progress = 0.6, reminders = listOf(Reminder(relativePeriod = -3600, relativeTo = "due_date")),
            description = "Revenue, churn and the new onboarding numbers.\n\nAsk Sam for the marketing slides."),
        t(104, shopping, "Buy oat milk & coffee beans", at(0, 18), labels = listOf(errands)),
        t(105, fitness, "Evening run – 5 km", at(0, 19, 30), repeat = 2 * 86_400L, labels = listOf(health)),
        t(106, website, "Review new landing page design", at(0, 15), priority = 2, comments = 5, favorite = true),
        t(107, home, "Call grandma", at(1, 18), reminders = listOf(Reminder(absolute = at(1, 17, 45)))),
        t(108, travel, "Book flight to Lisbon", at(2, 12), priority = 3, favorite = true),
        t(109, website, "Write release notes", at(3, 9), labels = listOf(ideas)),
        t(110, work, "Team retro", at(4, 14), labels = listOf(meeting), repeat = 14 * 86_400L),
        t(111, shopping, "Pick up parcel at post office", at(5, 11), labels = listOf(errands)),
        t(112, fitness, "Renew gym membership", at(9, 12)),
        t(113, travel, "Pack camera & chargers", at(12, 20)),
        t(114, home, "Fix the squeaky door", null, priority = 1),
        t(115, website, "Collect ideas for the blog", null, labels = listOf(ideas), favorite = true),
        t(116, work, "Clean up the shared drive", null),
    )

    suspend fun seed(c: AppContainer, theme: ThemeMode = ThemeMode.LIGHT) {
        c.settings.saveSession(Session("https://tasks.example.com/api/v1/", "demo-token", 0, "alex", "Alex Morgan"))
        c.settings.update { it.copy(theme = theme, dynamicColor = false, defaultProjectId = 1, amoled = false) }
        c.settings.setSyncResult(System.currentTimeMillis(), null)
        c.db.projects().upsertAll(listOf(home, work, website, shopping, fitness, travel))
        c.db.labels().upsertAll(
            listOf(urgent, errands, ideas, meeting, health).map { LabelEntity(it.id, it.title, hexColor = it.hexColor) }
        )
        c.db.tasks().upsertAll(tasks)
    }
}
