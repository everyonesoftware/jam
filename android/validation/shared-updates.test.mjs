import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8');

test('Jam consumes the shared updates panel from a pinned Maven artifact', () => {
    assert.match(read('../app/build.gradle.kts'), /implementation\("net\.everyonesoftware\.android:updates-ui:\d+\.\d+\.\d+"\)/);
    const screen = read('../app/src/main/java/com/everyonesoftware/audio/ui/UpdateScreens.kt');
    assert.match(screen, /import net\.everyonesoftware\.android\.updates\.UpdatePanel\b/);
    assert.match(screen, /\bUpdatePanel\(/);
    assert.doesNotMatch(screen, /"updates-check"|"updates-changelog"|"updates-progress"/);
});
