package com.everyonesoftware.audio.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.ExpandMore
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.everyonesoftware.audio.R
import kotlinx.coroutines.flow.first

@Composable
internal fun ThemeSettings() {
    val theme = LocalJamTheme.current
    val selection = theme.selection
    val colors = MaterialTheme.colorScheme
    val launcher = remember { FocusRequester() }
    var sheetOpen by remember { mutableStateOf(false) }
    var restoreFocus by remember { mutableStateOf(false) }
    LaunchedEffect(sheetOpen) {
        if (!sheetOpen && restoreFocus) {
            launcher.requestFocus()
            restoreFocus = false
        }
    }
    Column(Modifier.fillMaxWidth().testTag("settings-theme"), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("Theme", Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
        Text("Choose how Jam looks on this device.", color = colors.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
        BoxWithConstraints(Modifier.fillMaxWidth()) {
            val stacked = maxWidth < 245.dp || LocalDensity.current.fontScale >= 1.6f
            val selectorWidth = if (stacked) maxWidth else (maxWidth * 0.59f).coerceAtMost(184.dp)
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                ThemeSettingRow("Appearance", selectorWidth, stacked) {
                    Row(Modifier.fillMaxWidth().testTag("theme-appearance-selector").selectableGroup(),
                        horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        JamMode.entries.forEach { mode ->
                            AppearanceChoice(mode.label, selection.mode == mode, Modifier.weight(1f)) {
                                theme.onSelect(selection.copy(mode = mode))
                            }
                        }
                    }
                }
                ThemeSettingRow("Flavor", selectorWidth, stacked) {
                    val shape = RoundedCornerShape(10.dp)
                    Row(Modifier.fillMaxWidth().heightIn(min = 48.dp).testTag("theme-flavor-selector")
                        .focusRequester(launcher).clip(shape).background(colors.surface)
                        .border(1.dp, colors.outlineVariant, shape)
                        .clickable(role = Role.Button, onClickLabel = "Choose flavor") {
                            restoreFocus = true
                            sheetOpen = true
                        }.padding(horizontal = 8.dp, vertical = 4.dp),
                        verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        JamJar(selection, 30.dp)
                        Text(selection.flavor.label, Modifier.weight(1f), style = MaterialTheme.typography.labelMedium)
                        Icon(Icons.Default.ExpandMore, null, Modifier.size(18.dp), tint = colors.onSurfaceVariant)
                    }
                }
            }
        }
    }
    if (sheetOpen) {
        FlavorSheet(selection, onClose = { sheetOpen = false }) { flavor ->
            sheetOpen = false
            theme.onSelect(selection.copy(flavor = flavor))
        }
    }
}

@Composable
private fun ThemeSettingRow(label: String, selectorWidth: Dp, stacked: Boolean, selector: @Composable () -> Unit) {
    if (stacked) {
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(label, style = MaterialTheme.typography.labelMedium)
            selector()
        }
    } else {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Box(Modifier.weight(1f)) { Text(label, style = MaterialTheme.typography.labelMedium) }
            Box(Modifier.width(selectorWidth)) { selector() }
        }
    }
}

@Composable
private fun AppearanceChoice(label: String, selected: Boolean, modifier: Modifier, onClick: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    val shape = RoundedCornerShape(10.dp)
    Row(modifier.heightIn(min = 48.dp).clip(shape).background(colors.surface)
        .border(if (selected) 2.dp else 1.dp, if (selected) colors.primary else colors.outlineVariant, shape)
        .selectable(selected = selected, role = Role.RadioButton, onClick = onClick)
        .padding(horizontal = 6.dp, vertical = 6.dp), verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(3.dp, Alignment.CenterHorizontally)) {
        Text(label, style = MaterialTheme.typography.labelSmall, color = colors.onSurface)
        if (selected) Icon(Icons.Default.Check, null, Modifier.size(14.dp), tint = colors.primary)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun FlavorSheet(selection: JamThemeSelection, onClose: () -> Unit, onSelect: (JamFlavor) -> Unit) {
    val colors = MaterialTheme.colorScheme
    val windowHeight = LocalWindowInfo.current.containerSize.height
    val maximumHeight = with(LocalDensity.current) { windowHeight.toDp() * 0.8f }
    val sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)
    val selectedOption = remember { FocusRequester() }
    ModalBottomSheet(onDismissRequest = onClose, sheetState = sheetState, containerColor = colors.surface) {
        LaunchedEffect(sheetState) {
            snapshotFlow { sheetState.currentValue }.first { it == SheetValue.Expanded }
            selectedOption.requestFocus()
        }
        Column(Modifier.fillMaxWidth().testTag("theme-flavor-sheet").heightIn(max = maximumHeight)
            .verticalScroll(rememberScrollState()).padding(start = 16.dp, end = 16.dp, bottom = 12.dp)) {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text("Choose flavor", Modifier.weight(1f).semantics { heading() }, style = MaterialTheme.typography.titleMedium)
                IconButton(onClose) { Icon(Icons.Default.Close, "Close flavor picker") }
            }
            Column(Modifier.fillMaxWidth().selectableGroup()) {
                JamFlavor.entries.forEach { flavor ->
                    val selected = selection.flavor == flavor
                    val shape = RoundedCornerShape(10.dp)
                    Row(Modifier.fillMaxWidth().heightIn(min = 48.dp).testTag("theme-flavor-${flavor.id}")
                        .clip(shape).background(if (selected) colors.surfaceVariant else colors.surface)
                        .then(if (selected) Modifier.focusRequester(selectedOption) else Modifier)
                        .selectable(selected, role = Role.RadioButton) { onSelect(flavor) }
                        .padding(horizontal = 8.dp, vertical = 4.dp), verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        JamJar(selection.copy(flavor = flavor), 34.dp)
                        Text(flavor.label, Modifier.weight(1f), style = MaterialTheme.typography.labelMedium)
                        if (selected) Icon(Icons.Default.Check, null, Modifier.size(19.dp), tint = colors.primary)
                    }
                }
            }
        }
    }
}

@Composable
private fun JamJar(selection: JamThemeSelection, size: Dp) {
    val light = selection.mode == JamMode.LIGHT
    val artwork = when (selection.flavor) {
        JamFlavor.STRAWBERRY -> if (light) R.drawable.ic_launcher_strawberry_light_foreground else R.drawable.ic_audio
        JamFlavor.BLACKBERRY -> if (light) R.drawable.ic_launcher_blackberry_light_foreground else R.drawable.ic_launcher_blackberry_dark_foreground
        JamFlavor.BLUEBERRY -> if (light) R.drawable.ic_launcher_blueberry_light_foreground else R.drawable.ic_launcher_blueberry_dark_foreground
        JamFlavor.APRICOT -> if (light) R.drawable.ic_launcher_apricot_light_foreground else R.drawable.ic_launcher_apricot_dark_foreground
        JamFlavor.ORANGE -> if (light) R.drawable.ic_launcher_orange_light_foreground else R.drawable.ic_launcher_orange_dark_foreground
        JamFlavor.APPLE -> if (light) R.drawable.ic_launcher_apple_light_foreground else R.drawable.ic_launcher_apple_dark_foreground
    }
    Box(Modifier.size(size).clip(RoundedCornerShape(7.dp))
        .background(LocalJamTheme.current.palettes.getValue(selection).background), contentAlignment = Alignment.Center) {
        // The adaptive foregrounds have mask-safe padding; match the original jar's scale in this inline tile.
        Image(painterResource(artwork), contentDescription = null,
            modifier = Modifier.fillMaxSize().scale(if (artwork == R.drawable.ic_audio) 1f else 1.4f))
    }
}
