package com.everyonesoftware.audio.ui

import androidx.compose.animation.core.animate
import androidx.compose.animation.core.tween
import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.gestures.rememberScrollableState
import androidx.compose.foundation.gestures.scrollable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.ScrollAxisRange
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.verticalScrollAxisRange
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import kotlin.math.roundToInt

internal enum class QueueSection { PLAYED, CURRENT, UP_NEXT }

/** A single scroll coordinate, relative to the initial, fully open current track. */
private class QueueGeometry(
    val room: Int,
    val track: Int,
    private val historyHeight: Int,
    private val emptyPlayed: Boolean,
    upcomingHeight: Int,
) {
    private val playedCapacity = minOf(room, historyHeight)
    private val playedEnd = -playedCapacity.toFloat()
    private val upNextStart = track.toFloat()
    private val historyOverflow = if (emptyPlayed) 0 else historyHeight - playedCapacity
    val minOffset = playedEnd - historyOverflow
    val maxOffset = upNextStart + (upcomingHeight - room).coerceAtLeast(0)
    // A short history leaves space for the current song instead of collapsing it for a direct jump.
    val canJumpAcrossLists = !emptyPlayed && playedCapacity == room

    fun target(section: QueueSection) = when (section) {
        QueueSection.PLAYED -> playedEnd
        QueueSection.CURRENT -> 0f
        QueueSection.UP_NEXT -> upNextStart
    }

    fun expanded(section: QueueSection, offset: Float, direct: Boolean) = when (section) {
        QueueSection.PLAYED -> offset <= playedEnd
        // A fully shown short history still owns the scroll position, even if the current row fits.
        QueueSection.CURRENT -> track > 0 && !direct && (emptyPlayed || offset > playedEnd) &&
            offset in (track - room).toFloat()..0f
        QueueSection.UP_NEXT -> offset >= upNextStart
    }

    fun panes(offset: Float, direct: Boolean): QueuePanes {
        // First make room for the current song. Then trade list space at full current height.
        // A short history stops the gesture early; it does not squeeze out the current row.
        val current = if (direct) 0 else minOf(offset + room, upNextStart - offset)
            .coerceIn(0f, track.toFloat()).roundToInt()
        val played = if (direct) playedCapacity * ((upNextStart - offset) / (upNextStart - playedEnd)).coerceIn(0f, 1f)
            else (-offset).coerceIn(0f, playedCapacity.toFloat())
        val playedHeight = played.roundToInt()
        val historyBrowse = (playedEnd - offset).coerceAtLeast(0f)
        return QueuePanes(playedHeight, current, room - playedHeight - current,
            playedHeight - historyHeight + historyBrowse, (upNextStart - offset).coerceAtMost(0f))
    }
}

private data class QueuePanes(
    val played: Int, val current: Int, val upNext: Int, val historyTop: Float, val upcomingTop: Float,
)

@Composable
internal fun QueueScrollViewport(
    modifier: Modifier,
    playedRowCount: Int,
    hasCurrent: Boolean,
    upcomingRowCount: Int,
    header: @Composable (QueueSection, Modifier, Boolean, () -> Unit) -> Unit,
    playedKey: (Int) -> Any,
    upcomingKey: (Int) -> Any,
    current: @Composable () -> Unit,
    played: @Composable (Int) -> Unit,
    upcoming: @Composable (Int) -> Unit,
) {
    val density = LocalDensity.current
    val title = MaterialTheme.typography.titleMedium
    val caption = MaterialTheme.typography.bodyMedium
    val headerStyle = MaterialTheme.typography.titleSmall
    // Uniform row extents let the viewport place only the rows it exposes. Budget for two
    // title lines and one artist line at the effective system font scale.
    val rowDp = with(density) { maxOf(76.dp, title.lineHeight.toDp() * 2 + caption.lineHeight.toDp() + 12.dp) }
    val headerDp = with(density) { maxOf(48.dp, maxOf(headerStyle.lineHeight.toDp(), caption.lineHeight.toDp()) + 16.dp) }
    val rowPx = with(density) { rowDp.roundToPx() }
    val playedRows = playedRowCount.coerceAtLeast(1) // The empty hint still renders as a row.
    BoxWithConstraints(modifier) {
        val headerPx = with(density) { headerDp.roundToPx() }.coerceAtMost(constraints.maxHeight / 3)
        val room = constraints.maxHeight - 3 * headerPx
        val geometry = remember(room, rowPx, hasCurrent, playedRowCount, upcomingRowCount) {
            QueueGeometry(room, if (hasCurrent) minOf(room, rowPx) else 0, playedRows * rowPx,
                playedRowCount == 0, upcomingRowCount * rowPx)
        }
        var savedOffset by rememberSaveable { mutableFloatStateOf(0f) }
        val offset = savedOffset.coerceIn(geometry.minOffset, geometry.maxOffset)
        var directJump by remember(geometry) { mutableStateOf<QueueSection?>(null) }
        var jumpJob by remember(geometry) { mutableStateOf<Job?>(null) }
        DisposableEffect(geometry) { onDispose { jumpJob?.cancel() } }
        val scope = rememberCoroutineScope()
        val scroll = rememberScrollableState { delta ->
            val before = savedOffset.coerceIn(geometry.minOffset, geometry.maxOffset)
            savedOffset = (before + delta).coerceIn(geometry.minOffset, geometry.maxOffset)
            savedOffset - before
        }
        val direct = directJump != null
        val panes = if (room > 0) geometry.panes(offset, direct) else QueuePanes(0, 0, 0, 0f, 0f)

        fun jump(section: QueueSection) {
            if (geometry.expanded(section, offset, direct) || directJump == section) return
            if (section == QueueSection.CURRENT && !hasCurrent) return
            val acrossLists = geometry.canJumpAcrossLists && section != QueueSection.CURRENT && (direct || when (section) {
                QueueSection.PLAYED -> geometry.expanded(QueueSection.UP_NEXT, offset, false)
                QueueSection.UP_NEXT -> geometry.expanded(QueueSection.PLAYED, offset, false)
                QueueSection.CURRENT -> false
            })
            jumpJob?.cancel()
            jumpJob = scope.launch {
                scroll.scroll {
                    directJump = section.takeIf { acrossLists }
                    try {
                        animate(offset, geometry.target(section), animationSpec = tween(durationMillis = 380)) { value, _ ->
                            scrollBy(value - savedOffset.coerceIn(geometry.minOffset, geometry.maxOffset))
                        }
                    } finally {
                        directJump = null
                    }
                }
            }
        }

        val headerModifier = Modifier.fillMaxWidth().height(with(density) { headerPx.toDp() })
        Column(Modifier.fillMaxSize().testTag("queue-songs")
            .semantics {
                verticalScrollAxisRange = ScrollAxisRange(
                    { savedOffset.coerceIn(geometry.minOffset, geometry.maxOffset) - geometry.minOffset },
                    { geometry.maxOffset - geometry.minOffset },
                )
            }
            .scrollable(scroll, Orientation.Vertical, reverseDirection = true, enabled = geometry.maxOffset > geometry.minOffset)) {
            header(QueueSection.PLAYED, headerModifier, geometry.expanded(QueueSection.PLAYED, offset, direct)) { jump(QueueSection.PLAYED) }
            QueuePane(panes.played, panes.historyTop, rowPx, playedRows, playedKey, played)
            header(QueueSection.CURRENT, headerModifier, geometry.expanded(QueueSection.CURRENT, offset, direct)) { jump(QueueSection.CURRENT) }
            QueuePane(panes.current, 0f, rowPx, 1, { "current" }) { current() }
            header(QueueSection.UP_NEXT, headerModifier, geometry.expanded(QueueSection.UP_NEXT, offset, direct)) { jump(QueueSection.UP_NEXT) }
            QueuePane(panes.upNext, panes.upcomingTop, rowPx, upcomingRowCount, upcomingKey, upcoming)
        }
    }
}

/** A clipped, bottom-anchored history or top-anchored current/upcoming pane. */
@Composable
private fun QueuePane(
    height: Int, contentTop: Float, rowPx: Int, count: Int, rowKey: (Int) -> Any,
    content: @Composable (Int) -> Unit,
) {
    if (height == 0) return
    val density = LocalDensity.current
    val top = contentTop.roundToInt()
    val first = (-top).coerceAtLeast(0) / rowPx
    val end = ((height - top - 1) / rowPx + 1).coerceAtMost(count)
    Box(Modifier.fillMaxWidth().height(with(density) { height.toDp() }).clipToBounds()) {
        for (index in first until end) key(rowKey(index)) {
            Box(Modifier.offset { IntOffset(0, top + index * rowPx) }
                .wrapContentHeight(Alignment.Top, unbounded = true).height(with(density) { rowPx.toDp() }),
                contentAlignment = Alignment.CenterStart) { content(index) }
        }
    }
}
