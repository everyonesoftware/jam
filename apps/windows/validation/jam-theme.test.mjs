import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';

const read = name => readFileSync(new URL(`../Music.App/${name}`, import.meta.url), 'utf8').replaceAll('\r\n', '\n');

test('native Theme card sits between Updates and Connection and embeds the shared palette', () => {
  const xaml = read('Shell.xaml');
  assert.match(xaml, /x:Name="UpdatesPanelHost"[\s\S]*?Text="Theme"[\s\S]*?<ComboBox\s+x:Name="ThemeFlavor"[\s\S]*?Text="Connection"/);
  assert.match(read('Music.App.csproj'), /<EmbeddedResource Include="\.\.\/\.\.\/\.\.\/shared\/themes\/jam-palettes\.json" LogicalName="Music\.App\.jam-palettes\.json"\s*\/>/);
});

test('Flavor is a labeled dropdown and Dark and Light remain separately visible', () => {
  const xaml = read('Shell.xaml');
  assert.match(xaml, /<ComboBox\s+x:Name="ThemeFlavor"[^>]*SelectionChangedTrigger="Committed"[^>]*AutomationProperties\.LabeledBy="\{Binding ElementName=FlavorLabel\}"/);
  assert.match(xaml, /<Grid\s+x:Name="ThemeModes"[^>]*AutomationProperties\.LabeledBy="\{Binding ElementName=AppearanceLabel\}"/);
  assert.doesNotMatch(xaml, /x:Name="ThemeChoices"/);
  const theme = read('MainWindow.Theme.cs');
  assert.match(theme, /new\[\] \{ "dark", "light" \}/);
  assert.match(theme, /button\.Checked \+= .*SelectJamTheme\(jamChoice with \{ Mode = mode \}\)/);
  assert.match(theme, /foreach \(string flavor in JamThemeChoice\.Flavors\)/);
  assert.match(theme, /picker\.SelectionChanged \+=[\s\S]*?SelectJamTheme\(jamChoice with \{ Flavor = flavor \}\)/);
  assert.match(theme, /picker\.SelectedItem = item;[\s\S]*?picker\.SelectionChanged \+=/);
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

test('the flavor picker leaves native contrast brush pairs intact and fixture preferences are isolated', () => {
  const theme = read('MainWindow.Theme.cs');
  assert.ok(!/picker\.Resources\["ComboBox/.test(theme), 'keep the native ComboBox theme resources');
  assert.match(theme, /if \(ThemePreferencePath is \{ \} path\) choice\.TrySave\(path\)/);
  const fixture = readFileSync(new URL('native/NativeAcceptance.cs', import.meta.url), 'utf8');
  assert.match(fixture, /string\.IsNullOrWhiteSpace\(directory\) \? null : Path\.Combine/);
});
