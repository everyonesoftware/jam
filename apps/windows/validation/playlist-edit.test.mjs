import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const read = name => readFileSync(new URL(`../Music.App/${name}`, import.meta.url), 'utf8');

test('Playlists has a native create button and empty details point back to Library', () => {
  const shell = read('Shell.xaml');
  const header = shell.slice(shell.indexOf('<Grid x:Name="PageHeader"'), shell.indexOf('x:Name="Notice"'));
  assert.doesNotMatch(header, /Grid.RowDefinitions/, 'the create action must not reserve a second header row');
  const heading = header.match(/<Grid HorizontalAlignment="Left"[^>]*>[\s\S]*?x:Name="PlaylistHeading"[\s\S]*?<\/Grid>/)?.[0] ?? '';
  const button = heading.match(/<Button\b[^>]*x:Name="NewPlaylistButton"[^>]*>([\s\S]*?)<\/Button>/);
  assert.ok(button && heading.indexOf('</ContentControl>') < button.index, 'the plus follows the heading as a sibling');
  assert.match(button[0], /Grid.Column="1"/);
  assert.doesNotMatch(heading, /ColumnSpacing=/, 'a collapsed plus must not consume heading width on other pages');
  assert.match(button[0], /Margin="4,0,0,0"/);
  assert.match(button[0], /AutomationProperties.Name="New Playlist"/);
  assert.match(button[0], /ToolTipService.ToolTip="New Playlist"/);
  assert.match(button[1].trim(), /^<SymbolIcon Symbol="Add"\s*\/>$/);
  const ui = read('MainWindow.Playlists.cs');
  assert.match(ui, /create.Visibility = page == "playlists" && client is not null \? Visibility.Visible : Visibility.Collapsed/);
  assert.match(ui, /C<Button>\("NewPlaylistButton"\).Click \+= async \(_, _\) =>\s*\{\s*if \(page == "playlists"\) await EditPlaylistAsync\(null, connectionLease\);/);
  assert.match(ui, /Title = source is null \? "New Playlist" : "Add to Playlist"/);
  assert.match(ui, /Content = "Browse Library"/);
  assert.match(ui, /NavigateAsync\("library"\)/);
});

test('playlist actions are wired to collection cards, song rows and every realized Queue song', () => {
  const main = read('MainWindow.cs');
  assert.match(main, /AddCollectionPlaylistAction\(outer, card.Value\)/);
  assert.match(read('MainWindow.Artists.cs'), /AddCollectionPlaylistAction\(panel, artist\)/);
  assert.match(read('MainWindow.Offline.cs'), /AddSongPlaylistAction\(row, song, owner, \(MenuFlyout\)actions.Flyout/);
  assert.match(main, /AddSongPlaylistAction\(row, song, connectionLease, valid: \(\) => ReferenceEquals\(entry.Queue, queue\)/);
  assert.match(main, /args.ItemContainer.ContextFlyout = row.ContextFlyout/);
  assert.match(read('MainWindow.Playlists.cs'), /new MenuFlyoutItem \{ Text = "Add to Playlist"/);
});

test('only creation opens a new detail; append refreshes without touching transport', () => {
  const ui = read('MainWindow.Playlists.cs');
  assert.match(ui, /if \(created\)[\s\S]*?OpenCollectionAsync\(confirmed.Playlist/);
  assert.match(ui, /detailIdentity == \("playlist", confirmed.Playlist.Id\)/);
  assert.doesNotMatch(ui, /StartQueue|SelectTrack|SavePlayback/);
});

test('the submitted draft owns the previewed source and can reload after failed revalidation', () => {
  const ui = read('MainWindow.Playlists.cs');
  assert.match(ui, /PlaylistEdit.ReadSourceAsync\(target, source, token\)/);
  assert.match(ui, /new PlaylistEdit\(target, ids,[^\n]*source\)/);
  assert.match(ui, /catch \(PlaylistSourceChangedException[\s\S]*?ids = null;[\s\S]*?retry.Visibility = Visibility.Visible/);
});

test('unconfirmed append removes stale playable detail and requires an exact read on retry', () => {
  const ui = read('MainWindow.Playlists.cs');
  assert.match(ui, /catch \(PlaylistWriteUncertainException[\s\S]*?InvalidatePlaylistDestination\(edit\?\.DestinationId\)/);
  assert.match(ui, /if \(edit\?\.Acknowledged == true\) InvalidatePlaylistDestination\(edit.DestinationId\)/);
  assert.match(ui, /void InvalidatePlaylistDestination[\s\S]*?RememberCollectionMembership\(identity, null\)[\s\S]*?browseGate.Cancel\(\)[\s\S]*?detailSongs = \[\];[\s\S]*?detailError = true;[\s\S]*?RenderDetail\(\)/);
  const main = read('MainWindow.cs');
  assert.match(main, /unverifiedPlaylistIds.Contains\(playlist.Id\)[\s\S]*?GetPlaylistContentsAsync\(playlist.Id, lease.Token\)[\s\S]*?browseGate.IsCurrent\(lease\)[\s\S]*?unverifiedPlaylistIds.Remove\(/);
  assert.match(ui, /Retry playlist[\s\S]*?OpenCollectionAsync\(playlist, remember: false\)/);
});
