namespace Music.App;

internal enum QueueSection { Played, NowPlaying, UpNext }

internal readonly record struct QueueScrollFrame(double Played, double Current, double Upcoming, double Older, double Later);

internal readonly record struct QueueScrollLayout(double Room, double Track, double HistoryExtent, double UpcomingExtent,
    bool EmptyPlayed = false)
{
    private double PlayedCapacity => Math.Min(Room, HistoryExtent);
    public bool CanJumpAcrossLists => !EmptyPlayed && PlayedCapacity == Room;
    public double Start => -PlayedCapacity;
    public double End => Track;
    public double Minimum => EmptyPlayed ? Start : Start - (HistoryExtent - PlayedCapacity);
    public double Maximum => End + Math.Max(0, UpcomingExtent - Room);

    public QueueScrollFrame At(double offset, bool direct = false)
    {
        offset = Math.Clamp(offset, Minimum, Maximum);
        // Outside the two edges only the list's scroll offset changes. Inside,
        // give up exactly one track before exposing the opposite list.
        // Short histories stop the gesture early without squeezing out the current row.
        double current = direct ? 0 : Math.Clamp(Math.Min(offset + Room, End - offset), 0, Track);
        double played = direct && PlayedCapacity > 0
            ? PlayedCapacity * Math.Clamp((End - offset) / (End - Start), 0, 1)
            : Math.Clamp(-offset, 0, PlayedCapacity);
        return new(played, current, Math.Max(0, Room - played - current),
            Math.Max(0, Start - offset), Math.Max(0, offset - End));
    }

    public bool IsExpanded(QueueSection section, double offset) => section switch
    {
        QueueSection.Played => offset <= Start,
        QueueSection.NowPlaying => offset >= Track - Room && offset <= 0 && (EmptyPlayed || offset > Start || offset == 0),
        _ => offset >= End,
    };

    public double Target(QueueSection section) => section switch
    {
        QueueSection.Played => Start,
        QueueSection.NowPlaying => 0,
        _ => End,
    };

    public double Rebase(QueueScrollLayout previous, double offset)
    {
        if (previous.Room <= 0 || offset == 0) return 0;
        if (offset < 0 && (EmptyPlayed || previous.EmptyPlayed))
            return EmptyPlayed && previous.EmptyPlayed && offset <= previous.Start ? Start : Math.Clamp(offset, Minimum, Maximum);
        // Preserve a partial reveal in DIPs when either history cannot fill the viewport.
        if (offset < 0 && offset > previous.Start && (PlayedCapacity < Room || previous.PlayedCapacity < previous.Room))
            return Math.Clamp(offset, Minimum, Maximum);
        double oldTrade = previous.Room - previous.Track, trade = Room - Track;
        double rebased = offset <= previous.Start ? Start + offset - previous.Start
            : offset < -oldTrade ? Start + Track * ((offset - previous.Start) / previous.Track)
            : offset < 0 ? trade * offset / oldTrade
            : offset < previous.End ? Track * offset / previous.Track
            : End + offset - previous.End;
        return Math.Clamp(rebased, Minimum, Maximum);
    }
}
