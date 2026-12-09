package com.everyonesoftware.audio

import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.content.pm.ResolveInfo
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.drawable.AdaptiveIconDrawable
import android.os.Build
import android.view.KeyEvent
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toPixelMap
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createEmptyComposeRule
import androidx.core.view.WindowCompat
import androidx.test.core.app.ActivityScenario
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

@RunWith(AndroidJUnit4::class)
class ThemeFlowTest {
    @get:Rule val compose = createEmptyComposeRule()

    @OptIn(ExperimentalTestApi::class)
    @Test fun compactPickerAlignsSelectorsAndDismissesOnFlavorSelection() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val preferences = context.getSharedPreferences("jam_theme", Context.MODE_PRIVATE)
        val previousFlavor = preferences.getString("flavor", null)
        val previousMode = preferences.getString("mode", null)
        check(preferences.edit().remove("flavor").remove("mode").commit())
        try {
            ActivityScenario.launch(MainActivity::class.java).use {
                openSettings()
                val appearance = compose.onNodeWithTag("theme-appearance-selector")
                val flavor = compose.onNodeWithTag("theme-flavor-selector")
                flavor.performScrollTo().assertTextEquals("Strawberry")
                val modeBounds = appearance.fetchSemanticsNode().boundsInRoot
                val flavorBounds = flavor.fetchSemanticsNode().boundsInRoot
                val modeLabel = choice("Appearance").fetchSemanticsNode().boundsInRoot
                val flavorLabel = choice("Flavor").fetchSemanticsNode().boundsInRoot
                assertTrue(modeLabel.right < modeBounds.left && flavorLabel.right < flavorBounds.left)
                assertEquals(modeBounds.center.y, modeLabel.center.y, 1f)
                assertEquals(flavorBounds.center.y, flavorLabel.center.y, 1f)
                assertEquals(modeBounds.right, flavorBounds.right, 1f)
                choice("Light").performTouchInput { click() }.assertIsSelected()
                flavor.performTouchInput { click() }
                val sheet = compose.onNodeWithTag("theme-flavor-sheet")
                sheet.assertIsDisplayed()
                compose.onNodeWithTag("theme-flavor-strawberry").assertIsSelected()
                compose.onNodeWithTag("theme-flavor-blueberry").performScrollTo().performTouchInput { click() }
                sheet.assertDoesNotExist()
                flavor.assertTextEquals("Blueberry")
                choice("Light").assertIsSelected()
                assertEquals("blueberry", preferences.getString("flavor", null))
                flavor.performTouchInput { click() }
                compose.onNodeWithTag("theme-flavor-blueberry").assertIsSelected().performTouchInput { click() }
                sheet.assertDoesNotExist()
                flavor.assertTextEquals("Blueberry")

                InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(KeyEvent.KEYCODE_TAB)
                flavor.performSemanticsAction(SemanticsActions.RequestFocus) { it() }
                flavor.assertIsFocused().performKeyInput { pressKey(Key.Enter) }
                compose.onNodeWithTag("theme-flavor-blueberry").assertIsSelected().assertIsFocused()
                    .performKeyInput { pressKey(Key.DirectionDown) }
                compose.onNodeWithTag("theme-flavor-apricot").assertIsFocused().assertIsNotSelected()
                    .performKeyInput { pressKey(Key.Enter) }
                sheet.assertDoesNotExist()
                flavor.assertIsFocused().assertTextEquals("Apricot")
                choice("Light").assertIsSelected()
            }
        } finally {
            check(preferences.edit().putString("flavor", previousFlavor).putString("mode", previousMode).commit())
            ActivityScenario.launch(MainActivity::class.java).close()
        }
    }

    @Test fun launcherIconFollowsSettingsAndRepairsManifestDefaultsOnLaunch() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val preferences = context.getSharedPreferences("jam_theme", Context.MODE_PRIVATE)
        val previousFlavor = preferences.getString("flavor", null)
        val previousMode = preferences.getString("mode", null)
        check(preferences.edit().remove("flavor").remove("mode").commit())
        try {
            ActivityScenario.launch(MainActivity::class.java).close()
            val default = launcherEntry(context)
            val icons = mutableSetOf(default.iconResource)
            val artwork = mutableSetOf(launcherArtwork(context, default))
            ActivityScenario.launch(MainActivity::class.java).use { scenario ->
                lateinit var original: MainActivity
                scenario.onActivity { original = it }
                openSettings()
                for (mode in listOf("Dark", "Light")) {
                    choice(mode).performScrollTo().performClick().assertIsSelected()
                    for (flavor in listOf("Strawberry", "Blackberry", "Blueberry", "Apricot", "Orange", "Apple")) {
                        selectFlavor(flavor)
                        val entry = launcherEntry(context)
                        if (mode == "Dark" && flavor == "Strawberry") {
                            assertEquals(default.iconResource, entry.iconResource)
                        } else {
                            assertTrue("$flavor $mode needs its own icon", icons.add(entry.iconResource))
                            assertTrue("$flavor $mode needs distinct artwork", artwork.add(launcherArtwork(context, entry)))
                        }
                        scenario.onActivity { assertSame(original, it) }
                    }
                }
            }
            val saved = launcherEntry(context)
            assertNotEquals(default.activityInfo.name, saved.activityInfo.name)
            for (entry in listOf(default, saved)) {
                context.packageManager.setComponentEnabledSetting(
                    ComponentName(context.packageName, entry.activityInfo.name),
                    PackageManager.COMPONENT_ENABLED_STATE_DEFAULT, PackageManager.DONT_KILL_APP,
                )
            }
            assertEquals(default.iconResource, launcherEntry(context).iconResource)
            ActivityScenario.launch(MainActivity::class.java).use {
                assertEquals(saved.iconResource, launcherEntry(context).iconResource)
                openSettings()
                choice("Dark").performScrollTo().performClick().assertIsSelected()
                selectFlavor("Strawberry")
                assertEquals(default.iconResource, launcherEntry(context).iconResource)
            }
        } finally {
            check(preferences.edit().putString("flavor", previousFlavor).putString("mode", previousMode).commit())
            ActivityScenario.launch(MainActivity::class.java).close()
        }
    }

    private fun launcherEntry(context: Context): ResolveInfo {
        val packages = context.packageManager
        val entries = packages.queryIntentActivities(
            Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER).setPackage(context.packageName), 0,
        )
        assertEquals("Jam must have exactly one enabled launcher entry", 1, entries.size)
        return entries.single().also {
            assertEquals("Jam", it.loadLabel(packages).toString())
            assertTrue(it.loadIcon(packages) is AdaptiveIconDrawable)
        }
    }

    private fun launcherArtwork(context: Context, entry: ResolveInfo): List<Int> {
        val icon = entry.loadIcon(context.packageManager) as AdaptiveIconDrawable
        if (Build.VERSION.SDK_INT >= 33) assertTrue("Missing monochrome layer", icon.monochrome != null)
        val size = 48
        val bitmap = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
        icon.setBounds(0, 0, size, size)
        icon.draw(Canvas(bitmap))
        val pixels = IntArray(size * size)
        bitmap.getPixels(pixels, 0, size, 0, 0, size, size)
        bitmap.recycle()
        return pixels.toList()
    }

    @Test fun changesApplyImmediatelyAcrossThemeUpdatesAndWelcome() {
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
            assertFlavor("Strawberry")
            assertBackground(Color(0xFF23181D))
            assertSystemBars(activity, light = false)

            selectFlavor("Blueberry")
            choice("Dark").assertIsSelected()
            assertBackground(Color(0xFF171F2E))
            choice("Light").performClick().assertIsSelected()
            assertFlavor("Blueberry")
            assertBackground(Color(0xFFEAF0FF))
            assertSystemBars(activity, light = true)

            compose.onNodeWithContentDescription("Back").performClick()
            compose.onNodeWithTag("settings-updates").performClick()
            compose.onNodeWithTag("updates-check").performScrollTo().assertIsDisplayed()
            assertBackground(Color(0xFFEAF0FF))
            compose.onNodeWithContentDescription("Back").performClick()
            compose.onNodeWithTag("settings-theme").performClick()
            assertFlavor("Blueberry")
            choice("Light").assertIsSelected()
            compose.onNodeWithContentDescription("Back").performClick()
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
            assertFlavor("Blueberry")
            choice("Light").performScrollTo().assertIsSelected()
            assertBackground(Color(0xFFEAF0FF))
            assertSystemBars(activity, light = true)
        }
    }

    private fun openSettings() {
        compose.waitUntil(20_000) { compose.onAllNodesWithTag("welcome-logo").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithTag("settings-gear").performClick()
        compose.onNodeWithTag("settings-theme").performClick()
    }

    private fun choice(label: String) = compose.onNodeWithText(label)

    private fun assertFlavor(label: String) = compose.onNodeWithTag("theme-flavor-selector")
        .performScrollTo().assertTextEquals(label)

    private fun selectFlavor(label: String) {
        compose.onNodeWithTag("theme-flavor-selector").performScrollTo().performClick()
        compose.onNodeWithTag("theme-flavor-${label.lowercase()}").performScrollTo().performClick()
        compose.onNodeWithTag("theme-flavor-sheet").assertDoesNotExist()
        assertFlavor(label)
    }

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
