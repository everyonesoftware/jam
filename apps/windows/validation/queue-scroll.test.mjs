import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const shell = readFileSync(new URL('../Music.App/Shell.xaml', import.meta.url), 'utf8');

test('all three queue header rows live outside their native song lists', () => {
  const pane = shell.split('x:Name="QueuePane"')[1].split('Grid.Row="2" Background=')[0];
  const headers = [...pane.matchAll(/<Button\b[^>]*x:Name="(PlayedJump|NowPlayingJump|UpNextJump)"[^>]*Style="\{StaticResource QueueJumpStyle\}"/g)];
  assert.deepEqual(headers.map(m => m[1]), ['PlayedJump', 'NowPlayingJump', 'UpNextJump']);
  assert.doesNotMatch(shell, /PlayedChevron|PlayedDisclosureStyle/);
  for (const [jump, list] of [['PlayedJump', 'PlayedList'], ['NowPlayingJump', 'CurrentQueueList'], ['UpNextJump', 'QueueList']]) {
    assert.ok(pane.indexOf(`x:Name="${jump}"`) < pane.indexOf(`x:Name="${list}"`));
  }
  assert.match(pane, /x:Name="PlayedCount"[\s\S]*?<\/Button>\s*<ToggleButton[^>]*x:Name="RepeatQueueButton"/);
  assert.match(pane, /x:Name="UpNextCount"[\s\S]*?<\/Button>\s*<Button[^>]*x:Name="QueueShuffle"/);
});
