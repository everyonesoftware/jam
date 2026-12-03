import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const flavors = ['strawberry', 'blackberry', 'blueberry', 'apricot', 'orange', 'apple'];
const roles = ['background', 'surface', 'raised', 'border', 'accent', 'onAccent', 'text', 'muted'];
const tokens = ['bg', 'surface', 'raised', 'border', 'accent', 'ink', 'text', 'muted'];
const read = path => readFileSync(new URL(path, import.meta.url), 'utf8');

function luminance(hex) {
  return hex.slice(1).match(/../g).map(channel => parseInt(channel, 16) / 255)
    .map(value => value <= .04045 ? value / 12.92 : ((value + .055) / 1.055) ** 2.4)
    .reduce((total, channel, index) => total + channel * [.2126, .7152, .0722][index], 0);
}

function contrast(a, b) {
  const [dark, light] = [luminance(a), luminance(b)].sort((a, b) => a - b);
  return (light + .05) / (dark + .05);
}

test('native theme catalog matches the approved mockup and keeps text legible in all 12 palettes', () => {
  const palettes = JSON.parse(read('../shared/themes/jam-palettes.json'));
  const mockup = read('../mockups/jam-themes/index.html');
  const expected = flavors.flatMap(flavor => ['dark', 'light'].map(mode => `${flavor}/${mode}`));
  assert.deepEqual(palettes.map(({ flavor, mode }) => `${flavor}/${mode}`), expected);
  assert.equal(new Set(palettes.map(palette => palette.background)).size, expected.length);
  const approved = new Map([...mockup.matchAll(/^(.*)\[data-palette="([a-z]+)"\] \{ (.*) \}$/gm)]
    .map(([, prefix, flavor, declaration]) => [`${flavor}/${prefix ? 'light' : 'dark'}`,
      Object.fromEntries([...declaration.matchAll(/--([a-z]+):(#\w{6});/g)].map(([, token, value]) => [token, value]))]));
  for (const palette of palettes) {
    const label = `${palette.flavor}/${palette.mode}`;
    assert.deepEqual(Object.keys(palette).sort(), ['flavor', 'mode', ...roles].sort(), label);
    roles.forEach((role, index) => {
      assert.match(palette[role], /^#[0-9a-f]{6}$/, `${label} ${role}`);
      assert.equal(palette[role], approved.get(label)?.[tokens[index]], `${label} ${role}`);
    });
    for (const surface of ['background', 'surface', 'raised']) {
      for (const text of ['text', 'muted', 'accent']) {
        assert.ok(contrast(palette[surface], palette[text]) >= 4.5, `${label}: ${text} on ${surface}`);
      }
    }
    assert.ok(contrast(palette.accent, palette.onAccent) >= 4.5, `${label}: accent button text`);
  }
});
