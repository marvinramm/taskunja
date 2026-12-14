package io.github.marvinramm.taskunja.ui.components

import androidx.compose.animation.animateColorAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.combinedClickable
import androidx.compose.material.icons.outlined.Delete
import androidx.compose.material.icons.outlined.StarOutline
import androidx.compose.material.icons.outlined.Today
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.Comment
import io.github.marvinramm.taskunja.util.DescriptionText
import androidx.compose.material.icons.automirrored.outlined.Notes
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.AttachFile
import androidx.compose.material.icons.outlined.CloudOff
import androidx.compose.material.icons.outlined.Event
import androidx.compose.material.icons.outlined.NotificationsNone
import androidx.compose.material.icons.outlined.Repeat
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.SwipeToDismissBox
import androidx.compose.material3.SwipeToDismissBoxValue
import androidx.compose.material3.Text
import androidx.compose.material3.rememberSwipeToDismissBoxState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import io.github.marvinramm.taskunja.R
import io.github.marvinramm.taskunja.data.local.LabelRef
import io.github.marvinramm.taskunja.data.local.TaskEntity
import io.github.marvinramm.taskunja.ui.theme.OverdueColor
import io.github.marvinramm.taskunja.ui.theme.PriorityColors
import io.github.marvinramm.taskunja.ui.theme.parseHex
import io.github.marvinramm.taskunja.util.DateUtil

/** Round checkbox tinted by priority. */
@Composable
fun TaskCheck(done: Boolean, priority: Int, onToggle: () -> Unit, modifier: Modifier = Modifier) {
    val ring = PriorityColors.forPriority(priority) ?: MaterialTheme.colorScheme.outline
    val fill by animateColorAsState(if (done) MaterialTheme.colorScheme.primary else Color.Transparent, label = "check")
    Box(
        modifier = modifier
            .size(24.dp)
            .clip(CircleShape)
            .background(fill)
            .border(2.dp, if (done) MaterialTheme.colorScheme.primary else ring, CircleShape)
            .clickable(onClick = onToggle),
        contentAlignment = Alignment.Center,
    ) {
        if (done) Icon(Icons.Filled.Check, null, tint = MaterialTheme.colorScheme.onPrimary, modifier = Modifier.size(16.dp))
    }
}

@Composable
fun LabelChip(label: LabelRef, modifier: Modifier = Modifier) {
    val color = parseHex(label.hexColor) ?: MaterialTheme.colorScheme.secondary
    Text(
        text = label.title,
        style = MaterialTheme.typography.labelSmall,
        color = color,
        maxLines = 1,
        modifier = modifier
            .clip(RoundedCornerShape(6.dp))
            .background(color.copy(alpha = 0.14f))
            .padding(horizontal = 6.dp, vertical = 2.dp),
    )
}

@Composable
private fun Meta(icon: ImageVector, text: String?, color: Color) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Icon(icon, null, tint = color, modifier = Modifier.size(14.dp))
        if (text != null) {
            Spacer(Modifier.width(3.dp))
            Text(text, style = MaterialTheme.typography.labelMedium, color = color, maxLines = 1)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class, ExperimentalFoundationApi::class)
@Composable
fun TaskRowContent(
    task: TaskEntity,
    projectName: String?,
    projectColor: Color?,
    onToggle: () -> Unit,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    onLongClick: (() -> Unit)? = null,
) {
    val variant = MaterialTheme.colorScheme.onSurfaceVariant
    val haptics = LocalHapticFeedback.current
    Row(
        modifier = modifier
            .fillMaxWidth()
            .background(MaterialTheme.colorScheme.surface)
            .combinedClickable(
                onClick = onClick,
                onLongClick = onLongClick?.let { action ->
                    {
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        action()
                    }
                },
            )
            .padding(horizontal = 16.dp, vertical = 10.dp),
        verticalAlignment = Alignment.Top,
    ) {
        TaskCheck(task.done, task.priority, onToggle, Modifier.padding(top = 1.dp))
        Spacer(Modifier.width(14.dp))
        Column(Modifier.weight(1f)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                // Task color (set in the task details) as a dot in front of the title.
                parseHex(task.hexColor)?.let { c ->
                    Box(Modifier.size(9.dp).clip(CircleShape).background(c))
                    Spacer(Modifier.width(6.dp))
                }
                Text(
                    text = task.title,
                    style = MaterialTheme.typography.bodyLarge,
                    fontWeight = if (task.priority >= 3) FontWeight.SemiBold else FontWeight.Normal,
                    textDecoration = if (task.done) TextDecoration.LineThrough else null,
                    color = if (task.done) variant else MaterialTheme.colorScheme.onSurface,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f, fill = false),
                )
                if (task.isFavorite) {
                    Spacer(Modifier.width(4.dp))
                    Icon(Icons.Filled.Star, null, tint = Color(0xFFFFB300), modifier = Modifier.size(16.dp))
                }
            }
            FlowRow(
                horizontalArrangement = Arrangement.spacedBy(10.dp),
                verticalArrangement = Arrangement.spacedBy(4.dp),
                modifier = Modifier.padding(top = 3.dp),
            ) {
                task.dueDate?.let { due ->
                    val overdue = !task.done && due < System.currentTimeMillis()
                    Meta(Icons.Outlined.Event, DateUtil.friendly(due), if (overdue) OverdueColor else variant)
                }
                if (DescriptionText.hasText(task.description)) Meta(Icons.AutoMirrored.Outlined.Notes, null, variant)
                if (task.isRepeating) Meta(Icons.Outlined.Repeat, null, variant)
                if (task.reminders.isNotEmpty()) Meta(Icons.Outlined.NotificationsNone, null, variant)
                if (task.commentCount > 0) Meta(Icons.AutoMirrored.Outlined.Comment, task.commentCount.toString(), variant)
                if (task.attachmentCount > 0) Meta(Icons.Outlined.AttachFile, task.attachmentCount.toString(), variant)
                if (task.dirty || task.isLocalOnly) Meta(Icons.Outlined.CloudOff, null, variant.copy(alpha = 0.6f))
                task.labels.forEach { LabelChip(it) }
                if (projectName != null) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(Modifier.size(8.dp).clip(CircleShape).background(projectColor ?: variant))
                        Spacer(Modifier.width(4.dp))
                        Text(projectName, style = MaterialTheme.typography.labelMedium, color = variant, maxLines = 1)
                    }
                }
            }
            if (task.percentDone > 0 && !task.done) {
                androidx.compose.material3.LinearProgressIndicator(
                    progress = { task.percentDone.toFloat().coerceIn(0f, 1f) },
                    modifier = Modifier.padding(top = 6.dp).fillMaxWidth(0.5f).clip(RoundedCornerShape(2.dp)),
                    color = MaterialTheme.colorScheme.tertiary,
                    trackColor = MaterialTheme.colorScheme.surfaceContainerHigh,
                )
            }
        }
    }
}

/** Actions of the long press menu of a task row. */
class TaskMenuActions(
    val onToday: () -> Unit,
    val onTomorrow: () -> Unit,
    val onFavorite: () -> Unit,
    val onDelete: () -> Unit,
)

@Composable
private fun TaskMenu(task: TaskEntity, expanded: Boolean, onDismiss: () -> Unit, onToggle: () -> Unit, actions: TaskMenuActions) {
    DropdownMenu(expanded = expanded, onDismissRequest = onDismiss) {
        DropdownMenuItem(
            text = { Text(stringResource(R.string.action_done)) },
            leadingIcon = { Icon(Icons.Filled.Check, null) },
            onClick = { onDismiss(); onToggle() },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.tab_today)) },
            leadingIcon = { Icon(Icons.Outlined.Today, null) },
            onClick = { onDismiss(); actions.onToday() },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.tomorrow)) },
            leadingIcon = { Icon(Icons.Outlined.Event, null) },
            onClick = { onDismiss(); actions.onTomorrow() },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.favorite)) },
            leadingIcon = { Icon(if (task.isFavorite) Icons.Filled.Star else Icons.Outlined.StarOutline, null) },
            onClick = { onDismiss(); actions.onFavorite() },
        )
        DropdownMenuItem(
            text = { Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) },
            leadingIcon = { Icon(Icons.Outlined.Delete, null, tint = MaterialTheme.colorScheme.error) },
            onClick = { onDismiss(); actions.onDelete() },
        )
    }
}

/**
 * Task row with swipe gestures: swipe right = done, swipe left = move to tomorrow.
 * A long press opens a menu with more actions.
 */
@Composable
fun SwipeTaskItem(
    task: TaskEntity,
    projectName: String?,
    projectColor: Color?,
    onToggle: () -> Unit,
    onTomorrow: () -> Unit,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    menuActions: TaskMenuActions? = null,
) {
    var menu by remember { mutableStateOf(false) }
    val state = rememberSwipeToDismissBoxState(
        confirmValueChange = { value ->
            when (value) {
                SwipeToDismissBoxValue.StartToEnd -> { onToggle(); false }
                SwipeToDismissBoxValue.EndToStart -> { onTomorrow(); false }
                SwipeToDismissBoxValue.Settled -> true
            }
        },
        positionalThreshold = { it * 0.35f },
    )
    SwipeToDismissBox(
        state = state,
        modifier = modifier,
        backgroundContent = {
            val direction = state.dismissDirection
            val (color, icon, text, alignment) = when (direction) {
                SwipeToDismissBoxValue.StartToEnd -> Quad(Color(0xFF2E7D32), Icons.Filled.Check, stringResource(R.string.action_done), Alignment.CenterStart)
                SwipeToDismissBoxValue.EndToStart -> Quad(MaterialTheme.colorScheme.primary, Icons.Outlined.Event, stringResource(R.string.tomorrow), Alignment.CenterEnd)
                else -> Quad(Color.Transparent, null, "", Alignment.Center)
            }
            Box(Modifier.fillMaxSize().background(color).padding(horizontal = 24.dp), contentAlignment = alignment) {
                if (icon != null) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(icon, null, tint = Color.White)
                        Spacer(Modifier.width(8.dp))
                        Text(text, color = Color.White, style = MaterialTheme.typography.labelLarge)
                    }
                }
            }
        },
    ) {
        Box {
            TaskRowContent(
                task, projectName, projectColor, onToggle, onClick,
                onLongClick = if (menuActions != null) ({ menu = true }) else null,
            )
            if (menuActions != null) TaskMenu(task, menu, onDismiss = { menu = false }, onToggle = onToggle, actions = menuActions)
        }
    }
}

private data class Quad(val color: Color, val icon: ImageVector?, val text: String, val alignment: Alignment)
