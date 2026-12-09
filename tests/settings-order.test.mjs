import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

test('Windows Settings puts Theme between Updates and connection sections', () => {
  const shell = readFileSync(new URL('../apps/windows/Music.App/Shell.xaml', import.meta.url), 'utf8');
  const settings = shell.split('x:Name="SettingsPanel"')[1].split('</ScrollViewer>')[0];
  const headings = [...settings.matchAll(/<TextBlock Text="([^"]+)" FontSize="21"/g)].map(match => match[1]);
  assert.deepEqual(headings, ['Updates', 'Theme', 'Connection', 'Connection info']);
});

test('Android Settings gives music categories priority and puts app updates last', () => {
  const ui = '../android/app/src/main/java/com/everyonesoftware/audio/ui/';
  const app = readFileSync(new URL(`${ui}AudioScreens.kt`, import.meta.url), 'utf8');
  assert.ok(/Screen\.SETTINGS_UPDATES\s*->\s*SettingsScreen\(state, actions\)/.test(app),
    'the app should route the settings hierarchy through its own screen');
  const source = readFileSync(new URL(`${ui}SettingsScreens.kt`, import.meta.url), 'utf8');
  const overview = source.split('private fun SettingsOverview(')[1].split('\n@Composable')[0];
  const destinations = [...overview.matchAll(/category\(Screen\.(SETTINGS_\w+)/g)].map(match => match[1]);
  assert.deepEqual(destinations, ['SETTINGS_SERVERS', 'SETTINGS_STORAGE', 'SETTINGS_THEME', 'SETTINGS_UPDATES']);
});
