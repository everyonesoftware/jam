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
    assert.doesNotMatch(screen, /"updates-changelog"|"updates-progress"/);
});

test('Android renders update controls only on the App updates page', () => {
    const settings = read('../app/src/main/java/com/everyonesoftware/audio/ui/SettingsScreens.kt');
    assert.match(settings, /Screen\.SETTINGS_UPDATES -> SettingsUpdates\(state, actions\)/);
    assert.equal([...settings.matchAll(/SettingsUpdates\(state, actions\)/g)].length, 1);
});
