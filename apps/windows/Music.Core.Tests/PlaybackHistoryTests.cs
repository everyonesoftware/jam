using Music.Core;
using Xunit;

namespace Music.Core.Tests;

public sealed class PlaybackHistoryTests
{
    [Fact]
    public void Repeat_song_replays_the_current_occurrence_without_consuming_the_pending_queue()
    {
        var order = new PlaybackOrder(3, 0, false, false, new Random(1));
        Assert.True(order.ShufflePending());
        var pending = order.RemainingOrder.ToArray();
        order.ConfigureRepeat(RepeatMode.Song);
        order.MarkStarted();
        Assert.Equal(0, order.CompleteCurrent());
        Assert.Equal(pending, order.RemainingOrder);
        Assert.Equal(pending, order.Upcoming(3));
        Assert.Equal(0, Assert.Single(order.Played).Index);
        order.MarkStarted();
        Assert.Equal(pending[0], order.MoveNext());
        Assert.Equal(0, Assert.Single(order.Played).Index);
        Assert.Equal(pending.Skip(1), order.RemainingOrder);
    }

    [Theory]
    [InlineData(RepeatMode.Song)]
    [InlineData(RepeatMode.Off)]
    public void Repeated_song_visits_do_not_change_previous_and_forward_navigation(RepeatMode modeAfterLoop)
    {
        var order = new PlaybackOrder(3, 0, false, false);
        order.MarkStarted();
        Assert.Equal(1, order.MoveNext());
        order.ConfigureRepeat(RepeatMode.Song);
        for (int visit = 0; visit < 2; visit++)
        {
            order.MarkStarted();
            Assert.Equal(1, order.CompleteCurrent());
        }
        Assert.Equal(new[] { 0, 1 }, order.Played.Select(visit => visit.Index));
        order.ConfigureRepeat(modeAfterLoop);
        Assert.Equal(0, order.MovePrevious());
        Assert.Equal(1, order.MoveNext());
        Assert.Equal(2, order.MoveNext());
    }

    [Fact]
    public void Song_repeat_takes_precedence_only_on_completion_and_can_be_cleared_independently()
    {
        var order = new PlaybackOrder(2, 1, false, true);
        order.ConfigureRepeat(RepeatMode.Queue | RepeatMode.Song);
        Assert.Equal(1, order.CompleteCurrent());
        Assert.Equal(new[] { 0 }, order.Upcoming(1));
        Assert.Equal(0, order.MoveNext());
        Assert.Equal(0, order.CompleteCurrent());
        order.ConfigureRepeat(RepeatMode.Queue);
        Assert.Equal(1, order.CompleteCurrent());
        Assert.Equal(0, order.CompleteCurrent());
    }

    [Fact]
    public void Played_keeps_one_recent_row_per_song_without_repeat_loops_eviction()
    {
        var first = new Song("a", "First", "Artist", "Album", null, 100);
        var second = first with { Id = "b" }; // Same metadata does not make it the same song.
        var queue = new[] { first, second, first with { Title = "First (duplicate row)" } };
        var order = PlaybackOrder.Restore(new PlaybackSnapshot("home", queue, 0, 0, false, true));
        order.MarkStarted(); Assert.Equal(1, order.MoveNext());
        order.MarkStarted(); Assert.Equal(2, order.MoveNext());
        order.ConfigureRepeat(RepeatMode.Song);
        for (var i = 0; i < 105; i++)
        {
            order.MarkStarted();
            Assert.Equal(2, order.CompleteCurrent());
        }
        Assert.Equal(new[] { 1, 2 }, order.Played.Select(visit => visit.Index));
        order.MarkStarted();
        order.Finish();
        Assert.Equal(new[] { 1, 2 }, order.Played.Select(visit => visit.Index));
        Assert.True(order.SelectPlayed(order.Played[^1].Id)); // The row targets the latest occurrence.
        Assert.Equal(2, order.Current);
        Assert.Equal(1, Assert.Single(order.Played).Index);
    }

    [Fact]
    public async Task Native_start_evidence_is_bound_to_source_and_visit_not_current_index()
    {
        var order = new PlaybackOrder(2, 0, false, true);
        var replacedSource = order.CaptureStartEvidence();
        var activeSource = order.CaptureStartEvidence();
        await Task.Run(replacedSource);
        order.MoveNext();
        Assert.Empty(order.Played);
        await Task.Run(activeSource); // Visit 0 already departed without starting.
        order.MoveNext(); // Returns to numeric index 0, but a different visit.
        order.MoveNext();
        Assert.Empty(order.Played);
    }

    [Fact]
    public async Task Native_start_before_departure_survives_handoff_and_finished_callbacks_cannot_restart()
    {
        var order = new PlaybackOrder(2, 0, false, false);
        var observed = order.CaptureStartEvidence();
        await Task.Run(observed);
        order.CaptureStartEvidence(); // Same visit's replacement source preserves evidence.
        order.MoveNext();
        Assert.Equal(new[] { 0 }, order.Played.Select(x => x.Index));
        var final = order.CaptureStartEvidence();
        await Task.Run(final);
        order.Finish();
        await Task.Run(final);
        order.Select(1); // Explicit paused replay is not another actual start.
        order.Finish();
        Assert.Equal(new[] { 0, 1 }, order.Played.Select(x => x.Index));
    }

    [Fact]
    public void Large_ordered_collection_retains_all_remaining_occurrences()
    {
        var order = new PlaybackOrder(602, 2, false, false);
        Assert.Equal(Enumerable.Range(3, 599), order.Upcoming(602));
        Assert.Equal(3, order.MoveNext());
    }

    [Fact]
    public void Unstarted_selection_is_not_previous_history()
    {
        var order = new PlaybackOrder(9, 2, false, false);
        order.Select(7);
        Assert.Equal(6, order.MovePrevious());
    }

    [Fact]
    public void Collection_middle_start_skips_and_failed_selection_never_invent_played_prefix()
    {
        var order = new PlaybackOrder(9, 2, false, false);
        Assert.Empty(order.Played);
        order.MarkStarted();
        Assert.Empty(order.Played); // Current is not yet a past song.
        order.Select(7);
        Assert.Equal(new[] { 2 }, order.Played.Select(x => x.Index));
        order.Select(8); // 7 never started.
        Assert.Equal(new[] { 2 }, order.Played.Select(x => x.Index));
        Assert.Equal(2, order.MovePrevious());
        Assert.Empty(order.Played);
    }

    [Fact]
    public void Paused_restoration_and_same_occurrence_handoffs_have_no_phantom_history()
    {
        var order = new PlaybackOrder(4, 2, false, false);
        order.Select(2); order.Select(2);
        Assert.Empty(order.Played);
        order.MarkStarted(); order.MarkStarted();
        order.Select(2); order.MarkStarted(); // Reconnect/local handoff.
        order.Select(3);
        Assert.Single(order.Played);
        Assert.Equal(2, order.Played[0].Index);
    }

    [Fact]
    public void Fallback_previous_does_not_manufacture_listening_evidence()
    {
        var order = new PlaybackOrder(5, 3, false, false);
        Assert.Equal(2, order.MovePrevious());
        Assert.Equal(1, order.MovePrevious());
        Assert.Empty(order.Played);
        Assert.Equal(2, order.MoveNext());
        Assert.Empty(order.Played);
    }

    [Fact]
    public void Played_selection_uses_latest_visit_identity_and_rejects_a_stale_row()
    {
        var order = new PlaybackOrder(4, 0, false, true);
        order.MarkStarted(); order.Select(2);
        var stale = order.Played[0];
        order.MarkStarted(); order.Select(0);
        order.MarkStarted(); order.Select(3);
        var selected = order.Played[^1];
        Assert.Equal(new[] { 2, 0 }, order.Played.Select(x => x.Index));
        Assert.False(order.SelectPlayed(stale.Id));
        Assert.True(order.SelectPlayed(selected.Id));
        Assert.Equal(2, Assert.Single(order.Played).Index);
        Assert.False(order.SelectPlayed(selected.Id)); // Stale row cannot select again.
        order.MarkStarted(); order.Select(1);
        Assert.Equal(new[] { 2, 0 }, order.Played.Select(x => x.Index));
        Assert.NotEqual(selected.Id, order.Played[^1].Id);
    }

    [Fact]
    public void Selecting_a_past_visit_of_current_occurrence_starts_a_fresh_visit()
    {
        var order = new PlaybackOrder(1, 0, false, true);
        order.MarkStarted(); order.MoveNext(); order.MarkStarted();
        long past = order.Played[0].Id;
        Assert.True(order.SelectPlayed(past));
        Assert.Single(order.Played); // Archive the actually playing visit, not the selected past event.
        Assert.NotEqual(past, order.Played[0].Id);
        order.Finish();
        Assert.Single(order.Played); // The replacement selection has not started.
    }

    [Fact]
    public void End_records_only_a_started_final_song_once_and_restart_is_a_new_visit()
    {
        var order = new PlaybackOrder(3, 2, false, false);
        order.Finish(); Assert.Empty(order.Played);
        Assert.True(order.Ended);
        order.Select(2); order.MarkStarted(); order.Finish(); order.Finish();
        Assert.Single(order.Played);
        Assert.True(order.Ended);
        Assert.Empty(order.Upcoming(5));
        order.Select(2); Assert.False(order.Ended);
        order.MarkStarted(); order.Finish();
        Assert.Equal(2, Assert.Single(order.Played).Index);
    }

    [Fact]
    public void Previous_of_a_repeated_same_occurrence_consumes_the_actual_visit_identity()
    {
        var order = new PlaybackOrder(1, 0, false, true);
        order.MarkStarted(); order.MoveNext();
        long first = order.Played[0].Id;
        order.MarkStarted();
        Assert.Equal(0, order.MovePrevious());
        Assert.Single(order.Played);
        Assert.NotEqual(first, order.Played[0].Id);
        order.Finish();
        Assert.Single(order.Played); // Back selected a new source, not yet started.
    }

    [Fact]
    public void Previous_after_finish_replays_the_last_actual_visit_not_an_unheard_prefix()
    {
        var order = new PlaybackOrder(3, 2, false, false);
        order.MarkStarted(); order.Finish();
        Assert.Equal(2, order.MovePrevious());
        Assert.Empty(order.Played);
        Assert.False(order.Ended);
        order.Select(1); // Replay failed to start; do not archive it again.
        Assert.Empty(order.Played);
    }

    [Fact]
    public void Previous_after_finish_can_reach_an_earlier_occurrence_of_the_same_song()
    {
        var song = new Song("a", "A", "Artist", "Album", null, 100);
        var order = new PlaybackOrder(new[] { song, song, song with { Id = "b" } }, 0, false, false);
        order.MarkStarted(); Assert.Equal(1, order.MoveNext());
        order.MarkStarted(); Assert.Equal(2, order.MoveNext());
        Assert.Equal(1, Assert.Single(order.Played).Index);
        order.Finish(); // B never started.
        Assert.Equal(1, order.MovePrevious());
        order.Finish(); // This replay did not start either.
        Assert.Equal(0, order.MovePrevious());
    }

    [Fact]
    public void Song_loop_does_not_displace_the_oldest_previous_stop()
    {
        var order = new PlaybackOrder(205, 0, false, false);
        for (int index = 2; index <= 200; index += 2)
        {
            order.MarkStarted();
            order.Select(index);
        }
        order.ConfigureRepeat(RepeatMode.Song);
        order.MarkStarted();
        Assert.Equal(200, order.CompleteCurrent());
        for (int index = 198; index >= 0; index -= 2)
            Assert.Equal(index, order.MovePrevious());
    }

    [Fact]
    public void Shuffle_prefetch_previous_and_forward_follow_actual_starts()
    {
        var order = new PlaybackOrder(7, 3, true, false, new Random(4));
        var planned = order.Upcoming(5).ToArray();
        Assert.NotEqual(4, planned[0]);
        order.MarkStarted(); Assert.Equal(planned[0], order.MoveNext());
        order.MarkStarted(); Assert.Equal(planned[1], order.MoveNext());
        order.MarkStarted(); Assert.Equal(planned[0], order.MovePrevious());
        Assert.Equal(3, order.MovePrevious());
        Assert.Equal(planned, order.Upcoming(5));
        order.MarkStarted(); Assert.Equal(planned[0], order.MoveNext());
        Assert.Equal(planned[1], order.MoveNext());
    }

    [Fact]
    public void Repeat_changes_keep_actual_back_forward_and_materialized_remaining_order()
    {
        var order = new PlaybackOrder(9, 2, true, false, new Random(4));
        order.MarkStarted(); order.Select(7);
        order.MarkStarted(); order.Select(4);
        var remaining = order.RemainingOrder.ToArray();
        Assert.Equal(7, order.MovePrevious());
        Assert.Equal(2, order.MovePrevious());
        order.Configure(false, true);
        Assert.Equal(new[] { 7, 4 }.Concat(remaining).Take(4), order.Upcoming(4));
        order.MarkStarted(); Assert.Equal(7, order.MoveNext());
        order.Configure(false, false);
        Assert.Equal(new[] { 4 }.Concat(remaining).Take(3), order.Upcoming(3));
        order.MarkStarted(); Assert.Equal(4, order.MoveNext());
        Assert.Equal(7, order.MovePrevious());
    }

    [Fact]
    public void Initial_previous_clamps_and_repeat_wrap_preserves_forward_plan()
    {
        Assert.Equal(2, new PlaybackOrder(5, 3, true, false).MovePrevious());
        Assert.Equal(0, new PlaybackOrder(5, 0, true, false).MovePrevious());
        var repeat = new PlaybackOrder(5, 0, false, true);
        Assert.Equal(4, repeat.MovePrevious());
        repeat.MarkStarted(); Assert.Equal(0, repeat.MoveNext());
        Assert.Equal(4, repeat.MovePrevious());
        var singleton = new PlaybackOrder(1, 0, true, true);
        singleton.MarkStarted(); Assert.Equal(0, singleton.MoveNext());
        Assert.Single(singleton.Played);
        singleton.MarkStarted(); Assert.Equal(0, singleton.MoveNext());
        Assert.Single(singleton.Played);
    }

    [Fact]
    public void History_and_forward_storage_are_bounded_and_new_queues_start_empty()
    {
        var order = new PlaybackOrder(1000, 0, false, false);
        for (int i = 1; i <= 101; i++) { order.MarkStarted(); order.Select(i * 2); }
        Assert.Equal(100, order.Played.Count);
        for (int i = 100; i >= 1; i--) Assert.Equal(i * 2, order.MovePrevious());
        Assert.Equal(1, order.MovePrevious());
        Assert.Empty(new PlaybackOrder(10, 8, true, false).Played);
        order = new PlaybackOrder(3, 0, true, true);
        order.Upcoming(100);
        for (int i = 0; i < 500; i++) order.MovePrevious();
        var field = typeof(PlaybackOrder).GetField("upcoming", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.True(Assert.IsType<List<int>>(field.GetValue(order)).Count <= 103); // One finite cycle plus bounded repeat replay.
    }
}
