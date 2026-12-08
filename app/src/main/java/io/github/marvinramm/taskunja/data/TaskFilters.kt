package io.github.marvinramm.taskunja.data

import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.util.DateUtil
import java.time.LocalDate

/** Shared list definitions used by screens and widgets. */
enum class TaskListMode(val key: String) {
    TODAY("today"),
    UPCOMING("upcoming"),
    ALL("all"),
    FAVORITES("favorites"),
    NO_DATE("nodate"),
    PROJECT("project"),
    LABEL("label");

    companion object {
        fun fromKey(key: String?) = entries.firstOrNull { it.key == key } ?: TODAY
    }
}

enum class ListSort(val key: String) {
    DUE("due"), PRIORITY("priority"), TITLE("title");

    companion object {
        fun fromKey(key: String?) = entries.firstOrNull { it.key == key } ?: DUE
    }
}

data class ListOptions(
    val mode: TaskListMode = TaskListMode.TODAY,
    val projectId: Long = 0,
    val labelId: Long = 0,
    val includeNoDate: Boolean = true,
    val sort: ListSort = ListSort.DUE,
    val minPriority: Int = 0,
    /**
     * Other lists: only tasks of these projects (empty = all projects).
     * Project list: the projects shown (empty = just [projectId]).
     */
    val projectIds: Set<Long> = emptySet(),
) {
    /** Projects of a project list. */
    fun selectedProjects(): Set<Long> = projectIds.ifEmpty { setOf(projectId) }

    companion object {
        /** Date based lists hide undated tasks unless the user opts in; all other lists show them. */
        fun defaultIncludeNoDate(mode: TaskListMode) = mode != TaskListMode.TODAY && mode != TaskListMode.UPCOMING
    }
}

object TaskFilters {
    val defaultOrder: Comparator<TaskEntity> =
        compareBy<TaskEntity> { it.dueDate == null }
            .thenBy { it.dueDate ?: Long.MAX_VALUE }
            .thenByDescending { it.priority }
            .thenBy { it.position }
            .thenBy { it.id }

    val priorityOrder: Comparator<TaskEntity> =
        compareByDescending<TaskEntity> { it.priority }.then(defaultOrder)

    fun open(tasks: List<TaskEntity>) = tasks.filter { !it.done && !it.pendingDelete }

    fun overdue(tasks: List<TaskEntity>): List<TaskEntity> {
        val start = DateUtil.startOfDay()
        return open(tasks).filter { it.dueDate != null && it.dueDate < start }.sortedWith(defaultOrder)
    }

    fun dueToday(tasks: List<TaskEntity>): List<TaskEntity> {
        val start = DateUtil.startOfDay()
        val end = DateUtil.endOfDay()
        return open(tasks).filter { it.dueDate != null && it.dueDate in start..end }.sortedWith(defaultOrder)
    }

    val titleOrder: Comparator<TaskEntity> = compareBy<TaskEntity> { it.title.lowercase() }.then(defaultOrder)

    fun apply(mode: TaskListMode, tasks: List<TaskEntity>, projectId: Long = 0): List<TaskEntity> =
        apply(ListOptions(mode = mode, projectId = projectId, includeNoDate = ListOptions.defaultIncludeNoDate(mode)), tasks)

    /**
     * Applies a configurable list definition (used by widgets).
     * [ListOptions.includeNoDate] adds tasks without a due date to the date based lists.
     */
    fun apply(o: ListOptions, tasks: List<TaskEntity>): List<TaskEntity> {
        val open = open(tasks).filter { it.priority >= o.minPriority }
        val list = when (o.mode) {
            TaskListMode.TODAY -> {
                val end = DateUtil.endOfDay()
                open.filter { (it.dueDate != null && it.dueDate <= end) || (o.includeNoDate && it.dueDate == null) }
            }
            TaskListMode.UPCOMING -> {
                val end = DateUtil.endOfDay(LocalDate.now().plusDays(7))
                open.filter { (it.dueDate != null && it.dueDate <= end) || (o.includeNoDate && it.dueDate == null) }
            }
            TaskListMode.ALL -> open
            TaskListMode.FAVORITES -> open.filter { it.isFavorite }
            TaskListMode.NO_DATE -> open.filter { it.dueDate == null }
            TaskListMode.PROJECT -> o.selectedProjects().let { ids -> open.filter { it.projectId in ids } }
            TaskListMode.LABEL -> open.filter { t -> t.labels.any { it.id == o.labelId } }
        }.let { l ->
            // "Without date" switched off also hides undated tasks in project / label / favorite lists.
            if (!o.includeNoDate && o.mode in setOf(TaskListMode.PROJECT, TaskListMode.LABEL, TaskListMode.FAVORITES, TaskListMode.ALL)) {
                l.filter { it.dueDate != null }
            } else l
        }.let { l ->
            if (o.projectIds.isNotEmpty() && o.mode != TaskListMode.PROJECT) l.filter { it.projectId in o.projectIds } else l
        }
        return list.sortedWith(
            when (o.sort) {
                ListSort.PRIORITY -> priorityOrder
                ListSort.TITLE -> titleOrder
                ListSort.DUE -> defaultOrder
            }
        )
    }

    /** Groups open tasks with a due date by day for the "Upcoming" screen. */
    fun byDay(tasks: List<TaskEntity>, days: Int = 14): List<Pair<LocalDate, List<TaskEntity>>> {
        val today = LocalDate.now()
        val open = open(tasks).filter { it.dueDate != null }
        val grouped = open.groupBy { DateUtil.toLocalDate(it.dueDate!!) }
        return (0 until days).map { today.plusDays(it.toLong()) }.map { d ->
            d to grouped[d].orEmpty().sortedWith(defaultOrder)
        }
    }

    fun later(tasks: List<TaskEntity>, days: Int = 14): List<TaskEntity> {
        val end = DateUtil.endOfDay(LocalDate.now().plusDays(days - 1L))
        return open(tasks).filter { it.dueDate != null && it.dueDate > end }.sortedWith(defaultOrder)
    }
}
