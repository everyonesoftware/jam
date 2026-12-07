import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
const app = new URL('../Music.App/', import.meta.url);
const read = name => readFileSync(new URL(name, app), 'utf8');
const main = read('MainWindow.cs');
const shell = read('Shell.xaml');
const file = new URL('MainWindow.Ratings.cs', app);

test('Songs and collection tracks share the rating column with the list row renderer', () => {
  assert.equal((main.match(/"#", "Title \/ artist", "Album", "Rating", "Time"/g) ?? []).length, 2);
  assert.match(main, /Grid\.SetColumn\(rating, 3\); grid\.Children\.Add\(rating\)/);
  assert.match(main, /Grid\.SetColumn\(duration, showRatings \? 4 : 3\)/);
});

test('native compact entry points use the same account-bound rating path', () => {
  assert.match(main, /CreateCompactRating\(song, connectionLease, HorizontalAlignment.Right\)/);
  assert.match(main, /CreateCompactRating\(song, owner\)/);
  assert.ok(existsSync(file), 'missing shared rating integration');
  const body = read('MainWindow.Ratings.cs');
  assert.match(body, /ShowRatingPicker\(button, song, owner\)/);
  assert.match(body, /new SongRatingSession\(target\.RateSongAsync, target\.GetSongRatingAsync\)/);
  assert.match(body, /connectionGate\.IsCurrent\(owner\)/);
  assert.match(main, /queue\.Select\(ApplyConfirmedRating\)/);
});

test('player rating and duration share a trailing edge across the two footer rows', () => {
  const [transport, timeline] = shell.split('x:Name="PlayerSeekRow"');
  assert.doesNotMatch(transport, /x:Name="PlayerRating(?:Host|Button)"/);
  assert.match(timeline, /x:Name="PlayerTimeline"[\s\S]*?<ContentControl Grid.ColumnSpan="3" x:Name="PlayerRatingHost"[^>]*HorizontalAlignment="Right"/);
  assert.match(timeline, /<Button Grid.ColumnSpan="3" x:Name="PlayerRatingButton"[^>]*HorizontalContentAlignment="Right"[^>]*HorizontalAlignment="Right"/);
  assert.match(timeline, /<TextBlock Grid.Row="1" Grid.Column="2" x:Name="DurationText"[^>]*HorizontalAlignment="Right"/);
});

test('compact footer reuses the native rating picker with a current-song guard', () => {
  const body = read('MainWindow.Ratings.cs');
  assert.match(body, /C<Button>\("PlayerRatingButton"\)\.Click/);
  assert.match(body, /SongRatingView\.UpdateTrigger\(C<Button>\("PlayerRatingButton"\), song, rating, enabled\)/);
  assert.match(body, /ShowRatingPicker\(button, song, connectionLease, FlyoutPlacementMode.Top, version\)/);
  const picker = body.slice(body.indexOf('private void ShowRatingPicker('), body.indexOf('private void RefreshRatingViews('));
  assert.match(picker, /SongRatingView\.CreatePicker[\s\S]*playerVersion is long version[\s\S]*version != playbackVersion[\s\S]*queue\[queueIndex\]\.Id != song\.Id[\s\S]*ChangeRatingAsync\(song, rating, owner\)/);
});

test('the window minimum respects the footer layout at the current DPI', () => {
  const controls = read('MainWindow.PlayerControls.cs');
  assert.match(controls, /int minimum = frame \+ \(int\)Math\.Ceiling\(clientWidth \* xamlRoot\.RasterizationScale\)[\s\S]*presenter\.PreferredMinimumWidth = minimum/);
});

test('player stars are created once, show confirmed ratings, and resolve the current song on activation', () => {
  const body = read('MainWindow.Ratings.cs');
  assert.match(body, /C<ContentControl>\("PlayerRatingHost"\)\.Content = SongRatingView\.CreateInline/);
  assert.match(body, /queueIndex >= 0 && queueIndex < queue\.Count\)\s*_ = ChangeRatingAsync\(queue\[queueIndex\], rating, connectionLease\)/);
  assert.match(body, /previewOnHover: false/);
  assert.match(body, /captureClear: CapturePlayerRatingClear/);
  assert.match(body, /var owner = connectionLease;\s*long version = playbackVersion;[\s\S]*?version == playbackVersion/);
  assert.match(body, /queue\[queueIndex\]\.Id == song\.Id[\s\S]*?ChangeRatingAsync\(song, 0, owner\)/);
  assert.match(body, /int rating = song is null \? 0 : GetRating\(song, connectionLease\)/);
  assert.match(body, /refreshPlayerRating\(rating, enabled\)/);
  assert.match(shell, /x:Name="QueueButton"[^>]*AutomationProperties.Name="Queue"/);
  assert.match(read('MainWindow.PlayerControls.cs'), /QueueButtonLabel[\s\S]*?PlayerComposition[\s\S]*?composition\.SizeChanged[\s\S]*?queueLabel\.Visibility[\s\S]*?leading\.MaxWidth/);
});

test('now-playing metadata fills the space up to Previous before trimming', () => {
  assert.match(shell, /x:Name="PlayerTransportRow"[^>]*>\s*<Grid\.ColumnDefinitions>[\s\S]*?<\/Grid\.ColumnDefinitions>\s*<Grid\b[^>]*>\s*<Grid\.ColumnDefinitions>\s*<ColumnDefinition Width="\*"\/>\s*<ColumnDefinition Width="Auto"\/>\s*<\/Grid\.ColumnDefinitions>\s*<Grid x:Name="PlayerMetadata"[\s\S]*?<\/Grid>\s*<Button Grid.Column="1" x:Name="PreviousButton"/);
  const row = shell.match(/<Grid x:Name="PlayerMetadata"([\s\S]*?)<Button Grid.Column="1" x:Name="PreviousButton"/)?.[1];
  assert.ok(row, 'missing now-playing artwork and metadata row');
  const columns = Array.from(row.split("</Grid.ColumnDefinitions>")[0].matchAll(/<ColumnDefinition\b[^>]*\bWidth="([^"]+)"/g), match => match[1]);
  assert.deepEqual(columns, ['48', '*'], 'track text must take only the space left after artwork');
  assert.doesNotMatch(row, /MaxWidth=|TextWrapping="Wrap/);
  for (const name of ['TrackTitle', 'TrackArtist']) {
    assert.match(row, new RegExp(`<TextBlock x:Name="${name}"[^>]*TextTrimming="CharacterEllipsis"`));
  }
  assert.doesNotMatch(row, /PlayerRatingHost|PlayerRatingButton/);
});

test('ratings are opted into only for Songs and playlist details', () => {
  assert.match(main, /AddSongs\(section,[^\n]+showRatings: page == "songs"/);
  assert.match(main, /SongRow\(item\.Song,[^\n]+showRatings: detailIdentity\.Kind == "playlist"/);
  assert.match(main, /bool showRatings = false/);
  assert.doesNotMatch(read('MainWindow.Offline.cs'), /showRatings:/);
});

test('pending writes disable every rating surface and the displayed rating can be picked after an uncertain write', () => {
  const body = read('MainWindow.Ratings.cs');
  assert.match(body, /RatingAvailable\(RequestGate\.Lease owner\) => [^;]+!ratingWritePending/);
  assert.match(body, /paint\(GetRating\(song, owner\), RatingAvailable\(owner\)\)/);
  assert.match(body, /song is not null && RatingAvailable\(connectionLease\)/);
  assert.doesNotMatch(body, /state\.Get\(song\) == rating/);
  assert.match(body, /await state\.SetAsync\(song, rating, owner\.Token\)/);
});

test('confirmed song ratings update silently while failures still show an error', () => {
  const body = read('MainWindow.Ratings.cs');
  assert.doesNotMatch(body, /InfoBarSeverity\.Success|\.ActionButton\s*=/);
  assert.match(shell, /<InfoBar\b[^>]*x:Name="RatingNotice"[^>]*Severity="Error"[^>]*IsOpen="False"/);
  const change = body.slice(body.indexOf('private async Task ChangeRatingAsync'), body.indexOf('private bool OwnsRatingResult'));
  const [success, , failure] = change.split('catch');
  assert.match(success, /SavePlayback\(\)/);
  assert.doesNotMatch(success, /IsOpen\s*=\s*true/);
  assert.match(failure, /Could not confirm the rating[^\n]+\n\s*notice\.IsOpen = true/);
  assert.match(change, /finally[\s\S]*RefreshRatingViews\(\)/);
});
