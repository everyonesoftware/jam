package com.everyonesoftware.audio.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp

@Composable
internal fun ThemeSettings() {
    val theme = LocalJamTheme.current
    val selection = theme.selection
    val colors = MaterialTheme.colorScheme
    Column(Modifier.fillMaxWidth().testTag("settings-theme"), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("Theme", Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge)
        Text("Choose how Jam looks on this device.", color = colors.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
        Text("Appearance", style = MaterialTheme.typography.labelMedium)
        Row(Modifier.fillMaxWidth().selectableGroup(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            JamMode.entries.forEach { mode ->
                ThemeChoice(mode.label, selection.mode == mode, Modifier.weight(1f)) {
                    theme.onSelect(selection.copy(mode = mode))
                }
            }
        }
        BoxWithConstraints(Modifier.fillMaxWidth()) {
            val fontScale = LocalDensity.current.fontScale
            val columns = when {
                maxWidth < 240.dp || fontScale >= 1.8f -> 1
                maxWidth < 345.dp || fontScale >= 1.3f -> 2
                else -> 3
            }
            Column(Modifier.fillMaxWidth().selectableGroup(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                JamFlavor.entries.chunked(columns).forEach { flavors ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        flavors.forEach { flavor ->
                            val candidate = selection.copy(flavor = flavor)
                            ThemeChoice(flavor.label, candidate == selection, Modifier.weight(1f), theme.palettes.getValue(candidate)) {
                                theme.onSelect(candidate)
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun ThemeChoice(label: String, selected: Boolean, modifier: Modifier, swatch: JamPalette? = null, onClick: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    val shape = RoundedCornerShape(10.dp)
    Column(modifier.heightIn(min = 48.dp).clip(shape).background(colors.surface)
        .border(if (selected) 2.dp else 1.dp, if (selected) colors.primary else colors.outlineVariant, shape)
        .selectable(selected = selected, role = Role.RadioButton, onClick = onClick)
        .padding(horizontal = 8.dp, vertical = 6.dp), verticalArrangement = Arrangement.Center) {
        if (swatch != null) {
            val swatchShape = RoundedCornerShape(4.dp)
            Row(Modifier.fillMaxWidth().height(30.dp).background(swatch.background, swatchShape)
                .border(1.dp, swatch.border, swatchShape).padding(5.dp),
                horizontalArrangement = Arrangement.spacedBy(5.dp), verticalAlignment = Alignment.Bottom) {
                Box(Modifier.weight(1f).fillMaxHeight().background(swatch.raised, RoundedCornerShape(2.dp)))
                Box(Modifier.weight(1.5f).height(4.dp).background(swatch.accent, RoundedCornerShape(2.dp)))
            }
            Spacer(Modifier.height(3.dp))
        }
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(label, Modifier.weight(1f), style = MaterialTheme.typography.labelMedium, color = colors.onSurface)
            if (selected) Icon(Icons.Default.Check, contentDescription = null, modifier = Modifier.size(16.dp), tint = colors.primary)
        }
    }
}
