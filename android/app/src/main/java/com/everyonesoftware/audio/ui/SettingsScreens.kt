package com.everyonesoftware.audio.ui

import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.KeyboardArrowRight
import androidx.compose.material.icons.automirrored.filled.OpenInNew
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.DarkMode
import androidx.compose.material.icons.filled.Dns
import androidx.compose.material.icons.filled.GetApp
import androidx.compose.material.icons.filled.Storage
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp

private val Screen.settingsTitle: String
    get() = when (this) {
        Screen.SETTINGS -> "Settings"
        Screen.SETTINGS_SERVERS -> "Servers & libraries"
        Screen.SETTINGS_ACCOUNTS -> "Music servers"
        Screen.SETTINGS_STORAGE -> "Storage & offline"
        Screen.SETTINGS_THEME -> "Theme"
        Screen.SETTINGS_UPDATES -> "App updates"
        else -> error("Not a Settings page")
    }

@Composable
internal fun SettingsScreen(state: AudioUiState, actions: AudioUiActions) {
    Column(Modifier.fillMaxSize()) {
        Header(state.screen.settingsTitle, showSettings = false, back = { actions.showScreen(state.backDestination) })
        key(state.screen) {
            Column(Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState())
                .padding(top = 4.dp, bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                when (state.screen) {
                    Screen.SETTINGS -> SettingsOverview(state, actions)
                    Screen.SETTINGS_SERVERS -> ServersAndLibraries(state, actions)
                    Screen.SETTINGS_ACCOUNTS -> ServerAccounts(state, actions)
                    Screen.SETTINGS_STORAGE -> StorageSettings(state, actions)
                    Screen.SETTINGS_THEME -> ThemeSettings()
                    Screen.SETTINGS_UPDATES -> SettingsUpdates(state, actions)
                    else -> error("Not a Settings page")
                }
                ErrorMessage(state.error)
            }
        }
    }
}

@Composable
private fun SettingsOverview(state: AudioUiState, actions: AudioUiActions) {
    val theme = LocalJamTheme.current.selection
    val category: @Composable (Screen, String, ImageVector) -> Unit = { screen, summary, icon ->
        SettingsRow(screen.settingsTitle, summary = summary,
            modifier = Modifier.testTag("settings-${screen.name.removePrefix("SETTINGS_").lowercase()}"),
            prominent = true, leading = icon, onClick = { actions.showScreen(screen) })
    }
    SettingsGroup("Your music") {
        category(Screen.SETTINGS_SERVERS, state.connection?.name ?: "No server connected", Icons.Default.Dns)
        SettingsDivider()
        category(Screen.SETTINGS_STORAGE, if (state.storage.settings.offline) "Offline mode on" else "Offline mode off", Icons.Default.Storage)
    }
    SettingsGroup("Jam on this device") {
        category(Screen.SETTINGS_THEME, "${theme.mode.label} · ${theme.flavor.label}", Icons.Default.DarkMode)
        SettingsDivider()
        category(Screen.SETTINGS_UPDATES, if (state.updates.release != null) "Update available" else "Version ${state.updates.installedVersion}", Icons.Default.GetApp)
    }
}

@Composable
private fun ServersAndLibraries(state: AudioUiState, actions: AudioUiActions) {
    val context = LocalContext.current
    val connection = state.connection
    var browserError by remember(connection) { mutableStateOf<String?>(null) }
    SettingsGroup {
        SettingsRow(Screen.SETTINGS_ACCOUNTS.settingsTitle, summary = connection?.name ?: "No server connected",
            onClick = { actions.showScreen(Screen.SETTINGS_ACCOUNTS) })
        if (connection != null) {
            val count = state.selectedLibraries.size
            val names = state.libraries.filter { it.id in state.selectedLibraries }
            val summary = when {
                count == 0 -> "None selected"
                names.size == count && count <= 2 -> names.joinToString { it.name }
                count == 1 -> "1 library selected"
                else -> "$count libraries selected"
            }
            SettingsDivider()
            SettingsRow("Browse libraries", summary = summary, enabled = !state.loading,
                modifier = Modifier.testTag("settings-browse-libraries"), onClick = { actions.showScreen(Screen.LIBRARIES) })
            SettingsDivider()
            SettingsRow("Server administration", summary = "Opens in your browser", trailingIcon = Icons.AutoMirrored.Filled.OpenInNew,
                onClick = {
                    val uri = Uri.parse(connection.baseUrl)
                    browserError = if (uri.scheme !in listOf("https", "http") || uri.host.isNullOrBlank() || uri.userInfo != null) {
                        "The server address is not a valid HTTP or HTTPS address."
                    } else {
                        try {
                            context.startActivity(Intent(Intent.ACTION_VIEW, uri))
                            null
                        } catch (_: ActivityNotFoundException) {
                            "No browser is available to open this server."
                        } catch (_: SecurityException) {
                            "Unable to open the server in a browser."
                        }
                    }
                })
        }
    }
    ErrorMessage(browserError)
}

@Composable
private fun ServerAccounts(state: AudioUiState, actions: AudioUiActions) {
    SettingsGroup {
        state.connections.forEach { connection ->
            val active = connection.id == state.connection?.id
            SettingsRow(connection.name, summary = "${connection.username}\n${connection.baseUrl}",
                value = if (active) "Active" else "Switch", summaryMaxLines = 3,
                enabled = !state.loading, trailingIcon = null,
                onClick = if (active) null else ({ actions.switchConnection(connection.id) }))
            SettingsDivider()
        }
        SettingsRow("Add server", leading = Icons.Default.Add, enabled = !state.loading,
            onClick = { actions.showScreen(Screen.CONNECT) })
    }
    SettingsHint("Listening sessions stay separate for each server.")
}

@Composable
internal fun SettingsGroup(title: String? = null, content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        if (title != null) Text(title, Modifier.padding(start = 12.dp).semantics { heading() },
            style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.primary)
        Surface(shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.surface) {
            Column(Modifier.fillMaxWidth(), content = content)
        }
    }
}

@Composable
internal fun SettingsDivider() = HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant.copy(alpha = 0.48f))

@Composable
internal fun SettingsHint(text: String) {
    Text(text, Modifier.padding(horizontal = 12.dp), style = MaterialTheme.typography.labelSmall,
        color = MaterialTheme.colorScheme.onSurfaceVariant)
}

@Composable
internal fun SettingsRow(
    title: String,
    modifier: Modifier = Modifier,
    summary: String? = null,
    value: String? = null,
    leading: ImageVector? = null,
    prominent: Boolean = false,
    enabled: Boolean = true,
    trailingIcon: ImageVector? = Icons.AutoMirrored.Filled.KeyboardArrowRight,
    summaryMaxLines: Int = 2,
    onClick: (() -> Unit)? = null,
) {
    val colors = MaterialTheme.colorScheme
    val click = if (onClick == null) Modifier else Modifier.clickable(enabled = enabled, role = Role.Button, onClick = onClick)
    SettingsRowLayout(modifier.then(click), if (prominent) 70 else 56) {
        if (leading != null) {
            val tile = if (prominent) Modifier.size(38.dp).clip(RoundedCornerShape(10.dp)).background(colors.surfaceVariant)
                else Modifier.size(24.dp)
            Box(tile, contentAlignment = Alignment.Center) { Icon(leading, null, Modifier.size(22.dp), tint = colors.primary) }
        }
        SettingsRowText(title, summary, summaryMaxLines, enabled)
        if (value != null) Text(value, Modifier.widthIn(max = 108.dp), style = MaterialTheme.typography.labelSmall,
            color = colors.onSurfaceVariant)
        if (onClick != null && trailingIcon != null) Icon(trailingIcon, null, Modifier.size(18.dp), tint = colors.onSurfaceVariant)
    }
}

@Composable
internal fun SettingsSwitch(title: String, checked: Boolean, modifier: Modifier = Modifier,
    summary: String? = null, onChange: (Boolean) -> Unit) {
    SettingsRowLayout(modifier.toggleable(checked, role = Role.Switch, onValueChange = onChange), 56) {
        SettingsRowText(title, summary, Int.MAX_VALUE, true)
        Switch(checked, onCheckedChange = null)
    }
}

@Composable
private fun SettingsRowLayout(modifier: Modifier, minHeight: Int, content: @Composable RowScope.() -> Unit) {
    Row(Modifier.fillMaxWidth().heightIn(min = minHeight.dp).then(modifier).padding(horizontal = 12.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp), content = content)
}

@Composable
private fun RowScope.SettingsRowText(title: String, summary: String?, summaryMaxLines: Int, enabled: Boolean) {
    val colors = MaterialTheme.colorScheme
    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
        Text(title, style = MaterialTheme.typography.labelMedium, color = colors.onSurface.copy(alpha = if (enabled) 1f else 0.5f))
        if (summary != null) Text(summary, style = MaterialTheme.typography.labelSmall,
            color = colors.onSurfaceVariant, maxLines = summaryMaxLines, overflow = TextOverflow.Ellipsis)
    }
}
