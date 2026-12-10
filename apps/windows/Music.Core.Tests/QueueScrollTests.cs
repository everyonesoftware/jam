using Music.App;
using Xunit;

namespace Music.Core.Tests;

public sealed class QueueScrollTests
{
    private static readonly QueueScrollLayout Layout = new(320, 68, 680, 816);

    [Fact]
    public void DefaultShowsCurrentAndUpcomingWithoutHistory()
    {
        var frame = Layout.At(0);
        Assert.Equal((0, 68, 252), (frame.Played, frame.Current, frame.Upcoming));
    }

    [Fact]
    public void ManualTravelFromEitherListFullyRevealsCurrentBeforeGrowingDestination()
    {
        Assert.Equal((286, 34, 0), Sizes(Layout.At(Layout.Start + 34)));
        Assert.Equal((0, 34, 286), Sizes(Layout.At(Layout.End - 34)));
        Assert.Equal((126, 68, 126), Sizes(Layout.At(-126)));
        Assert.Equal((320, 0, 0), Sizes(Layout.At(Layout.Start)));
        Assert.Equal((0, 0, 320), Sizes(Layout.At(Layout.End)));
    }

    [Fact]
    public void DeepBrowsingOnlyMovesTheExpandedListAndItsHeaderIsANoOp()
    {
        Assert.Equal(320, Layout.At(Layout.Start - 175).Played);
        Assert.Equal(175, Layout.At(Layout.Start - 175).Older);
        Assert.Equal(320, Layout.At(Layout.End + 135).Upcoming);
        Assert.Equal(135, Layout.At(Layout.End + 135).Later);
        Assert.True(Layout.IsExpanded(QueueSection.Played, Layout.Minimum));
        Assert.True(Layout.IsExpanded(QueueSection.UpNext, Layout.Maximum));
        Assert.True(Layout.IsExpanded(QueueSection.NowPlaying, -126));
        Assert.False(Layout.IsExpanded(QueueSection.NowPlaying, 1));
    }

    [Fact]
    public void DirectTravelKeepsCurrentClosedForEveryIntermediateFrame()
    {
        for (int offset = (int)Layout.Start; offset <= Layout.End; offset++)
        {
            var frame = Layout.At(offset, direct: true);
            Assert.Equal(0, frame.Current);
            Assert.Equal(320, frame.Played + frame.Upcoming, 9);
            Assert.Equal(offset == Layout.Start, frame.Upcoming == 0);
            Assert.Equal(offset == Layout.End, frame.Played == 0);
        }
    }

    [Fact]
    public void ResizeRetainsAnchorsAndClampsDepthToAvailableRows()
    {
        var smaller = new QueueScrollLayout(220, 68, 260, 300);
        Assert.Equal(smaller.Minimum, smaller.Rebase(Layout, Layout.Start - 120));
        Assert.Equal(0, smaller.Rebase(Layout, 0));
        Assert.Equal(smaller.End + 65, smaller.Rebase(Layout, Layout.End + 65));
        var shortPane = new QueueScrollLayout(34, 34, 40, 60);
        Assert.Equal((0, 34, 0), Sizes(shortPane.At(0)));
    }

    [Fact]
    public void ShortPlayedStopsAtItsRowsForBothScrollingAndHeaderJumps()
    {
        var layout = new QueueScrollLayout(420, 68, 272, 816);
        double target = layout.Target(QueueSection.Played);
        Assert.Equal(-272, target);
        Assert.Equal(target, layout.Minimum);
        Assert.Equal((272, 68, 80), Sizes(layout.At(target)));
        Assert.Equal(layout.At(target), layout.At(target - 100));
        Assert.Equal(0, layout.At(target).Older);
        Assert.False(layout.IsExpanded(QueueSection.NowPlaying, target));
        Assert.True(layout.IsExpanded(QueueSection.NowPlaying, target + 1));

        var shorter = layout with { Room = 250 };
        Assert.Equal(shorter.Start, shorter.Rebase(layout, target));
        Assert.Equal(22, shorter.At(shorter.Minimum).Older);
        Assert.Equal(target, layout.Rebase(shorter, shorter.Minimum));
        Assert.Equal(-120, layout.Rebase(shorter, -120));
    }

    [Fact]
    public void EmptyPlayedFitsAShortPaneAndFirstVisitDoesNotMoveTheOffset()
    {
        var empty = new QueueScrollLayout(320, 68, 68, 816, EmptyPlayed: true);
        var shortPane = new QueueScrollLayout(40, 40, 68, 816, EmptyPlayed: true);
        Assert.Equal((40, 0, 0), Sizes(shortPane.At(shortPane.Minimum)));
        Assert.Equal(shortPane.Start, shortPane.Minimum);
        Assert.Equal(0, shortPane.At(shortPane.Start - 68).Older);
        Assert.Equal(empty.Start, empty.Rebase(shortPane, shortPane.Start));

        var firstVisit = empty with { EmptyPlayed = false };
        Assert.Equal(empty.Start, firstVisit.Rebase(empty, empty.Start));
        Assert.Equal(68, firstVisit.At(firstVisit.Start).Played);
    }

    private static (double, double, double) Sizes(QueueScrollFrame frame) => (frame.Played, frame.Current, frame.Upcoming);
}
