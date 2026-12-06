import test from 'node:test';
import { readWorkflow, workflowJob } from './helpers/workflow.mjs';
import assert from 'node:assert/strict';
import { readFileSync, existsSync, mkdtempSync, rmSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { inflateSync } from 'node:zlib';

const root = new URL('../', import.meta.url);
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];

test('executable and runtime branding assets are included in build and publish', () => {
  const project = readFileSync(new URL('apps/windows/Music.App/Music.App.csproj', root), 'utf8');
  assert.match(project, /<ApplicationIcon>Assets[\\/]Music\.ico<\/ApplicationIcon>/);
  const removal = project.indexOf('<Content Remove="Assets/Music.ico;Assets/Music.png"');
  assert.ok(removal >= 0, 'remove implicit WinUI/SDK icon content before adding publish metadata');
  assert.ok(removal < project.indexOf('<Content Include="Assets/Music.ico"'));
  for (const asset of ['Music.ico', 'Music.png']) {
    const content = project.match(new RegExp(`<Content Include="Assets[\\\\/]${asset.replace('.', '\\.')}"[^>]+/>`))?.[0];
    assert.ok(content, `${asset} must be runtime content`);
    assert.match(content, /CopyToOutputDirectory="PreserveNewest"/);
    assert.match(content, /CopyToPublishDirectory="PreserveNewest"/);
  }
});
test('release packaging passes the shared ICO through the pinned VPK_ICON option', () => {
  const workflow = workflowJob(readWorkflow(), 'windows');
  const build = workflow.split('- name: Build real self-contained payload, installer and integrity manifest')[1]?.split('\n      - name:')[0];
  assert.ok(build, 'native installer build step must exist');
  assert.match(build, /VPK_ICON:.*github\.workspace.*\/apps\/windows\/Music\.App\/Assets\/Music\.ico/);
  assert.match(workflow, /node --test[^\n]*tests\/windows-branding\.test\.mjs/);
});

test('the live theme update applies the same icon choice to the taskbar and title bar', () => {
  const theme = readFileSync(new URL('apps/windows/Music.App/MainWindow.Theme.cs', root), 'utf8');
  assert.match(theme, /void UpdateJamTheme\(\)[\s\S]*?UpdateJamIcon\(highContrast\);/);
  const icon = theme.match(/void UpdateJamIcon\(bool highContrast\)\s*\{([\s\S]*?)\n    \}/)?.[1];
  assert.ok(icon, 'the live theme update must select a matching icon pair');
  assert.match(icon, /highContrast \? "Music" : .*"ThemeIcons".*jamChoice\.Flavor.*jamChoice\.Mode/);
  assert.match(icon, /jamTaskbarIcon\.Apply\(AppWindow, .*icon \+ "\.ico"\)/);
  assert.match(icon, /C<Image>\("AppIcon"\)\.Source = new BitmapImage\(new Uri\(icon \+ "\.png"\)\)/);
  assert.match(theme, /TaskbarRelaunch jamTaskbarIcon = new\("Jam", "Music\.exe"/);
  const project = readFileSync(new URL('apps/windows/Music.App/Music.App.csproj', root), 'utf8');
  assert.match(project, /<WindowsCommonShellIcon Include="Assets\/Music\.ico;Assets\/ThemeIcons\/\*\.ico"/);
});

function pngPixels(bytes, size) {
  assert.deepEqual([...bytes.subarray(0, 8)], [137, 80, 78, 71, 13, 10, 26, 10]);
  assert.equal(bytes.readUInt32BE(16), size);
  assert.equal(bytes.readUInt32BE(20), size);
  assert.equal(bytes[24], 8);
  assert.equal(bytes[25], 6);
  const chunks = [];
  for (let offset = 8; offset < bytes.length;) {
    const length = bytes.readUInt32BE(offset);
    if (bytes.toString('ascii', offset + 4, offset + 8) === 'IDAT') chunks.push(bytes.subarray(offset + 8, offset + 8 + length));
    offset += length + 12;
  }
  const stride = size * 4;
  const raw = inflateSync(Buffer.concat(chunks));
  assert.equal(raw.length, size * (stride + 1));
  const pixels = Buffer.alloc(size * stride);
  for (let row = 0; row < size; row++) {
    const filter = raw[row * (stride + 1)];
    assert.ok(filter <= 4);
    for (let x = 0; x < stride; x++) {
      const i = row * stride + x;
      const left = x >= 4 ? pixels[i - 4] : 0;
      const up = row ? pixels[i - stride] : 0;
      const diagonal = row && x >= 4 ? pixels[i - stride - 4] : 0;
      const distances = [Math.abs(up - diagonal), Math.abs(left - diagonal), Math.abs(left + up - 2 * diagonal)];
      const paeth = [left, up, diagonal][distances.indexOf(Math.min(...distances))];
      pixels[i] = raw[row * (stride + 1) + x + 1] + [0, left, up, (left + up) >> 1, paeth][filter];
    }
  }
  return (x, y) => [...pixels.subarray(y * stride + x * 4, y * stride + x * 4 + 4)];
}

test('generator creates a deterministic multi-size Jam icon from Android artwork', () => {
  const generator = new URL('scripts/generate-windows-icons.mjs', root);
  assert.ok(existsSync(generator), 'Android-to-Windows icon generator is missing');
  const output = mkdtempSync(join(tmpdir(), 'music-branding-'));
  try {
    const run = spawnSync(process.execPath, [fileURLToPath(generator), '--output-directory', output], { encoding: 'utf8' });
    assert.equal(run.status, 0, run.stderr);
    const ico = readFileSync(join(output, 'Music.ico'));
    assert.equal(ico.readUInt16LE(0), 0);
    assert.equal(ico.readUInt16LE(2), 1);
    assert.equal(ico.readUInt16LE(4), sizes.length);
    for (const [index, size] of sizes.entries()) {
      const offset = 6 + index * 16;
      assert.equal(ico[offset] || 256, size);
      assert.equal(ico[offset + 1] || 256, size);
      assert.equal(ico.readUInt16LE(offset + 6), 32);
      const bytes = ico.subarray(ico.readUInt32LE(offset + 12), ico.readUInt32LE(offset + 12) + ico.readUInt32LE(offset + 8));
      const pixel = pngPixels(bytes, size);
      const at = (x, y) => pixel(Math.floor(x * size / 104), Math.floor(y * size / 104));
      assert.equal(pixel(0, 0)[3], 0);
      assert.deepEqual(at(16, 51), [118, 39, 71, 255], 'berry tile');
      assert.deepEqual(at(42, 57), [255, 240, 201, 255], 'cream jar label at launcher size');
      if (size >= 32) {
        assert.deepEqual(at(52, 82), [249, 145, 151, 255], 'pink jar');
        const note = at(55, 62);
        assert.ok(note[0] < 175 && note[1] < 115 && note[3] === 255, 'musical note remains visible after antialiasing');
      }
    }
    for (const name of ['Music.ico', 'Music.png', 'Music.svg']) {
      assert.deepEqual(readFileSync(join(output, name)), readFileSync(new URL(`apps/windows/Music.App/Assets/${name}`, root)), `${name} is stale; regenerate it`);
    }
    pngPixels(readFileSync(join(output, 'Music.png')), 256);
    const svg = readFileSync(join(output, 'Music.svg'), 'utf8');
    const android = readFileSync(new URL('android/app/src/main/res/drawable/ic_audio_foreground.xml', root), 'utf8');
    const artPaths = source => [...source.matchAll(/(?:android:pathData|\bd)="([^"]+)"/g)].map(match => match[1]);
    assert.deepEqual(artPaths(svg), artPaths(android), 'SVG must preserve every Android artwork path');
  } finally { rmSync(output, { recursive: true, force: true }); }
});

test('every Jam palette generates matching ICO and PNG artwork at Windows icon sizes', () => {
  const output = mkdtempSync(join(tmpdir(), 'music-theme-icons-'));
  try {
    const generator = fileURLToPath(new URL('scripts/generate-windows-icons.mjs', root));
    const run = spawnSync(process.execPath, [generator, '--output-directory', output], { encoding: 'utf8' });
    assert.equal(run.status, 0, run.stderr);
    const palettes = JSON.parse(readFileSync(new URL('shared/themes/jam-palettes.json', root), 'utf8'));
    for (const { flavor, mode, accent, onAccent, text } of palettes) {
      const rgb = hex => [...Buffer.from(hex.slice(1), 'hex'), 255];
      const stem = `ThemeIcons/${flavor}-${mode}`;
      const ico = readFileSync(join(output, `${stem}.ico`));
      const png = readFileSync(join(output, `${stem}.png`));
      assert.equal(ico.readUInt16LE(2), 1, stem);
      assert.equal(ico.readUInt16LE(4), sizes.length, stem);
      for (const [index, size] of sizes.entries()) {
        const offset = 6 + index * 16;
        assert.equal(ico[offset] || 256, size);
        assert.equal(ico[offset + 1] || 256, size);
        const start = ico.readUInt32LE(offset + 12);
        const bytes = ico.subarray(start, start + ico.readUInt32LE(offset + 8));
        const pixel = pngPixels(bytes, size);
        const at = (x, y) => pixel(Math.floor(x * size / 104), Math.floor(y * size / 104));
        assert.equal(pixel(0, 0)[3], 0, stem);
        assert.deepEqual(at(16, 51), rgb(accent), `${stem}: accent tile at ${size}px`);
        assert.deepEqual(at(42, 57), rgb(text), `${stem}: legible label at ${size}px`);
        if (size >= 32) assert.deepEqual(at(52, 82), rgb(onAccent), `${stem}: jar at ${size}px`);
        if (size === 256) assert.deepEqual(bytes, png, `${stem}: title and taskbar art must match`);
      }
      for (const ext of ['ico', 'png']) {
        const file = `${stem}.${ext}`;
        assert.deepEqual(readFileSync(join(output, file)), readFileSync(new URL(`apps/windows/Music.App/Assets/${file}`, root)), `${file} is stale; regenerate it`);
      }
    }
  } finally { rmSync(output, { recursive: true, force: true }); }
});
