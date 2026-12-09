package com.everyonesoftware.audio.ui

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.Alignment
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp


@Composable
private fun OfflineCollectionDetails(state: AudioUiState, actions: AudioUiActions,
    collection: com.everyonesoftware.audio.data.OfflineCollection, artworkUrl: (String?) -> String?) {
    val complete = state.storage.cachedSongs + state.storage.downloadedSongs
    val count = collection.availableCount { it in complete }
    val available = count == collection.songs.size && count > 0
    val cover = artworkUrl(collection.coverArtId)
    Column(Modifier.fillMaxSize().testTag("offline-collection-detail")) {
        TextButton({ actions.showScreen(Screen.OFFLINE) }) { Text("Back to saved music") }
        coil.compose.AsyncImage(model = cover, contentDescription = "${collection.name} artwork", modifier = Modifier.size(140.dp))
        SavedTitle(collection.name, state.storage.isSaved(collection), MaterialTheme.typography.headlineSmall)
        Text(listOf(collection.kind.replaceFirstChar { it.uppercase() }, collection.artist, collection.year.takeIf { it > 0 }?.toString().orEmpty()).filter { it.isNotBlank() }.joinToString(" · "))
        Text(if (available) "Complete audio · $count songs offline" else "Partial · $count/${collection.songs.size} songs offline")
        if (collection.coverArtId != null) Text(if (cover != null) "Cover saved offline" else "Cover not saved yet", style = MaterialTheme.typography.labelSmall)
        if (!available) Text("The full collection is unavailable offline. Connect to finish saving it; tracks are never skipped.")
        Row(verticalAlignment = Alignment.CenterVertically) {
            Button({ actions.playOfflineCollection(collection.kind, collection.id) }, enabled = available && !state.loading,
                modifier = Modifier.testTag("offline-collection-play")) { Text("Play in saved order") }
            DeviceMenu(state.connection?.id, collection.owner, collection.name, removable = true,
                canSave = false, canRemove = !state.loading, onSave = {},
                onRemove = { actions.removeOfflineCollection(collection.kind, collection.id) })
        }
        Text("Songs also saved individually or by another collection are kept.", style = MaterialTheme.typography.bodySmall)
        state.error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        state.storage.error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        LazyColumn(Modifier.weight(1f)) {
            items(collection.songs.size) { index ->
                val song = collection.songs[index]
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f).padding(vertical = 8.dp)) {
                        SavedTitle("${index + 1}. ${song.title}", song.id in state.storage.downloadedSongs, LocalTextStyle.current)
                        Text(song.artist, style = MaterialTheme.typography.bodySmall)
                        if (song.id !in complete) Text("Not available offline", style = MaterialTheme.typography.labelSmall)
                    }
                    SongDeviceMenu(state, actions, song)
                }
            }
        }
    }
}


@Composable
internal fun StorageSettings(state: AudioUiState, actions: AudioUiActions) {
    val storage = state.storage
    val settings = storage.settings
    val limit = settings.limitBytes / 1_000_000
    var dialog by rememberSaveable { mutableStateOf<StorageDialog?>(null) }
    val dismiss = { dialog = null }
    val saveLimit: (Long) -> Unit = { mb -> actions.setOfflineSettings(settings.copy(limitBytes = mb * 1_000_000)); dismiss() }

    SettingsGroup("On this device") {
        SettingsSwitch("Offline mode", settings.offline, Modifier.testTag("storage-offline"),
            "Play saved and cached music without contacting the music server.") { actions.setOfflineSettings(settings.copy(offline = it)) }
        SettingsDivider()
        SettingsRow("Saved music", Modifier.testTag("storage-songs"),
            summary = "${storage.downloadBytes / 1_000_000} MB · ${completeSongs(storage.downloadedSongs.size)}") {
            actions.showScreen(Screen.OFFLINE)
        }
    }
    SettingsGroup("Automatic cache") {
        SettingsSwitch("Cache played songs", settings.autoSave, Modifier.testTag("storage-auto-save")) {
            actions.setOfflineSettings(settings.copy(autoSave = it))
        }
        SettingsDivider()
        SettingsRow("Cache limit", Modifier.testTag("storage-limit"),
            summary = "${storage.cacheBytes / 1_000_000} MB used · ${completeSongs(storage.cachedSongs.size)}",
            value = cacheLimitLabel(limit)) { dialog = StorageDialog.LIMIT }
        SettingsDivider()
        SettingsRow("Clear automatic cache", Modifier.testTag("storage-clear"), trailingIcon = null) { dialog = StorageDialog.CLEAR }
    }
    SettingsGroup("Prefetch") {
        SettingsRow("Upcoming songs", Modifier.testTag("storage-prefetch"), value = prefetchLabel(settings.prefetch)) {
            dialog = StorageDialog.PREFETCH
        }
        SettingsDivider()
        SettingsSwitch("Prefetch on mobile data", settings.mobilePrefetch, Modifier.testTag("storage-mobile")) {
            actions.setOfflineSettings(settings.copy(mobilePrefetch = it))
        }
    }
    SettingsHint("By default, prefetch and interrupted saves use Wi-Fi or another unmetered connection. The current song is saved on its playback connection.")
    ErrorMessage(storage.error)

    when (dialog) {
        StorageDialog.LIMIT -> {
            val limits = listOf(500L, 1000L, 2000L, 5000L)
            SettingsOptions("Cache limit", limits.map { it to cacheLimitLabel(it) } + (null to "Custom…"),
                limit.takeIf { it in limits }, dismiss) { if (it == null) dialog = StorageDialog.CUSTOM else saveLimit(it) }
        }
        StorageDialog.CUSTOM -> {
            var custom by rememberSaveable { mutableStateOf(limit.toString()) }
            val mb = custom.toLongOrNull()?.takeIf { it >= 1 }
            AlertDialog(onDismissRequest = dismiss, title = { Text("Custom cache limit") },
                text = { OutlinedTextField(custom, { input -> custom = input.filter { it in '0'..'9' }.take(8) },
                    Modifier.fillMaxWidth().testTag("storage-custom"), label = { Text("Limit (MB)") },
                    singleLine = true, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number)) },
                confirmButton = { TextButton({ mb?.let(saveLimit) }, enabled = mb != null) { Text("Apply") } },
                dismissButton = { TextButton(dismiss) { Text("Cancel") } })
        }
        StorageDialog.PREFETCH -> SettingsOptions("Upcoming songs", listOf(0, 1, 3, 5, 10).map { it to prefetchLabel(it) },
            settings.prefetch, dismiss) { actions.setOfflineSettings(settings.copy(prefetch = it)); dismiss() }
        StorageDialog.CLEAR -> AlertDialog(onDismissRequest = dismiss, title = { Text("Clear cached songs?") },
            text = { Text("Saved songs and the currently playing song are kept. Other cached songs will need a connection to play again.") },
            confirmButton = { TextButton({ dismiss(); actions.clearSongCache() }) { Text("Clear cache") } },
            dismissButton = { TextButton(dismiss) { Text("Cancel") } })
        null -> Unit
    }
}

private enum class StorageDialog { LIMIT, CUSTOM, PREFETCH, CLEAR }
private fun cacheLimitLabel(mb: Long) = if (mb >= 1000 && mb % 1000 == 0L) "${mb / 1000} GB" else "$mb MB"
private fun prefetchLabel(count: Int) = when (count) { 0 -> "Off"; 1 -> "1 song"; else -> "$count songs" }
private fun completeSongs(count: Int) = if (count == 1) "1 complete song" else "$count complete songs"

@Composable
private fun <T> SettingsOptions(title: String, entries: List<Pair<T, String>>, selected: T,
    dismiss: () -> Unit, select: (T) -> Unit) {
    AlertDialog(onDismissRequest = dismiss, title = { Text(title) }, text = {
        Column(Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).selectableGroup()) {
            entries.forEach { (value, label) ->
                Row(Modifier.fillMaxWidth().heightIn(min = 48.dp).selectable(value == selected, role = Role.RadioButton) { select(value) }
                    .padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    RadioButton(value == selected, onClick = null)
                    Text(label, style = MaterialTheme.typography.bodyMedium)
                }
            }
        }
    }, confirmButton = { TextButton(dismiss) { Text("Cancel") } })
}

@Composable
internal fun OfflineSongs(state: AudioUiState, actions: AudioUiActions, artworkUrl: (String?) -> String? = { null }) {
    val selected = state.selectedOfflineCollection
    if (selected != null) {
        OfflineCollectionDetails(state, actions, selected, artworkUrl)
        return
    }
    var recent by rememberSaveable { mutableStateOf(false) }
    var offlineOnly by rememberSaveable { mutableStateOf(true) }
    val complete = state.storage.cachedSongs + state.storage.downloadedSongs
    val songs = if (recent) state.storage.recentSongs.filter { !offlineOnly || it.id in complete } else state.storage.songs
    Column(Modifier.fillMaxSize()) {
        Row(Modifier.fillMaxWidth().heightIn(min = 52.dp), verticalAlignment = Alignment.CenterVertically) {
            TextButton({ actions.showScreen(state.backDestination) }) { Text("Back") }
            Text("Saved music", Modifier.weight(1f), style = MaterialTheme.typography.headlineSmall)
            SettingsGear()
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            FilterChip(!recent, { recent = false }, { Text("All saved") })
            FilterChip(recent, { recent = true }, { Text("Recently played") })
        }
        if (recent) FilterChip(offlineOnly, { offlineOnly = !offlineOnly }, { Text("Offline only") }, modifier = Modifier.testTag("recent-offline-filter"))
        state.error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        state.storage.error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        if (songs.isEmpty() && (recent || state.storage.collections.isEmpty() && state.storage.pendingDownloads.isEmpty())) {
            Text(if (recent) "No played songs match this filter." else "Play music to cache it, or choose Save to Device to keep it here.")
        }
        LazyColumn(Modifier.weight(1f)) {
            items(state.storage.collections, key = { it.owner }) { collection ->
                val count = collection.availableCount { it in complete }
                TextButton({ actions.openOfflineCollection(collection.kind, collection.id) }, Modifier.fillMaxWidth().testTag("offline-${collection.kind}-${collection.id}")) {
                    Column(Modifier.weight(1f)) {
                        SavedTitle(collection.name, state.storage.isSaved(collection), LocalTextStyle.current)
                        Text("${collection.kind.replaceFirstChar { it.uppercase() }} · " +
                            if (count == collection.songs.size) "Complete audio · $count songs offline" else "Partial · $count/${collection.songs.size} songs offline")
                    }
                }
            }
            items(state.storage.pendingDownloads, key = { "pending-${it.id}" }) { song ->
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Text(song.title)
                        Text("Save pending", style = MaterialTheme.typography.labelSmall)
                    }
                    SongDeviceMenu(state, actions, song)
                }
            }
            items(songs, key = { it.id }) { song ->
                SongRow(song, artworkUrl, state, actions, !state.loading && (!state.storage.settings.offline || song.id in complete)) {
                    actions.playSong(song)
                }
            }
        }
    }
}
