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
    PROJECT("project");

    companion object {
        fun fromKey(key: String?) = entries.firstOrNull { it.key == key } ?: TODAY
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

    fun apply(mode: TaskListMode, tasks: List<TaskEntity>, projectId: Long = 0): List<TaskEntity> {
        val open = open(tasks)
        return when (mode) {
            TaskListMode.TODAY -> {
                val end = DateUtil.endOfDay()
                open.filter { it.dueDate != null && it.dueDate <= end }
            }
            TaskListMode.UPCOMING -> {
                val end = DateUtil.endOfDay(LocalDate.now().plusDays(7))
                open.filter { it.dueDate != null && it.dueDate <= end }
            }
            TaskListMode.ALL -> open
            TaskListMode.FAVORITES -> open.filter { it.isFavorite }
            TaskListMode.NO_DATE -> open.filter { it.dueDate == null }
            TaskListMode.PROJECT -> open.filter { it.projectId == projectId }
        }.sortedWith(defaultOrder)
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
