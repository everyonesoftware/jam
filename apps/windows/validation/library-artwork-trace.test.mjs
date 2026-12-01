import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const source = name => readFileSync(new URL(`../Music.App/${name}`, import.meta.url), 'utf8').replaceAll('\r\n', '\n');

test('the shipping entry point starts and closes the opt-in Library trace', () => {
  const main = source('Program.cs').split('public sealed partial class MusicApplication')[0];
  assert.match(main, /LibraryArtworkTrace\.StartForLaunch\(\)/);
  assert.match(main, /finally\s*\{\s*LibraryArtworkTrace\.FinishLaunch\(\)/);
  assert.doesNotMatch(main, /#if MUSIC_NATIVE_ACCEPTANCE/);
});

test('Library timing follows catalog, browse and card realization, then the real cover loader', () => {
  const main = source('MainWindow.cs');
  assert.match(main, /CatalogAlbumsStarted[\s\S]*await target\.GetAlbumsAsync[\s\S]*CatalogAlbumsFinished/);
  assert.match(main, /CatalogPlaylistsStarted[\s\S]*await target\.GetPlaylistsAsync[\s\S]*CatalogPlaylistsFinished/);
  assert.match(main, /BrowseStarted[\s\S]*ArtistIndexStarted[\s\S]*await target\.GetArtistsAsync[\s\S]*ArtistIndexFinished[\s\S]*SongSearchStarted[\s\S]*await target\.SearchSongsAsync[\s\S]*SongSearchFinished[\s\S]*BrowseFinished/);
  const scope = source('MainWindow.LibraryShelves.cs');
  assert.match(main, /deferArtwork \? TraceLibraryCard\(card\.Value\)/);
  assert.match(scope, /image\.Loaded \+= async[\s\S]*CoverLoaded[\s\S]*artwork\.SetAsync\(image, artId, target, lifetime.Token, traceCard\)/);
  assert.match(scope, /image\.Unloaded[\s\S]*CoverUnloaded/);
  assert.match(source('MainWindow.Artists.cs'), /artwork\.SetAsync\(image, artist\.CoverArtId, target, active.Token, traceCard\)/);
  const loader = source('ArtworkLoader.cs');
  assert.match(loader, /CoverQueued[\s\S]*await slots\.WaitAsync\(token\)[\s\S]*CoverSlotAcquired[\s\S]*CoverDownloadStarted[\s\S]*client\.GetCoverArtAsync[\s\S]*ObserveDownloadAsync\(request, attempt\)[\s\S]*CoverDownloadResumed[\s\S]*CoverStreamStarted[\s\S]*writer\.StoreAsync\(\)[\s\S]*CoverDecodeStarted[\s\S]*ObserveDecodeAsync[\s\S]*image\.Source = bitmap;[\s\S]*CoverAssigned/);
  assert.match(loader, /finally \{ slots\.Release\(\); \}/);
  assert.match(loader, /catch \(OperationCanceledException\)[\s\S]*CoverCanceled/);
  assert.match(loader, /CoverFailed/);
});

test('the trace observes completion off the dispatcher and distinguishes cards in the viewport', () => {
  const trace = source('LibraryArtworkTrace.cs');
  assert.match(trace, /ObserveDownloadAsync[\s\S]*await request\.ConfigureAwait\(false\)[\s\S]*CoverDownloadFinished/);
  assert.match(trace, /ObserveDecodeAsync[\s\S]*await decode\.ConfigureAwait\(false\)[\s\S]*CoverDecodeFinished/);
  const shelves = source('MainWindow.LibraryShelves.cs');
  assert.match(shelves, /int viewport = CoverViewport\(element\);[\s\S]*CoverViewportSample, traceCard, viewport/);
  assert.match(shelves, /if \(!Sample\(\)\) element\.LayoutUpdated \+= AfterLayout/);
  assert.match(shelves, /element\.Unloaded [^\n]*element\.LayoutUpdated -= AfterLayout/);
  assert.match(shelves, /TransformToVisual\(null\)[\s\S]*ScrollView or ScrollViewer[\s\S]*Intersect/);
  assert.match(shelves, /artwork\.SetAsync\(image, artId, target, lifetime.Token, traceCard\);[\s\S]*?CoverDisplayReady/);
  assert.match(source('MainWindow.Artists.cs'), /portrait.Fill = new ImageBrush[^\n]*\n[^\n]*CoverDisplayReady[^\n]*CoverViewport\(panel\)/);
});
