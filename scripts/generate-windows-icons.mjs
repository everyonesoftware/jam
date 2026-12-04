// Reuse Android's jar artwork; WASM keeps rasterization identical on each host.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';
import { initWasm, Resvg } from '@resvg/resvg-wasm';

const root = fileURLToPath(new URL('../', import.meta.url));
const args = process.argv.slice(2);
if (args.length && (args.length !== 2 || args[0] !== '--output-directory')) throw new Error('Usage: node scripts/generate-windows-icons.mjs [--output-directory PATH]');
const output = args.length ? resolve(args[1]) : resolve(root, 'apps/windows/Music.App/Assets');
const foreground = readFileSync(resolve(root, 'android/app/src/main/res/drawable/ic_audio_foreground.xml'), 'utf8');
const colors = readFileSync(resolve(root, 'android/app/src/main/res/values/icon_colors.xml'), 'utf8');
const backgroundHex = colors.match(/name="audio_icon_background">(#[0-9A-Fa-f]{6})</)?.[1];
const group = foreground.match(/<group\b[^>]*>([\s\S]*?)<\/group>/)?.[1]?.trim();
const paths = [...(group ?? '').matchAll(/<path\s+([^<>]+?)\s*\/>/g)];
if (!backgroundHex || !paths.length || group.replace(/<path\s+([^<>]+?)\s*\/>/g, '').trim()) throw new Error('Expected one group of Jam paths and an opaque background');
const attributes = { fillColor: 'fill', pathData: 'd', strokeColor: 'stroke', strokeWidth: 'stroke-width', strokeLineCap: 'stroke-linecap' };
const markup = paths.map(([, source]) => {
  const converted = {};
  for (const token of source.trim().split(/\s+(?=android:)/)) {
    const [, key, value] = token.match(/^android:(\w+)="([^"]+)"$/) ?? [];
    if (!Object.hasOwn(attributes, key) || Object.hasOwn(converted, attributes[key])) throw new Error(`Unsupported Android icon attribute: ${token}`);
    converted[attributes[key]] = value;
  }
  if (!converted.d || (!converted.fill && !converted.stroke)) throw new Error('Incomplete Android icon path');
  return `<path ${Object.entries({ fill: 'none', ...converted }).map(([key, value]) => `${key}="${value}"`).join(' ')}/>`;
});
// Android's group transform is launcher-mask padding, not part of the desktop tile.
const artwork = (background, paths) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 104 104"><rect width="104" height="104" rx="24" fill="${background}"/>${paths.join('')}</svg>\n`;
const svg = artwork(backgroundHex, markup);
const require = createRequire(import.meta.url);
await initWasm(readFileSync(require.resolve('@resvg/resvg-wasm/index_bg.wasm')));
function png(svg, size) {
  const renderer = new Resvg(svg, { fitTo: { mode: 'width', value: size } });
  const image = renderer.render();
  try { return Buffer.from(image.asPng()); }
  finally { image.free(); renderer.free(); }
}
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
function writeIcons(directoryPath, name, svg) {
  const images = sizes.map(size => png(svg, size));
  const directory = Buffer.alloc(6 + sizes.length * 16);
  directory.writeUInt16LE(1, 2); directory.writeUInt16LE(sizes.length, 4);
  let position = directory.length;
  for (const [index, size] of sizes.entries()) {
    const offset = 6 + index * 16;
    directory[offset] = directory[offset + 1] = size % 256;
    directory.writeUInt16LE(1, offset + 4); directory.writeUInt16LE(32, offset + 6);
    directory.writeUInt32LE(images[index].length, offset + 8);
    directory.writeUInt32LE(position, offset + 12);
    position += images[index].length;
  }
  mkdirSync(directoryPath, { recursive: true });
  writeFileSync(resolve(directoryPath, `${name}.ico`), Buffer.concat([directory, ...images]));
  writeFileSync(resolve(directoryPath, `${name}.png`), images.at(-1));
}
writeIcons(output, 'Music', svg);
writeFileSync(resolve(output, 'Music.svg'), svg);

const palettes = JSON.parse(readFileSync(resolve(root, 'shared/themes/jam-palettes.json'), 'utf8'));
for (const { flavor, mode, accent, onAccent, text } of palettes) {
  // Keep the jar silhouette and label. Use a dark/light ink for the jar and
  // note, with the palette's contrasting text color for the lid and label.
  const recolor = { '#FFF0C9': text, '#F99197': onAccent, [backgroundHex]: onAccent, '#F9AB78': onAccent };
  const paths = markup.map(path => path.replace(/(fill|stroke)="(#[\dA-Fa-f]{6})"/g, (_, attr, color) => {
    if (!Object.hasOwn(recolor, color)) throw new Error(`Unmapped Jam artwork color: ${color}`);
    return `${attr}="${recolor[color]}"`;
  }));
  writeIcons(resolve(output, 'ThemeIcons'), `${flavor}-${mode}`, artwork(accent, paths));
}
console.log(`Generated Jam branding and ${palettes.length} theme icon pairs in ${output}`);
