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
const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 104 104"><rect width="104" height="104" rx="24" fill="${backgroundHex}"/>${markup.join('')}</svg>\n`;
const require = createRequire(import.meta.url);
await initWasm(readFileSync(require.resolve('@resvg/resvg-wasm/index_bg.wasm')));
function png(size) {
  const renderer = new Resvg(svg, { fitTo: { mode: 'width', value: size } });
  const image = renderer.render();
  try { return Buffer.from(image.asPng()); }
  finally { image.free(); renderer.free(); }
}
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
const images = sizes.map(png);
const directory = Buffer.alloc(6 + sizes.length * 16);
directory.writeUInt16LE(1, 2); directory.writeUInt16LE(sizes.length, 4);
let position = directory.length;
for (const [index, size] of sizes.entries()) {
  const offset = 6 + index * 16;
  directory[offset] = directory[offset + 1] = size % 256;
  directory.writeUInt16LE(1, offset + 4); directory.writeUInt16LE(32, offset + 6);
  directory.writeUInt32LE(images[index].length, offset + 8); directory.writeUInt32LE(position, offset + 12);
  position += images[index].length;
}
mkdirSync(output, { recursive: true });
writeFileSync(resolve(output, 'Music.ico'), Buffer.concat([directory, ...images]));
writeFileSync(resolve(output, 'Music.png'), images.at(-1));
writeFileSync(resolve(output, 'Music.svg'), svg);
console.log(`Generated Jam branding: ${sizes.join(', ')}px ICO, 256px PNG, source SVG in ${output}`);
