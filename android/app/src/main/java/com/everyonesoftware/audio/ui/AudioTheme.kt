package com.everyonesoftware.audio.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp

private fun JamPalette.colorScheme(mode: JamMode) =
    (if (mode == JamMode.DARK) darkColorScheme(
        error = Color(0xFFFFB4AB), onError = Color(0xFF690005),
    ) else lightColorScheme(
        error = Color(0xFFBA1A1A), onError = Color.White,
    )).copy(
        primary = accent, onPrimary = onAccent, primaryContainer = raised, onPrimaryContainer = text,
        secondary = accent, onSecondary = onAccent, secondaryContainer = raised, onSecondaryContainer = text,
        tertiary = accent, onTertiary = onAccent, tertiaryContainer = raised, onTertiaryContainer = text,
        background = background, onBackground = text, surface = surface, onSurface = text,
        surfaceVariant = raised, onSurfaceVariant = muted, outline = muted, outlineVariant = border,
        surfaceTint = accent, surfaceBright = surface, surfaceDim = background,
        surfaceContainerLowest = background, surfaceContainerLow = surface, surfaceContainer = surface,
        surfaceContainerHigh = raised, surfaceContainerHighest = raised,
        inverseSurface = text, inverseOnSurface = background, inversePrimary = background,
    )

internal data class JamThemeControls(
    val selection: JamThemeSelection,
    val palettes: Map<JamThemeSelection, JamPalette>,
    val onSelect: (JamThemeSelection) -> Unit,
)

internal val LocalJamTheme = compositionLocalOf<JamThemeControls> { error("AudioTheme is required") }

private val AudioTypography = Typography(
    headlineLarge = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 40.sp, lineHeight = 45.sp),
    headlineMedium = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.SemiBold, fontSize = 30.sp, lineHeight = 36.sp),
    headlineSmall = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 26.sp, lineHeight = 32.sp),
    titleLarge = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 22.sp, lineHeight = 28.sp),
    titleMedium = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 20.sp, lineHeight = 26.sp),
    bodyLarge = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Normal, fontSize = 18.sp, lineHeight = 27.sp),
    bodyMedium = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Normal, fontSize = 16.sp, lineHeight = 24.sp),
    bodySmall = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Normal, fontSize = 15.sp, lineHeight = 22.sp),
    labelLarge = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 18.sp, lineHeight = 24.sp),
    labelMedium = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 15.sp, lineHeight = 20.sp),
    labelSmall = TextStyle(fontFamily = FontFamily.Default, fontWeight = FontWeight.Medium, fontSize = 13.sp, lineHeight = 18.sp),
)

@Composable
internal fun AudioTheme(
    selection: JamThemeSelection = JamThemeSelection(),
    onSelect: (JamThemeSelection) -> Unit = {},
    content: @Composable () -> Unit,
) {
    val context = LocalContext.current.applicationContext
    val palettes = remember(context) { loadJamPalettes(context) }
    val scheme = remember(palettes, selection) { palettes.getValue(selection).colorScheme(selection.mode) }
    CompositionLocalProvider(LocalJamTheme provides JamThemeControls(selection, palettes, onSelect)) {
        MaterialTheme(colorScheme = scheme, typography = AudioTypography, content = content)
    }
}
