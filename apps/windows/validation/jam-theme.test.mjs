import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';

const read = name => readFileSync(new URL(`../Music.App/${name}`, import.meta.url), 'utf8').replaceAll('\r\n', '\n');

test('native Theme card sits between Updates and Connection and embeds the shared palette', () => {
  const xaml = read('Shell.xaml');
  assert.match(xaml, /x:Name="UpdatesPanelHost"[\s\S]*?Text="Theme"[\s\S]*?x:Name="ThemeChoices"[\s\S]*?Text="Connection"/);
  assert.match(read('Music.App.csproj'), /<EmbeddedResource Include="\.\.\/\.\.\/\.\.\/shared\/themes\/jam-palettes\.json" LogicalName="Music\.App\.jam-palettes\.json"\s*\/>/);
});

test('changing a Jam choice updates existing brushes and native mode without rerouting or touching playback', () => {
  assert.doesNotMatch(read('Shell.xaml'), /#[a-f\d]{6,8}["']/i);
  const theme = read('MainWindow.Theme.cs');
  assert.match(theme, /ThemeSettings\.CreateForWindowId\(AppWindow\.Id\)/);
  assert.match(theme, /\.Changed -=/);
  assert.match(theme, /root\.RequestedTheme =/);
  assert.match(read('JamThemeBrushes.cs'), /\.Color =/);
  assert.doesNotMatch(theme, /NavigateAsync|RenderQueue|SelectTrack|ShowError|XamlReader/);
});
