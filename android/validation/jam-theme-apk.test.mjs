import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

// Run after :app:assembleDebug with the Android JDK on PATH.
test('debug APK ships the exact canonical palette asset', () => {
  const apk = fileURLToPath(new URL('../app/build/outputs/apk/debug/app-debug.apk', import.meta.url));
  const source = new URL('../../shared/themes/jam-palettes.json', import.meta.url);
  const asset = 'assets/jam-palettes.json';
  const entries = execFileSync('jar', ['tf', apk], { encoding: 'utf8' }).split(/\r?\n/);
  assert.deepEqual(entries.filter(entry => entry === asset), [asset]);
  const directory = mkdtempSync(join(tmpdir(), 'jam-palette-apk-'));
  try {
    execFileSync('jar', ['xf', apk, asset], { cwd: directory });
    assert.deepEqual(readFileSync(join(directory, asset)), readFileSync(source));
  } finally {
    rmSync(directory, { recursive: true, force: true });
  }
});
