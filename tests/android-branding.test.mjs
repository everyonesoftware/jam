import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import test from 'node:test';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const main = new URL('../android/app/src/main/', import.meta.url);
const appSource = new URL('java/com/everyonesoftware/audio/', main);
const read = (base, path) => readFileSync(new URL(path, base), 'utf8');

test('Android launcher label is Jam', () => {
  const manifest = read(main, 'AndroidManifest.xml');
  const application = manifest.match(/<application\b[^>]*>/)?.[0];
  assert.match(application ?? '', /\bandroid:label="Jam"/);
});

test('Android Auto browser root is Jam', () => {
  assert.ok(read(appSource, 'playback/CarLibrary.kt').includes('folder(CarMediaIds.ROOT, "Jam")'));
});

test('Android welcome and inline update offer use Jam branding', () => {
  const screens = read(appSource, 'ui/AudioScreens.kt');
  for (const text of ['"WELCOME TO JAM"', 'painterResource(R.drawable.ic_audio)', 'create a Jam account.', 'SettingsUpdates(state, actions)']) {
    assert.ok(screens.includes(text), `Expected ${text} in AudioScreens.kt`);
  }
  const updates = read(appSource, 'ui/UpdateScreens.kt');
  for (const text of ['installedVersion = installedVersion', '"Jam ${release.version}"', '"Install Jam ${release.version}?"']) {
    assert.ok(updates.includes(text), `Expected ${text} in UpdateScreens.kt`);
  }
});

test('Android source strings do not use the old product name', () => {
  const java = fileURLToPath(new URL('java/', main));
  for (const entry of readdirSync(java, { recursive: true, withFileTypes: true })) {
    if (!entry.isFile() || !entry.name.endsWith('.kt')) continue;
    const source = readFileSync(join(entry.parentPath, entry.name), 'utf8');
    for (const [, value] of source.matchAll(/"([^"\n]*)"/g)) {
      assert.doesNotMatch(value, /\bAudio\b|\bAUDIO\b|EveryoneAudio/, entry.name);
    }
  }
});

test('Android preserves installation identity and signing names', () => {
  const build = read(main, '../../build.gradle.kts');
  for (const key of ['applicationId', 'namespace']) {
    assert.ok(build.includes(`${key} = "com.everyonesoftware.audio"`));
  }
  for (const name of ['AUDIO_KEYSTORE_PATH', 'AUDIO_KEYSTORE_PASSWORD', 'AUDIO_KEY_ALIAS', 'AUDIO_KEY_PASSWORD']) {
    assert.ok(build.includes(`environmentVariable("${name}")`));
  }
  assert.ok(read(appSource, 'data/AudioStore.kt').includes('"audio.db"'));
  assert.ok(read(appSource, 'data/NavidromeClient.kt').includes('addQueryParameter("c", "EveryoneMusic")'));
});
