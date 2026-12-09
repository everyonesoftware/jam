package com.everyonesoftware.audio.ui

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*

import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import com.everyonesoftware.audio.updates.ChangelogStage
import com.everyonesoftware.audio.updates.JAM_RELEASE_WEB_URL
import com.everyonesoftware.audio.updates.UpdateStage
import com.everyonesoftware.audio.updates.UpdateUiState
import net.everyonesoftware.android.updates.UpdatePanelChangelog
import net.everyonesoftware.android.updates.UpdatePanelCommit
import net.everyonesoftware.android.updates.UpdatePanelContent
import net.everyonesoftware.android.updates.UpdatePanelLink
import net.everyonesoftware.android.updates.UpdatePanelOffer
import net.everyonesoftware.android.updates.UpdatePanelStage
import net.everyonesoftware.android.updates.UpdatePanelState

/** Presentation only: checking/downloading never issues a player command. */
@Composable
internal fun SettingsUpdates(state: AudioUiState, actions: AudioUiActions) {
    val update = state.updates
    val release = update.release
    if (release == null && update.stage in listOf(UpdateStage.IDLE, UpdateStage.CHECKING)) {
        val checking = update.stage == UpdateStage.CHECKING
        SettingsGroup {
            SettingsRow("Installed version", value = update.installedVersion)
            SettingsDivider()
            SettingsRow("Check for updates", Modifier.testTag("updates-check").semantics { liveRegion = LiveRegionMode.Polite },
                summary = when {
                    checking -> "Checking…"
                    update.lastCheckedAt != null -> "Up to date"
                    else -> null
                }, enabled = !checking, trailingIcon = null, onClick = actions::checkForUpdates)
        }
        return
    }
    // Progress recompositions must not rebuild lists of commit links.
    val panelOffer = remember(release, update.changelog, update.changelogStage) { update.toPanelOffer() }
    // A resumed player or changed release invalidates any previous install consent.
    var confirmInstall by remember(release, update.stage, state.playing, update.installPermissionRequired) { mutableStateOf(false) }
    LifecycleEventEffect(Lifecycle.Event.ON_PAUSE) { confirmInstall = false }

    UpdatePanelContent(
        update = update.toPanelState(panelOffer),
        onCheck = actions::checkForUpdates,
        onDownload = actions::downloadUpdate,
        onCancelDownload = actions::cancelUpdateDownload,
        modifier = Modifier.testTag("settings-updates-panel"),
        checkingHint = "You can keep listening while Jam checks.",
    ) {
        if (state.playing) {
            UpdateHint("Pause playback before continuing. The update will not pause your music automatically.")
            UpdateButton("Pause playback", "updates-pause", actions::pauseForUpdate)
        } else {
            if (update.installPermissionRequired) UpdateHint("Android needs your permission for Jam to install updates. Allow this in system settings, return here, then tap Install update again.")
            UpdateButton(if (update.installPermissionRequired) "Allow installations" else "Install update", "updates-install") { confirmInstall = true }
        }
    }
    if (confirmInstall && update.stage == UpdateStage.READY && !state.playing && release != null) {
        AlertDialog(
            onDismissRequest = { confirmInstall = false },
            title = { Text(if (update.installPermissionRequired) "Allow installations?" else "Install Jam ${release.version}?") },
            text = { Text(if (update.installPermissionRequired)
                "Android settings will open so you can allow Jam to install updates. Return here afterward and tap Install update again. This does not install the update."
            else "Jam will close during installation. Your queue and position are preserved, and playback stays paused. Android will ask you to confirm the update.") },
            confirmButton = {
                TextButton({
                    confirmInstall = false
                    // Recheck the latest state; consent cannot bypass resumed playback.
                    if (!state.playing && update.stage == UpdateStage.READY) actions.installUpdate(update.installPermissionRequired)
                }, Modifier.testTag("updates-confirm-install")) { Text(if (update.installPermissionRequired) "Open Android settings" else "Continue to Android") }
            },
            dismissButton = { TextButton({ confirmInstall = false }) { Text("Not now") } },
        )
    }
}

private fun UpdateUiState.toPanelState(offer: UpdatePanelOffer?): UpdatePanelState = UpdatePanelState(
    installedVersion = installedVersion,
    stage = when (stage) {
        UpdateStage.IDLE -> UpdatePanelStage.IDLE
        UpdateStage.CHECKING -> UpdatePanelStage.CHECKING
        UpdateStage.AVAILABLE -> UpdatePanelStage.AVAILABLE
        UpdateStage.DOWNLOADING -> UpdatePanelStage.DOWNLOADING
        UpdateStage.VERIFYING -> UpdatePanelStage.VERIFYING
        UpdateStage.READY -> UpdatePanelStage.READY
        UpdateStage.ERROR -> UpdatePanelStage.ERROR
    },
    hasChecked = lastCheckedAt != null,
    release = offer,
    error = error,
    downloadedBytes = downloadedBytes,
)

private fun UpdateUiState.toPanelOffer(): UpdatePanelOffer? =
    release?.let { release ->
        val repository = JAM_RELEASE_WEB_URL
        UpdatePanelOffer(
            identity = "${release.count}:${release.sha256}:${release.sourceSha}:${release.downloadUrl}",
            label = "Jam ${release.version}",
            bytes = release.bytes,
            changelog = changelog?.takeIf { changelogStage == ChangelogStage.AVAILABLE }?.let { history ->
                UpdatePanelChangelog(
                    sourceRange = UpdatePanelLink(
                        "${history.fromSha.take(7)}…${history.toSha.take(7)}",
                        "$repository/compare/${history.fromSha}...${history.toSha}",
                        "Compare source range on GitHub (opens browser)",
                    ),
                    improvements = history.improvements,
                    fixes = history.fixes,
                    commits = history.commits.map { commit ->
                        UpdatePanelCommit(
                            UpdatePanelLink(commit.sha.take(7), "$repository/commit/${commit.sha}",
                                "View commit ${commit.sha} on GitHub (opens browser)"),
                            commit.subject,
                        )
                    },
                )
            },
        )
    }

@Composable
private fun UpdateHint(text: String) {
    Text(text, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
}

@Composable
private fun UpdateButton(label: String, tag: String, onClick: () -> Unit) {
    Button(onClick, Modifier.fillMaxWidth().heightIn(min = 56.dp).testTag(tag), shape = RoundedCornerShape(12.dp), contentPadding = PaddingValues(horizontal = 14.dp, vertical = 12.dp)) { Text(label) }
}
