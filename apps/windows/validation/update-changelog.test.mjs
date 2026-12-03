import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const read = file => readFileSync(new URL(file, import.meta.url), 'utf8').replaceAll('\r\n', '\n');
const shell = read('../Music.App/Shell.xaml');
const panel = read('../Music.App/WindowsUpdatesPanel.cs');
const backend = read('../Music.App/WindowsUpdateBackend.cs');
const client = read('../Music.App/WindowsChangelogClient.cs');
test('Windows update offer keeps collapsed notes and nested commit details', () => {
  assert.match(shell, /<Expander[^>]*x:Name="UpdateChangelog"[^>]*IsExpanded="False"/);
  assert.match(panel, /if \(shownOffer != state.Version\) changelog.IsExpanded = false;/);
  assert.match(panel, /FindName\("UpdateChangelog"\)[\s\S]+FindName\("RetryChangelogButton"\)[\s\S]+FindName\("ChangelogParkingHost"\)\)\.Content = null;/);
  assert.match(panel, /panel.Render\([\s\S]*?changelog: changelog\)/);
  assert.match(shell, /x:Name="RetryChangelogButton"/);
  assert.match(panel, /new Expander\s*\{[^}]*Header = "Commit details"/s);
  assert.doesNotMatch(panel, /ReleaseNotesMarkdown|ReleaseNotesHtml/);
});
test('notes are delivered with check status; disclosure cannot start network work', () => {
  assert.match(panel, /notes\.SetOffer\(state.Version, state.Changelog\)/);
  assert.match(panel, /new WindowsChangelogController\(\)/);
  assert.doesNotMatch(panel, /WindowsChangelogClient|ChangelogExpanding|notes\.LoadAsync|Assembly.GetExecutingAssembly/);
  assert.match(panel, /RetryNotesClicked[^\n]*await controller.CheckAsync\(\)/);
  assert.match(panel, /retryNotes.IsEnabled = state.Phase == WindowsUpdatePhase.Available/);
  assert.match(panel, /retryNotes.Visibility = notes.Phase == WindowsChangelogPhase.Unavailable/);
  assert.match(panel, /notes\.Dispose\(\)/);
  assert.match(backend, /var target = update\.TargetFullRelease;/);
  assert.match(backend, /var changelog = source\.GetChangelog\(CurrentVersion, target\);\s*offered = update;\s*Changelog = changelog;/);
  assert.match(backend, /new PackageUpdateManager\(source,/);
  assert.match(backend, /: UpdateManager\(source, options, locator\)/);
  assert.doesNotMatch(client, /HttpClient|compare\/|commits\/|IsRelevant|Regex.Replace/);
});
test('initial status and retry copy describe a new update check, not disclosure fetching', () => {
  assert.match(shell, /x:Name="ChangelogStatus" Text="Check for updates to load changes\."/);
  assert.match(shell, /x:Name="RetryChangelogButton" Content="Check again"/);
  assert.doesNotMatch(panel, /Expand to load changes/);
});
test('commit details use one native compare link and individual commit links with full GitHub identities', () => {
  assert.match(panel, /details\.Children\.Add\(CommitLink\(\$"\{changes\.BaseRevision\[\.\.7\]\}…\{changes\.HeadRevision\[\.\.7\]\}"/);
  assert.match(panel, /\$"https:\/\/github\.com\/everyonesoftware\/music\/compare\/\{changes\.BaseRevision\}\.\.\.\{changes\.HeadRevision\}"/);
  assert.match(panel, /CommitLink\(commit\.Sha\[\.\.7\],\s*\$"https:\/\/github\.com\/everyonesoftware\/music\/commit\/\{commit\.Sha\}"/);
  assert.match(panel, /var subject = NoteText\(commit\.Subject\)/);
  assert.match(panel, /row\.Children\.Add\(subject\)/);
  assert.match(panel, /new Grid \{ ColumnSpacing = 9 \}/);
  assert.match(panel, /ColumnDefinition \{ Width = GridLength\.Auto \}/);
  assert.match(panel, /Grid\.SetColumn\(subject, 1\)/);
  assert.match(panel, /private HyperlinkButton CommitLink\(/);
  assert.match(panel, /NavigateUri = new Uri\(uri\)/);
  assert.match(panel, /Content = text/);
  assert.match(panel, /AutomationProperties\.SetName\(link, accessibleName\)/);
  assert.match(panel, /ToolTipService\.SetToolTip\(link, accessibleName\)/);
  assert.match(panel, /Compare source range.*on GitHub \(opens in your browser\)/);
  assert.match(panel, /View commit.*on GitHub \(opens in your browser\)/);
  // NavigateUri delegates activation to the native keyboard-accessible hyperlink.
  // Merely constructing/reopening either disclosure must never launch or fetch.
  assert.doesNotMatch(panel, /LaunchUriAsync|HttpClient|Process\.Start|\.Click\s*\+=.*[Ll]ink|\.Expanding\s*\+=/);
});
test('commit links use scoped live palette brushes with native hover and keyboard focus', () => {
  const resources = shell.match(/<StackPanel x:Name="ChangelogContent"[^>]*>\s*<StackPanel.Resources>([\s\S]*?)<\/StackPanel.Resources>/)?.[1] ?? '';
  assert.ok(resources, 'link resources must be scoped to the changelog, not all shell links');
  const style = resources.match(/<Style x:Key="CommitLinkStyle" TargetType="HyperlinkButton">([\s\S]*?)<\/Style>/)?.[1] ?? '';
  for (const [property, value] of [
    ['FontFamily', 'Consolas'], ['FontSize', '14'], ['CornerRadius', '4'],
    ['BorderThickness', '1'], ['Padding', '6,0'], ['MinWidth', '0'], ['MinHeight', '24'],
    ['HorizontalAlignment', 'Left'], ['VerticalAlignment', 'Top'],
    ['IsTabStop', 'True'], ['UseSystemFocusVisuals', 'True'],
    ['Background', '{StaticResource JamSurface}'],
    ['BorderBrush', '{StaticResource SettingsCardBorder}'],
    ['Foreground', '{StaticResource JamLinkText}'],
  ]) assert.ok(style.includes(`Property="${property}" Value="${value}"`), `${property} = ${value}`);
  assert.doesNotMatch(style, /Property="Template"/); // Keep pinned native hyperlink semantics and states.
  assert.match(panel, /"PointerOver", "Pressed", "Disabled"/);
  for (const [part, disabled, active] of [['Background', 'Surface', 'LinkInteractionBackground'], ['Foreground', 'DisabledText', 'LinkInteractionText'], ['BorderBrush', 'Border', 'LinkInteractionBorder']]) {
    assert.ok(panel.includes(`link.Resources["HyperlinkButton${part}" + state] = disabled ? JamThemeBrushes.${disabled} : JamThemeBrushes.${active}`), part);
  }
  const brushes = readFileSync(new URL('../Music.App/JamThemeBrushes.cs', import.meta.url), 'utf8');
  assert.match(brushes, /Map\(LinkText, "JamLinkText"\)/);
  assert.match(brushes, /LinkText.Color = highContrast \? SystemColor\(SystemRole.Hotlight\)/);
  assert.match(brushes, /LinkInteractionBackground.Color = highContrast \? Fill.Color/);
  assert.match(brushes, /LinkInteractionText.Color = highContrast \? OnAccent.Color/);
  assert.match(brushes, /Fill.Color = highContrast \? SystemColor\(SystemRole.Highlight\)/);
  assert.match(brushes, /OnAccent.Color = highContrast \? SystemColor\(SystemRole.HighlightText\)/);
  assert.match(panel, /Style = \(Style\)notesContent.Resources\["CommitLinkStyle"\]/);
});
