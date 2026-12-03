package com.everyonesoftware.audio.ui

import android.content.Context
import androidx.compose.ui.graphics.Color
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

internal enum class JamFlavor(val id: String, val label: String) {
    STRAWBERRY("strawberry", "Strawberry"), BLACKBERRY("blackberry", "Blackberry"),
    BLUEBERRY("blueberry", "Blueberry"), APRICOT("apricot", "Apricot"),
    ORANGE("orange", "Orange"), APPLE("apple", "Apple"),
}

internal enum class JamMode(val id: String, val label: String) {
    DARK("dark", "Dark"), LIGHT("light", "Light"),
}

internal data class JamThemeSelection(
    val flavor: JamFlavor = JamFlavor.STRAWBERRY,
    val mode: JamMode = JamMode.DARK,
)

internal class JamThemePreferences(context: Context) {
    // Appearance is device-wide and does not belong to the server/account store.
    private val preferences = context.getSharedPreferences("jam_theme", Context.MODE_PRIVATE)

    fun read(): JamThemeSelection {
        val defaults = JamThemeSelection()
        val flavor = preferences.getString("flavor", null)
        val mode = preferences.getString("mode", null)
        return JamThemeSelection(
            JamFlavor.entries.firstOrNull { it.id == flavor } ?: defaults.flavor,
            JamMode.entries.firstOrNull { it.id == mode } ?: defaults.mode,
        )
    }

    fun write(selection: JamThemeSelection) {
        preferences.edit().putString("flavor", selection.flavor.id).putString("mode", selection.mode.id).apply()
    }
}

internal data class JamPalette(
    val background: Color,
    val surface: Color,
    val raised: Color,
    val border: Color,
    val accent: Color,
    val onAccent: Color,
    val text: Color,
    val muted: Color,
)

@Serializable
private data class PaletteAsset(
    val flavor: String,
    val mode: String,
    val background: String,
    val surface: String,
    val raised: String,
    val border: String,
    val accent: String,
    val onAccent: String,
    val text: String,
    val muted: String,
) {
    fun selection() = JamThemeSelection(JamFlavor.entries.single { it.id == flavor }, JamMode.entries.single { it.id == mode })

    fun palette() = JamPalette(background.rgb(), surface.rgb(), raised.rgb(), border.rgb(),
        accent.rgb(), onAccent.rgb(), text.rgb(), muted.rgb())
}

private val rgbPattern = Regex("#[0-9a-fA-F]{6}")
private fun String.rgb(): Color {
    require(rgbPattern.matches(this)) { "Invalid palette color" }
    return Color(0xFF000000.toInt() or substring(1).toInt(16))
}

internal fun loadJamPalettes(context: Context): Map<JamThemeSelection, JamPalette> {
    val json = context.assets.open("jam-palettes.json").bufferedReader().use { it.readText() }
    val entries = Json.decodeFromString<List<PaletteAsset>>(json)
    val expected = JamFlavor.entries.flatMap { flavor -> JamMode.entries.map { mode -> JamThemeSelection(flavor, mode) } }
    require(entries.map { it.selection() } == expected) { "Missing, duplicate or out-of-order Jam palettes" }
    return expected.zip(entries.map { it.palette() }).toMap()
}
