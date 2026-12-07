package com.everyonesoftware.audio.ui

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.StarBorder
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.dp
import com.everyonesoftware.audio.data.Song

@Composable
internal fun PlayerArtworkActions(
    state: AudioUiState,
    actions: AudioUiActions,
    song: Song,
    modifier: Modifier = Modifier,
    artwork: @Composable BoxScope.() -> Unit,
) {
    var ratingOpen by remember { mutableStateOf(false) }
    var attempted by rememberSaveable { mutableStateOf<Int?>(null) }
    val confirmed = song.userRating
    val colors = MaterialTheme.colorScheme

    fun submit(value: Int) {
        attempted = value
        actions.rateSong(value)
    }
    val badgeColors = ButtonDefaults.buttonColors(containerColor = Color(0xEB171217), contentColor = Color.White)
    Box(modifier.testTag("player-artwork")) {
        artwork()
        CollectionPlaylistMenu(state, actions, PlaylistSourceKind.SONG, song.id, song.title,
            modifier = Modifier.align(Alignment.TopEnd).padding(8.dp), overArtwork = true)
        Box(Modifier.align(Alignment.BottomEnd).padding(8.dp)) {
            Button(
                { ratingOpen = true },
                Modifier.sizeIn(minWidth = 48.dp, minHeight = 48.dp).testTag("player-rating").semantics {
                    contentDescription = "Rate song, ${if (confirmed > 0) "$confirmed of 5 stars" else "not rated"}"
                },
                shape = CircleShape,
                colors = badgeColors,
                contentPadding = PaddingValues(horizontal = if (confirmed > 0) 12.dp else 0.dp),
            ) {
                Icon(if (confirmed > 0) Icons.Default.Star else Icons.Outlined.StarBorder, null, Modifier.size(20.dp))
                if (confirmed > 0) Text("$confirmed", Modifier.padding(start = 5.dp), style = MaterialTheme.typography.labelLarge)
            }
            DropdownMenu(ratingOpen, { ratingOpen = false }, modifier = Modifier.width(264.dp).testTag("player-rating-flyout")) {
                FlyoutHeading("Rating")
                Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp).selectableGroup()) {
                    (1..5).forEach { value ->
                        Box(
                            Modifier.weight(1f).height(48.dp).testTag("rating-$value").selectable(
                                selected = value == confirmed, enabled = !state.ratingBusy, role = Role.RadioButton,
                                onClick = { submit(if (value == confirmed) 0 else value) },
                            ).semantics { contentDescription = "$value ${if (value == 1) "star" else "stars"}" },
                            contentAlignment = Alignment.Center,
                        ) {
                            Icon(if (value <= confirmed) Icons.Default.Star else Icons.Outlined.StarBorder, null,
                                tint = if (value <= confirmed) colors.primary else colors.onSurfaceVariant)
                        }
                    }
                }
                if (state.ratingBusy) {
                    Text("Saving rating…", Modifier.padding(horizontal = 16.dp).semantics { liveRegion = LiveRegionMode.Polite }, style = MaterialTheme.typography.bodySmall)
                }
                state.ratingError?.let { error ->
                    Text(error, Modifier.padding(horizontal = 16.dp).semantics { liveRegion = LiveRegionMode.Polite }, color = colors.error, style = MaterialTheme.typography.bodySmall)
                    attempted?.let { value -> TextButton({ submit(value) }, Modifier.padding(horizontal = 8.dp), enabled = !state.ratingBusy) { Text("Retry") } }
                }
            }
        }
    }
}

@Composable
private fun FlyoutHeading(label: String) {
    Text(label, Modifier.padding(horizontal = 16.dp, vertical = 4.dp).semantics { heading() },
        style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
}
