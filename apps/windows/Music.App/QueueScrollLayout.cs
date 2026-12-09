namespace Music.App;

internal enum QueueSection { Played, NowPlaying, UpNext }

internal readonly record struct QueueScrollFrame(double Played, double Current, double Upcoming, double Older, double Later);

internal readonly record struct QueueScrollLayout(double Room, double Track, double HistoryExtent, double UpcomingExtent)
{
    public double Start => -Room;
    public double End => Track;
    public double Minimum => Start - Math.Max(0, HistoryExtent - Room);
    public double Maximum => End + Math.Max(0, UpcomingExtent - Room);

    public QueueScrollFrame At(double offset, bool direct = false)
    {
        offset = Math.Clamp(offset, Minimum, Maximum);
        // Outside the two edges only the list's scroll offset changes. Inside,
        // give up exactly one track before exposing the opposite list.
        double current = direct ? 0 : Math.Clamp(Math.Min(offset - Start, End - offset), 0, Track);
        double played = direct && Room > 0
            ? Room * Math.Clamp((End - offset) / (End - Start), 0, 1)
            : Math.Clamp(-offset, 0, Room);
        return new(played, current, Math.Max(0, Room - played - current),
            Math.Max(0, Start - offset), Math.Max(0, offset - End));
    }

    public bool IsExpanded(QueueSection section, double offset) => section switch
    {
        QueueSection.Played => offset <= Start,
        QueueSection.NowPlaying => offset >= Start + Track && offset <= 0,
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
        double oldTrade = previous.Room - previous.Track, trade = Room - Track;
        double rebased = offset <= previous.Start ? Start + offset - previous.Start
            : offset < -oldTrade ? Start + Track * ((offset - previous.Start) / previous.Track)
            : offset < 0 ? trade * offset / oldTrade
            : offset < previous.End ? Track * offset / previous.Track
            : End + offset - previous.End;
        return Math.Clamp(rebased, Minimum, Maximum);
    }
}
