package com.everyonesoftware.audio.ui

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.DeleteOutline
import androidx.compose.material.icons.filled.FileDownload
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

private enum class ArtworkFlyout { DEVICE, RATING }

@Composable
internal fun PlayerArtworkActions(
    state: AudioUiState,
    actions: AudioUiActions,
    song: Song,
    modifier: Modifier = Modifier,
    artwork: @Composable BoxScope.() -> Unit,
) {
    var open by remember { mutableStateOf<ArtworkFlyout?>(null) }
    var attempted by rememberSaveable { mutableStateOf<Int?>(null) }
    val confirmed = song.userRating
    val colors = MaterialTheme.colorScheme
    val storage = state.storage
    val saved = song.id in storage.downloadedSongs
    val pinned = song.id in storage.explicitDownloads
    val pending = !saved && storage.pendingDownloads.any { it.id == song.id }
    val status = when {
        saved -> "Saved to Device"
        pending -> "Saving to Device…"
        else -> "Streaming"
    }
    fun submit(value: Int) {
        attempted = value
        actions.rateSong(value)
    }
    val badgeColors = ButtonDefaults.buttonColors(containerColor = Color(0xEB171217), contentColor = Color.White)
    Box(modifier.testTag("player-artwork")) {
        artwork()
        CollectionPlaylistMenu(state, actions, PlaylistSourceKind.SONG, song.id, song.title,
            modifier = Modifier.align(Alignment.TopEnd).padding(8.dp), overArtwork = true)
        Box(Modifier.align(Alignment.BottomStart).padding(8.dp)) {
            Button(
                { open = ArtworkFlyout.DEVICE },
                Modifier.size(48.dp).testTag("player-save").semantics { contentDescription = "Save options, $status" },
                shape = CircleShape,
                colors = badgeColors,
                contentPadding = PaddingValues(0.dp),
            ) {
                Icon(if (saved) Icons.Default.Check else Icons.Default.FileDownload, null)
            }
            DropdownMenu(open == ArtworkFlyout.DEVICE, { open = null }, modifier = Modifier.width(264.dp).testTag("player-save-flyout")) {
                FlyoutHeading(status)
                if ((saved || pending) && !pinned) {
                    Text("Kept on this device by a saved collection.", Modifier.padding(horizontal = 16.dp, vertical = 4.dp), style = MaterialTheme.typography.bodySmall, color = colors.onSurfaceVariant)
                }
                DropdownMenuItem(
                    text = { Text(if (pinned) "Remove from Device" else "Save to Device") },
                    leadingIcon = { Icon(if (pinned) Icons.Default.DeleteOutline else Icons.Default.FileDownload, null) },
                    enabled = state.connection != null && !state.loading &&
                        (pinned || !storage.settings.offline || storage.hasLocalAudio(song.id)),
                    onClick = {
                        open = null
                        if (pinned) actions.removeDownload(song.id) else actions.downloadSongs(listOf(song))
                    },
                )
            }
        }
        Box(Modifier.align(Alignment.BottomEnd).padding(8.dp)) {
            Button(
                { open = ArtworkFlyout.RATING },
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
            DropdownMenu(open == ArtworkFlyout.RATING, { open = null }, modifier = Modifier.width(264.dp).testTag("player-rating-flyout")) {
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
