package io.github.marvinramm.taskunja.data

import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.TaskEntity

/** Three-way merge of a task, so changes made on two devices do not overwrite each other. */
object TaskMerge {
    /**
     * Applies what changed from [before] to [after] on top of [current].
     * If both changed the same field, [after] wins.
     */
    fun apply(before: TaskEntity, after: TaskEntity, current: TaskEntity): TaskEntity {
        fun <T> pick(field: (TaskEntity) -> T): T = if (field(before) == field(after)) field(current) else field(after)
        return current.copy(
            projectId = pick { it.projectId },
            title = pick { it.title },
            description = pick { it.description },
            done = pick { it.done },
            doneAt = if (before.done == after.done) current.doneAt else after.doneAt,
            dueDate = pick { it.dueDate },
            startDate = pick { it.startDate },
            endDate = pick { it.endDate },
            priority = pick { it.priority },
            percentDone = pick { it.percentDone },
            hexColor = pick { it.hexColor },
            isFavorite = pick { it.isFavorite },
            repeatAfter = pick { it.repeatAfter },
            repeatMode = pick { it.repeatMode },
            bucketId = pick { it.bucketId },
            reminders = pick { it.reminders },
            labels = labels(before.labels, after.labels, current.labels),
        )
    }

    /** Labels typed in Quick Add have the id 0 until they exist on the server. */
    private fun same(a: LabelRef, b: LabelRef) = if (a.id > 0 && b.id > 0) a.id == b.id else a.title.equals(b.title, true)

    private fun labels(before: List<LabelRef>, after: List<LabelRef>, current: List<LabelRef>): List<LabelRef> {
        val removed = before.filter { b -> after.none { same(it, b) } }
        val added = after.filter { a -> before.none { same(it, a) } && current.none { same(it, a) } }
        return current.filter { c -> removed.none { same(it, c) } } + added
    }

    /**
     * [pushed] is what the server has now. Edits made since [before] was sent ([latest]) are put on top of it
     * and pushed next round.
     */
    fun rebase(before: TaskEntity, latest: TaskEntity?, pushed: TaskEntity): TaskEntity =
        if (latest == null || latest == before) pushed
        else apply(before, latest, pushed).copy(
            dirty = true,
            labelsDirty = pushed.labelsDirty || before.labels != latest.labels,
            pendingDelete = latest.pendingDelete,
        )
}
