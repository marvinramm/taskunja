package io.github.marvinramm.taskunja

import io.github.marvinramm.taskunja.data.ListOptions
import io.github.marvinramm.taskunja.data.ListSort
import io.github.marvinramm.taskunja.data.TaskFilters
import io.github.marvinramm.taskunja.data.TaskListMode
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.util.DateUtil
import org.junit.Assert.assertEquals
import org.junit.Test
import java.time.LocalDate
import java.time.LocalTime

class TaskFiltersTest {
    private val today = LocalDate.now()
    private fun at(days: Long) = DateUtil.toMillis(today.plusDays(days), LocalTime.of(12, 0))

    private val tasks = listOf(
        TaskEntity(id = 1, projectId = 1, title = "Today", dueDate = at(0), priority = 1),
        TaskEntity(id = 2, projectId = 1, title = "Overdue", dueDate = at(-2)),
        TaskEntity(id = 3, projectId = 2, title = "No date", priority = 4, labels = listOf(LabelRef(7, "work"))),
        TaskEntity(id = 4, projectId = 2, title = "In five days", dueDate = at(5), labels = listOf(LabelRef(7, "work"))),
        TaskEntity(id = 5, projectId = 2, title = "Done", dueDate = at(0), done = true),
        TaskEntity(id = 6, projectId = 1, title = "Next month", dueDate = at(30), isFavorite = true),
    )

    private fun ids(o: ListOptions) = TaskFilters.apply(o, tasks).map { it.id }

    @Test fun todayWithoutUndated() {
        assertEquals(listOf(2L, 1L), ids(ListOptions(TaskListMode.TODAY, includeNoDate = false)))
    }

    @Test fun todayWithUndated() {
        assertEquals(listOf(2L, 1L, 3L), ids(ListOptions(TaskListMode.TODAY, includeNoDate = true)))
    }

    @Test fun upcomingSevenDays() {
        assertEquals(listOf(2L, 1L, 4L), ids(ListOptions(TaskListMode.UPCOMING, includeNoDate = false)))
    }

    @Test fun labelList() {
        assertEquals(listOf(4L, 3L), ids(ListOptions(TaskListMode.LABEL, labelId = 7)))
        assertEquals(listOf(4L), ids(ListOptions(TaskListMode.LABEL, labelId = 7, includeNoDate = false)))
    }

    @Test fun priorityFilterAndSort() {
        assertEquals(listOf(3L), ids(ListOptions(TaskListMode.ALL, minPriority = 3)))
        assertEquals(3L, ids(ListOptions(TaskListMode.ALL, sort = ListSort.PRIORITY)).first())
    }

    @Test fun projectSelection() {
        // Today (with undated) limited to project 2
        assertEquals(listOf(3L), ids(ListOptions(TaskListMode.TODAY, includeNoDate = true, projectIds = setOf(2L))))
        assertEquals(listOf(2L, 1L, 6L), ids(ListOptions(TaskListMode.ALL, projectIds = setOf(1L))))
    }

    @Test fun projectListWithSeveralProjects() {
        assertEquals(listOf(4L, 3L), ids(ListOptions(TaskListMode.PROJECT, projectId = 2)))
        assertEquals(listOf(2L, 1L, 4L, 6L, 3L), ids(ListOptions(TaskListMode.PROJECT, projectId = 2, projectIds = setOf(1L, 2L))))
    }

    @Test fun titleSort() {
        assertEquals(listOf(4L, 6L, 3L, 2L, 1L), ids(ListOptions(TaskListMode.ALL, sort = ListSort.TITLE)))
    }

    @Test fun noDateList() {
        assertEquals(listOf(3L), ids(ListOptions(TaskListMode.NO_DATE)))
    }
}
