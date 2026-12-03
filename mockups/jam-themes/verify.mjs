import assert from 'node:assert/strict';
import { join } from 'node:path';
import { chromium } from 'playwright';

const preview = process.argv[2] || new URL('./index.html', import.meta.url).href;
const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
const themes = ['Strawberry', 'Blackberry', 'Blueberry', 'Apricot', 'Orange', 'Apple'];
const rgb = value => value.match(/\d+/g).map(Number);
function luminance(value) {
  return rgb(value).map(n => n / 255).map(n => n <= .04045 ? n / 12.92 : ((n + .055) / 1.055) ** 2.4)
    .reduce((sum, component, i) => sum + component * [.2126, .7152, .0722][i], 0);
}
function contrast([a, b]) {
  const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (light + .05) / (dark + .05);
}
try {
  for (const width of [1040, 721, 720, 390, 320]) {
    const page = await browser.newPage({ viewport: { width, height: 960 } });
    const errors = [];
    const requests = [];
    page.on('pageerror', error => errors.push(error));
    page.on('request', request => requests.push(request.url()));
    await page.goto(preview);
    await page.locator('#theme-title').waitFor();
    assert.equal(await page.getByRole('radio', { name: 'Strawberry' }).isChecked(), true);
    assert.equal(await page.locator('#app').getAttribute('data-palette'), 'strawberry');
    assert.equal(await page.locator('#app').getAttribute('data-mode'), 'dark');
    assert.equal(await page.getByRole('radio', { name: 'Dark' }).isChecked(), true);
    assert.equal(await page.getByRole('radio').count(), themes.length + 2);
    assert.equal(await page.getByRole('radio', { name: 'Original', exact: true }).count(), 0);
    const backgrounds = new Set();
    for (const [theme, mode] of themes.flatMap(theme => ['dark', 'light'].map(mode => [theme, mode]))) {
      await page.locator(`label[for=${theme.toLowerCase()}]`).click();
      await page.locator(`label[for=mode-${mode}]`).click();
      assert.equal(await page.getByRole('radio', { name: theme }).isChecked(), true);
      const styles = await page.evaluate(() => {
        const app = document.querySelector('#app');
        const play = document.querySelector('.play');
        const player = document.querySelector('.player');
        const colors = node => [getComputedStyle(node).backgroundColor, getComputedStyle(node).color];
        const background = colors(app)[0];
        return {
          theme: app.dataset.palette, mode: app.dataset.mode, background,
          swatch: colors(document.querySelector(`.swatch[data-palette="${app.dataset.palette}"]`))[0],
          sample: colors(document.querySelector(`.sample[data-palette="${app.dataset.palette}"][data-mode="${app.dataset.mode}"]`))[0],
          pairs: [colors(app), colors(play), colors(player), [colors(player)[0], getComputedStyle(document.querySelector('.times')).color], [background, getComputedStyle(document.querySelector('.theme-help')).color]],
          fits: document.documentElement.scrollWidth === document.documentElement.clientWidth &&
            Array.from(document.querySelectorAll('.name')).every(node => node.scrollWidth <= node.clientWidth),
        };
      });
      assert.equal(styles.theme, theme.toLowerCase());
      assert.equal(styles.mode, mode);
      assert.equal(styles.swatch, styles.background);
      assert.equal(styles.sample, styles.background);
      assert.equal(luminance(styles.background) < .22, mode === 'dark');
      assert.ok(styles.fits, `${theme} overflows at ${width}px`);
      for (const pair of styles.pairs) assert.ok(contrast(pair) >= 4.5, `${theme} contrast: ${pair}`);
      backgrounds.add(styles.background);
    }
    assert.equal(backgrounds.size, themes.length * 2);
    await page.getByRole('radio', { name: 'Apple' }).focus();
    await page.keyboard.press('ArrowLeft');
    assert.equal(await page.getByRole('radio', { name: 'Orange' }).isChecked(), true);
    assert.equal(await page.locator('#app').getAttribute('data-palette'), 'orange');
    assert.equal(await page.locator('#app').getAttribute('data-mode'), 'light');
    await page.getByRole('radio', { name: 'Light' }).focus();
    await page.keyboard.press('ArrowLeft');
    assert.equal(await page.locator('#app').getAttribute('data-mode'), 'dark');
    assert.equal(await page.locator('#app').getAttribute('data-palette'), 'orange');
    if (width === 1040 && process.env.JAM_THEME_CAPTURE) {
      await page.locator('.comparison').screenshot({ path: join(process.env.JAM_THEME_CAPTURE, 'jam-dark-and-light.png') });
    }
    assert.deepEqual(errors, []);
    assert.ok(requests.every(url => url === preview), `Unexpected resource: ${requests.join(', ')}`);
    await page.close();
  }
  console.log(`${themes.length * 2} palettes verified at five viewport widths, with Dark Strawberry as the default, independent mode and flavor selection, keyboard navigation, and contrast: ${preview}`);
} finally {
  await browser.close();
}
