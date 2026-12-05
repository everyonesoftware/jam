import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import '../../tests/android-branding.test.mjs';

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8');

test('Jam consumes the shared updates panel from a pinned Maven artifact', () => {
    assert.match(read('../app/build.gradle.kts'), /implementation\("net\.everyonesoftware\.android:updates-ui:\d+\.\d+\.\d+"\)/);
    const screen = read('../app/src/main/java/com/everyonesoftware/audio/ui/UpdateScreens.kt');
    assert.match(screen, /import net\.everyonesoftware\.android\.updates\.UpdatePanelContent\b/);
    assert.match(screen, /\bUpdatePanelContent\(/);
    assert.doesNotMatch(screen, /"updates-check"|"updates-changelog"|"updates-progress"/);
});

test('Android renders the shared update controls inline on the main Settings page', () => {
    const screens = read('../app/src/main/java/com/everyonesoftware/audio/ui/AudioScreens.kt');
    const settings = screens.split('private fun Settings(')[1].split('private fun Queue(')[0];
    assert.match(settings, /verticalScroll\([\s\S]*?SettingsUpdates\(state, actions\)[\s\S]*?ThemeSettings\(\)/);
    assert.doesNotMatch(screens, /Screen\.UPDATES\b/);
});
