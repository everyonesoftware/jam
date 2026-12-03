package com.everyonesoftware.audio

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toPixelMap
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createEmptyComposeRule
import androidx.core.view.WindowCompat
import androidx.test.core.app.ActivityScenario
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

@RunWith(AndroidJUnit4::class)
class ThemeFlowTest {
    @get:Rule val compose = createEmptyComposeRule()

    @Test fun changesApplyImmediatelyAcrossSettingsUpdatesAndWelcome() {
        val instrumentation = InstrumentationRegistry.getInstrumentation()
        val preferences = instrumentation.targetContext.getSharedPreferences("jam_theme", 0)
        val arguments = InstrumentationRegistry.getArguments()
        if (arguments.getString("coldThemeOnly") == "true") {
            verifyReopenedTheme()
            return
        }
        val previousFlavor = preferences.getString("flavor", null)
        val previousMode = preferences.getString("mode", null)
        check(preferences.edit().remove("flavor").remove("mode").commit())
        try {
            ActivityScenario.launch(MainActivity::class.java).use { activity ->
            openSettings()
            choice("Dark").assertIsSelected()
            choice("Strawberry").assertIsSelected()
            assertBackground(Color(0xFF23181D))
            assertSystemBars(activity, light = false)

            choice("Blueberry").performScrollTo().performClick().assertIsSelected()
            choice("Dark").assertIsSelected()
            assertBackground(Color(0xFF171F2E))
            choice("Light").performClick().assertIsSelected()
            choice("Blueberry").assertIsSelected()
            assertBackground(Color(0xFFEAF0FF))
            assertSystemBars(activity, light = true)

            compose.onNodeWithTag("settings-updates").performScrollTo().performClick()
            compose.onNodeWithTag("updates-check").assertIsDisplayed()
            assertBackground(Color(0xFFEAF0FF))
            compose.onNodeWithContentDescription("Back").performClick()
            choice("Blueberry").assertIsSelected()
            choice("Light").assertIsSelected()
            compose.onNodeWithContentDescription("Back").performClick()
            compose.onNodeWithTag("welcome-logo").assertIsDisplayed()
            assertBackground(Color(0xFFEAF0FF))
            }
            verifyReopenedTheme()
        } finally {
            if (arguments.getString("preserveTheme") != "true") {
                check(preferences.edit().putString("flavor", previousFlavor).putString("mode", previousMode).commit())
            }
        }
    }

    private fun verifyReopenedTheme() {
        ActivityScenario.launch(MainActivity::class.java).use { activity ->
            openSettings()
            choice("Blueberry").assertIsSelected()
            choice("Light").assertIsSelected()
            assertBackground(Color(0xFFEAF0FF))
            assertSystemBars(activity, light = true)
        }
    }

    private fun openSettings() {
        compose.waitUntil(20_000) { compose.onAllNodesWithTag("welcome-logo").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithTag("settings-gear").performClick()
    }

    private fun choice(label: String) = compose.onNodeWithText(label)

    private fun assertBackground(expected: Color) {
        val pixels = compose.onRoot().captureToImage().toPixelMap()
        assertEquals(expected, pixels[1, pixels.height / 2])
    }

    private fun assertSystemBars(activity: ActivityScenario<MainActivity>, light: Boolean) {
        activity.onActivity {
            val controller = WindowCompat.getInsetsController(it.window, it.window.decorView)
            assertEquals(light, controller.isAppearanceLightStatusBars)
            assertEquals(light, controller.isAppearanceLightNavigationBars)
        }
    }
}
