using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Music.Core;
using Windows.Foundation;

namespace Music.App;

public sealed partial class MainWindow
{
    private async Task NativeCheckQueueScrollAsync(Dictionary<string, bool> checks)
    {
        NativeInvoke("QueueButton");
        await NativeAcceptance.WaitAsync(() => queueScrollLayout.Room > QueueRowHeight);
        NativeRequire(checks, "emptyQueueHeaders", C<TextBlock>("PlayedCount").Text == "0 songs" &&
            C<TextBlock>("UpNextCount").Text == "0 songs" && !C<Button>("QueueShuffle").IsEnabled);

        connectionLease = connectionGate.Begin();
        queue = Enumerable.Range(0, 52).Select(i => new Song($"queue-{i}", $"Queue fixture {i}", "Fixture artist", "Fixture album", null, 120)).ToList();
        playbackOrder = new PlaybackOrder(queue, 0, false, false);
        queueIndex = playbackOrder.Current;
        RenderQueue();
        var headers = new[] { C<Button>("PlayedJump"), C<Button>("NowPlayingJump"), C<Button>("UpNextJump") };
        double Y(FrameworkElement element) => element.TransformToVisual(queueSections).TransformPoint(new Point()).Y;
        bool HeadersVisible() => headers.All(h => h.ActualHeight >= 48 && Y(h) >= -.5 && Y(h) + h.ActualHeight <= queueSections.ActualHeight + .5) &&
            headers.Zip(headers.Skip(1)).All(pair => Y(pair.First) + pair.First.ActualHeight <= Y(pair.Second) + .5);
        bool Near(double a, double b) => Math.Abs(a - b) < 1;
        double Space(string name) => C<RowDefinition>(name).ActualHeight;
        bool TrackRealized(ListView list, int index) => list.ContainerFromIndex(index) is ListViewItem { ActualHeight: > 0 };
        ScrollQueueBy(-2 * QueueRowHeight);
        await NativeAcceptance.WaitAsync(() => TrackRealized(playedBody.List, 0));
        root.UpdateLayout();
        var emptyPlayedRow = (ListViewItem)playedBody.List.ContainerFromIndex(0);
        NativeRequire(checks, "emptyPlayedStopsAtOneRow", Near(Space("PlayedSpace"), QueueRowHeight) &&
            Near(emptyPlayedRow.ActualHeight, QueueRowHeight) && HeadersVisible());
        NativeRequire(checks, "emptyPlayedKeepsCurrentAndUpcomingVisible",
            Near(Space("CurrentQueueSpace"), QueueRowHeight) && Space("UpNextSpace") > 0);
        var emptyPlayedY = Y(emptyPlayedRow);
        ScrollQueueBy(-QueueRowHeight);
        root.UpdateLayout();
        NativeRequire(checks, "extraScrollDoesNotMoveEmptyPlayedRow", Near(Y(emptyPlayedRow), emptyPlayedY));
        ScrollQueueBy(QueueRowHeight);
        NativeInvoke("PlayedJump");
        await NativeAcceptance.WaitAsync(() => queueJumpTimer is null && TrackRealized(playedBody.List, 0));
        root.UpdateLayout();
        NativeRequire(checks, "emptyPlayedJumpStopsAtOneRow", Near(Space("PlayedSpace"), QueueRowHeight) &&
            Near(Y((ListViewItem)playedBody.List.ContainerFromIndex(0)), emptyPlayedY));

        for (int i = 0; i < 2; i++) { playbackOrder.MarkStarted(); playbackOrder.MoveNext(); }
        queueIndex = playbackOrder.Current;
        ResetQueueScroll();
        RenderQueue();
        ScrollQueueBy(-queueScrollLayout.Room);
        await NativeAcceptance.WaitAsync(() => TrackRealized(playedBody.List, 0) && TrackRealized(playedBody.List, 1));
        root.UpdateLayout();
        double shortHistoryY = Y((ListViewItem)playedBody.List.ContainerFromIndex(0));
        NativeRequire(checks, "shortPlayedStopsAtRowsWithoutGap", Near(Space("PlayedSpace"), 2 * QueueRowHeight) &&
            Near(shortHistoryY, Y(headers[0]) + headers[0].ActualHeight) &&
            Near(Space("CurrentQueueSpace"), QueueRowHeight) && Space("UpNextSpace") > 0 && HeadersVisible());
        ScrollQueueBy(-QueueRowHeight);
        root.UpdateLayout();
        NativeRequire(checks, "extraScrollDoesNotMoveShortPlayed", Near(shortHistoryY, Y((ListViewItem)playedBody.List.ContainerFromIndex(0))));
        NativeInvoke("NowPlayingJump");
        await NativeAcceptance.WaitAsync(() => queueJumpTimer is null && queueScrollOffset == 0);
        root.UpdateLayout();
        NativeRequire(checks, "nowPlayingCollapsesShortPlayed", Space("PlayedSpace") == 0);
        NativeInvoke("UpNextJump");
        await NativeAcceptance.WaitAsync(() => queueJumpTimer is null && queueScrollOffset == queueScrollLayout.End);
        NativeInvoke("PlayedJump");
        await NativeAcceptance.WaitAsync(() => queueJumpTimer is null && TrackRealized(playedBody.List, 0));
        root.UpdateLayout();
        NativeRequire(checks, "shortPlayedJumpMatchesScrollStop", Near(shortHistoryY, Y((ListViewItem)playedBody.List.ContainerFromIndex(0))) &&
            Near(Space("PlayedSpace"), 2 * QueueRowHeight) && Near(Space("CurrentQueueSpace"), QueueRowHeight));

        for (int i = 2; i < 24; i++) { playbackOrder.MarkStarted(); playbackOrder.MoveNext(); }
        queueIndex = playbackOrder.Current;
        ResetQueueScroll();
        RenderQueue();
        await NativeAcceptance.WaitAsync(() => TrackRealized(currentQueueBody.List, 0) && TrackRealized(upcomingBody.List, 0));
        NativeRequire(checks, "defaultCurrentAndUpcoming", Near(Space("CurrentQueueSpace"), currentQueueBody.List.ActualHeight) &&
            Near(Space("CurrentQueueSpace"), ((ListViewItem)currentQueueBody.List.ContainerFromIndex(0)).ActualHeight) &&
            Space("PlayedSpace") == 0 && Space("UpNextSpace") > 0 && HeadersVisible());
        NativeRequire(checks, "liveQueueCounts", C<TextBlock>("PlayedCount").Text == "24 songs" && C<TextBlock>("UpNextCount").Text == "27 songs");

        ScrollQueueBy(34);
        root.UpdateLayout();
        NativeRequire(checks, "shrinkCurrentFirst", Near(Space("CurrentQueueSpace"), 34) && Space("PlayedSpace") == 0 && HeadersVisible());
        ScrollQueueBy(QueueRowHeight * 3 - 34);
        await NativeAcceptance.WaitAsync(() => upcomingBody.Scroller?.VerticalOffset > QueueRowHeight);
        var deepNext = queueScrollOffset;
        double endHeaderY = Y(headers[2]);
        NativeInvoke("UpNextJump");
        await Task.Delay(50);
        NativeRequire(checks, "upcomingDeepHeaderNoOp", queueScrollOffset == deepNext && Space("CurrentQueueSpace") == 0 && HeadersVisible());
        ScrollQueueBy(-34);
        root.UpdateLayout();
        NativeRequire(checks, "browsingPinsHeaders", Near(Y(headers[2]), endHeaderY) && HeadersVisible());

        ScrollQueueBy(queueScrollLayout.End - 34 - queueScrollOffset);
        root.UpdateLayout();
        NativeRequire(checks, "upcomingYieldsFirst", Near(Space("CurrentQueueSpace"), 34) && Space("PlayedSpace") == 0 && HeadersVisible());
        ScrollQueueBy(-34 - 100);
        root.UpdateLayout();
        NativeRequire(checks, "currentOpenWhileTrading", Near(Space("CurrentQueueSpace"), QueueRowHeight) && Near(Space("PlayedSpace"), 100) && HeadersVisible());
        double acrossOffset = queueScrollOffset;
        NativeInvoke("NowPlayingJump");
        await Task.Delay(50);
        NativeRequire(checks, "currentFullRangeNoOp", queueScrollOffset == acrossOffset);

        ScrollQueueBy(queueScrollLayout.Start - queueScrollOffset);
        root.UpdateLayout();
        var history = playedBody.List;
        int newest = history.Items.Count - 1;
        await NativeAcceptance.WaitAsync(() => TrackRealized(history, newest) && playedBody.Scroller is { } s && Near(s.VerticalOffset, s.ScrollableHeight));

        NativeRequire(checks, "newestPlayedAdjacentToCurrent", history.Items[newest] is QueueEntry { Index: 23 } &&
            Near(Y((ListViewItem)history.ContainerFromIndex(newest)) + QueueRowHeight, Y(headers[1])));
        ScrollQueueBy(-100);
        await NativeAcceptance.WaitAsync(() => playedBody.Scroller is { } s && Near(s.ScrollableHeight - s.VerticalOffset, 100));
        var deepPlayed = queueScrollOffset;
        NativeInvoke("PlayedJump");
        await Task.Delay(50);
        NativeRequire(checks, "playedDeepHeaderNoOp", deepPlayed == queueScrollOffset && HeadersVisible());
        ScrollQueueBy(queueScrollLayout.Start + 34 - queueScrollOffset);
        root.UpdateLayout();
        NativeRequire(checks, "playedYieldsFirst", Near(Space("CurrentQueueSpace"), 34) && Space("UpNextSpace") == 0 && HeadersVisible());
        ScrollQueueBy(-34);

        async Task CheckDirectJump(string jumpName, string check, QueueSection destination)
        {
            await NativeAcceptance.WaitAsync(HeadersVisible);
            NativeInvoke(jumpName);
            bool sawTransfer = false;
            int samples = 0;
            do
            {
                await Task.Delay(12);
                root.UpdateLayout();
                if (Space("CurrentQueueSpace") > .5 || !HeadersVisible()) throw new InvalidOperationException();
                sawTransfer |= Space("PlayedSpace") > 1 && Space("UpNextSpace") > 1;
            } while (queueJumpTimer is not null && ++samples < 100);
            NativeRequire(checks, check, queueJumpTimer is null && queueScrollLayout.IsExpanded(destination, queueScrollOffset) &&
                (sawTransfer || !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled));
        }
        await CheckDirectJump("UpNextJump", "playedToUpcomingSkipsCurrent", QueueSection.UpNext);
        await CheckDirectJump("PlayedJump", "upcomingToPlayedSkipsCurrent", QueueSection.Played);
        NativeInvoke("NowPlayingJump");
        await NativeAcceptance.WaitAsync(() => queueJumpTimer is null && Near(Space("CurrentQueueSpace"), QueueRowHeight));
        NativeRequire(checks, "headerReturnsToDefault", Space("PlayedSpace") == 0 && HeadersVisible());

        var tourPoint = queueScrollOffset;
        var visits = playbackOrder.Played.ToArray();
        var repeatQueue = C<ToggleButton>("RepeatQueueButton");
        var repeatSong = C<ToggleButton>("RepeatSongButton");
        NativeRequire(checks, "alwaysAvailableQueueActions", repeatQueue.IsEnabled && repeatSong.IsEnabled &&
            Equals(repeatSong.Content, ((char)Symbol.RepeatOne).ToString()) && C<Button>("QueueShuffle").IsEnabled &&
            AutomationProperties.GetItemStatus(headers[2]) == "27 songs");
        ((IToggleProvider)new ToggleButtonAutomationPeer(repeatQueue).GetPattern(PatternInterface.Toggle)).Toggle();
        await NativeAcceptance.WaitAsync(() => repeatMode == RepeatMode.Queue);
        ((IToggleProvider)new ToggleButtonAutomationPeer(repeatSong).GetPattern(PatternInterface.Toggle)).Toggle();
        await NativeAcceptance.WaitAsync(() => repeatMode == (RepeatMode.Song | RepeatMode.Queue));
        ((IToggleProvider)new ToggleButtonAutomationPeer(repeatQueue).GetPattern(PatternInterface.Toggle)).Toggle();
        await NativeAcceptance.WaitAsync(() => repeatMode == RepeatMode.Song);
        var order = playbackOrder.RemainingOrder.ToArray();
        NativeInvoke("QueueShuffle");
        await NativeAcceptance.WaitAsync(() => !playbackOrder.RemainingOrder.SequenceEqual(order));
        NativeRequire(checks, "queueActionsAreSeparateFromJump", queueScrollOffset == tourPoint && queueIndex == 24 &&
            repeatMode == RepeatMode.Song && playbackOrder.Played.SequenceEqual(visits) && playbackOrder.RemainingOrder.Order().SequenceEqual(order.Order()));
    }
}
