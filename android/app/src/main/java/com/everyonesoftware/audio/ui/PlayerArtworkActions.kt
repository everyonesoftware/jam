package com.everyonesoftware.audio.ui

import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.StarBorder
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.RoundRect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.clipPath
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import com.everyonesoftware.audio.data.Song

private val artworkInset = 8.dp
private val ratingTarget = 48.dp
private val ratingRailWidth = ratingTarget * 5
internal val PlayerRatingMinArtworkWidth = ratingRailWidth + artworkInset * 2

@Composable
internal fun PlayerArtworkActions(
    state: AudioUiState,
    actions: AudioUiActions,
    song: Song,
    ratingOpen: Boolean,
    openRating: () -> Unit,
    onRailPositioned: (LayoutCoordinates) -> Unit,
    onFeedbackPositioned: (LayoutCoordinates) -> Unit,
    modifier: Modifier = Modifier,
    artwork: @Composable BoxScope.() -> Unit,
) {
    var attempted by rememberSaveable(state.session?.connectionId, song.id) { mutableStateOf<Int?>(null) }
    val confirmed = song.userRating
    val colors = MaterialTheme.colorScheme

    fun submit(value: Int) {
        attempted = value
        actions.rateSong(value)
    }
    BoxWithConstraints(modifier) {
        artwork()
        key(state.session?.connectionId, song.id) {
            CollectionPlaylistMenu(state, actions, PlaylistSourceKind.SONG, song.id, song.title,
                modifier = Modifier.align(Alignment.TopEnd).padding(artworkInset), overArtwork = true)
        }
        val feedbackHeight = (maxHeight - ratingTarget - artworkInset).coerceAtLeast(0.dp)
        val error = state.ratingError.takeIf { attempted != null }
        Column(Modifier.align(Alignment.BottomEnd).padding(horizontal = artworkInset).padding(bottom = artworkInset)
            .width(ratingRailWidth),
            horizontalAlignment = Alignment.End) {
            if (ratingOpen && (state.ratingBusy || error != null)) {
                // Leave the top-right artwork action reachable even when feedback wraps on a short display.
                Box(Modifier.heightIn(max = feedbackHeight).padding(end = ratingTarget + 4.dp, bottom = 4.dp)) {
                    Surface(Modifier.onGloballyPositioned(onFeedbackPositioned),
                        shape = MaterialTheme.shapes.small, color = colors.surfaceContainerHigh) {
                        Column(Modifier.verticalScroll(rememberScrollState()).padding(horizontal = 12.dp, vertical = 4.dp)) {
                            if (state.ratingBusy) {
                                Text("Saving rating…", Modifier.semantics { liveRegion = LiveRegionMode.Polite }, style = MaterialTheme.typography.bodySmall)
                            }
                            error?.let { message ->
                                Text(message, Modifier.semantics { liveRegion = LiveRegionMode.Polite }, color = colors.error, style = MaterialTheme.typography.bodySmall)
                                attempted?.let { value -> TextButton({ submit(value) }, enabled = !state.ratingBusy) { Text("Retry") } }
                            }
                        }
                    }
                }
            }
            RatingRail(confirmed, ratingOpen, state.ratingBusy, openRating, Modifier.onGloballyPositioned(onRailPositioned)) { value ->
                submit(if (value == confirmed) 0 else value)
            }
        }
    }
}

@Composable
private fun RatingRail(confirmed: Int, open: Boolean, busy: Boolean, onOpen: () -> Unit, modifier: Modifier, onRate: (Int) -> Unit) {
    val expansion by animateFloatAsState(if (open) 1f else 0f, tween(240, easing = FastOutSlowInEasing), label = "rating rail")
    val revealed by remember { derivedStateOf { expansion >= 1f } }
    val colors = MaterialTheme.colorScheme
    val badgeColor = Color(0xEB171217)
    BoxWithConstraints(modifier.fillMaxWidth().height(ratingTarget).drawWithCache {
        val reveal = Path()
        onDrawWithContent {
            val collapsedWidth = size.width / 5f
            val visibleWidth = collapsedWidth + (size.width - collapsedWidth) * expansion
            val left = if (layoutDirection == LayoutDirection.Ltr) size.width - visibleWidth else 0f
            reveal.reset()
            reveal.addRoundRect(RoundRect(Rect(left, 0f, left + visibleWidth, size.height), CornerRadius(size.height / 2f)))
            clipPath(reveal) {
                drawRect(badgeColor)
                this@onDrawWithContent.drawContent()
            }
        }
    }) {
        if (open || expansion > 0f) {
            val group = if (open) Modifier.testTag("player-rating-flyout").selectableGroup().semantics {
                contentDescription = "Song rating"
            } else Modifier.clearAndSetSemantics { }
            Row(group.fillMaxSize().graphicsLayer { alpha = expansion }) {
                (1..5).forEach { value ->
                    val choice = if (open) Modifier.testTag("rating-$value").selectable(
                        selected = value == confirmed, enabled = revealed && !busy, role = Role.RadioButton,
                        onClick = { onRate(value) },
                    ).semantics { contentDescription = "$value ${if (value == 1) "star" else "stars"}" } else Modifier
                    Box(Modifier.weight(1f).fillMaxHeight().then(choice), contentAlignment = Alignment.Center) {
                        Icon(if (value <= confirmed) Icons.Default.Star else Icons.Outlined.StarBorder, null, Modifier.size(20.dp),
                            tint = if (value <= confirmed) colors.primary else colors.onSurfaceVariant)
                    }
                }
            }
        }
        if (!open) {
            Button(onOpen, Modifier.align(Alignment.CenterEnd).size(maxWidth / 5, ratingTarget)
                .graphicsLayer { alpha = 1f - expansion }.testTag("player-rating").semantics {
                    contentDescription = "Rate song, ${if (confirmed > 0) "$confirmed of 5 stars" else "not rated"}"
                }, shape = CircleShape,
                colors = ButtonDefaults.buttonColors(containerColor = Color.Transparent, contentColor = Color.White),
                contentPadding = PaddingValues(0.dp)) {
                RatingBadge(confirmed)
            }
        } else if (!revealed) {
            // Keep the anchor visible until the fifth star takes its place.
            Row(Modifier.align(Alignment.CenterEnd).size(maxWidth / 5, ratingTarget)
                .graphicsLayer { alpha = 1f - expansion }.clearAndSetSemantics { },
                horizontalArrangement = Arrangement.Center, verticalAlignment = Alignment.CenterVertically) {
                RatingBadge(confirmed)
            }
        }
    }
}

@Composable
private fun RatingBadge(confirmed: Int) {
    Icon(if (confirmed > 0) Icons.Default.Star else Icons.Outlined.StarBorder, null, Modifier.size(20.dp),
        tint = if (confirmed > 0) MaterialTheme.colorScheme.primary else Color.White)
    if (confirmed > 0) Text("$confirmed", Modifier.padding(start = 4.dp), color = Color.White,
        style = MaterialTheme.typography.labelLarge, maxLines = 1)
}
