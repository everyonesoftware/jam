using System.Diagnostics;
using System.Threading.Channels;

namespace Music.App;

internal enum ArtworkTraceEvent
{
    TraceStarted, TraceFinished, TraceLimitReached,
    StartupStarted, CacheReady, PingStarted, PingFinished, StartupFailed, StartupFinished,
    CatalogAlbumsStarted, CatalogAlbumPageFinished, CatalogAlbumsFinished, CatalogPlaylistsStarted, CatalogPlaylistsFinished,
    BrowseStarted, ArtistIndexStarted, ArtistIndexFinished, SongSearchStarted, SongSearchFinished,
    BrowseCanceled, BrowseFailed, BrowseFinished, RenderStarted, RenderFinished,
    PlaylistCardCreated, AlbumCardCreated, ArtistCardCreated, CoverMissing, CoverLoaded, CoverUnloaded,
    CoverViewportSample, CoverDisplayReady,
    CoverQueued, CoverSlotAcquired, CoverCacheHit, CoverDownloadStarted, CoverDownloadFinished,
    CoverDownloadInterrupted, CoverDownloadResumed, CoverRejected, CoverStreamStarted,
    CoverDecodeStarted, CoverDecodeFinished, CoverDecodeInterrupted, CoverAssigned, CoverCanceled, CoverFailed
}

// Trace data is limited to fixed events, elapsed time, and numeric correlation/count fields.
internal sealed class LibraryArtworkTrace
{
    private const string EnvironmentVariable = "MUSIC_LIBRARY_ARTWORK_TRACE";
    private const int MaximumEvents = 2048;
    private readonly object gate = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    // The session-wide budget below bounds the channel and the on-disk file together.
    private readonly Channel<Entry> entries = Channel.CreateUnbounded<Entry>(new UnboundedChannelOptions { SingleReader = true });
    private readonly int eventLimit;
    private int eventCount, nextId;
    private bool closed, truncated;

    private readonly record struct Entry(long Ms, ArtworkTraceEvent Event, int Id, int Detail);
    public static LibraryArtworkTrace? Current { get; private set; }
    internal Task Completion { get; }

    public static void StartForLaunch()
    {
        if (!IsEnabled(Environment.GetEnvironmentVariable(EnvironmentVariable))) return;
        try
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(local))
                Current = Start("1", Path.Combine(local, "Music", "Diagnostics"));
        }
        catch (Exception) { /* Diagnostics must not affect startup. */ }
    }

    public static void FinishLaunch()
    {
        if (Current is not { } trace) return;
        Current = null;
        trace.Complete();
        // The worker flushes during capture; give any remaining tail a short chance on exit.
        trace.Completion.Wait(TimeSpan.FromMilliseconds(150));
    }

    private static bool IsEnabled(string? optIn) => optIn == "1";

    internal static LibraryArtworkTrace? Start(string? optIn, string directory, int eventLimit = MaximumEvents) =>
        IsEnabled(optIn) ? new LibraryArtworkTrace(directory, Math.Clamp(eventLimit, 1, MaximumEvents)) : null;

    private LibraryArtworkTrace(string directory, int limit)
    {
        eventLimit = limit;
        Write(ArtworkTraceEvent.TraceStarted, 0, 0);
        Completion = Task.Run(() => WriteFileAsync(directory));
    }

    public int Begin(ArtworkTraceEvent phase, int detail = 0)
    {
        lock (gate)
        {
            if (!Reserve()) return 0;
            var id = ++nextId;
            Write(phase, id, detail);
            return id;
        }
    }

    public void Record(ArtworkTraceEvent phase, int id = 0, int detail = 0)
    {
        lock (gate)
            if (Reserve()) Write(phase, id, detail);
    }

    // Observe task completion without waiting for the app's UI continuation.
    internal async Task<byte[]> ObserveDownloadAsync(Task<byte[]> request, int attempt)
    {
        try
        {
            var bytes = await request.ConfigureAwait(false);
            Record(ArtworkTraceEvent.CoverDownloadFinished, attempt, bytes.Length);
            return bytes;
        }
        catch { Record(ArtworkTraceEvent.CoverDownloadInterrupted, attempt); throw; }
    }

    internal async Task ObserveDecodeAsync(Task decode, int attempt)
    {
        try
        {
            await decode.ConfigureAwait(false);
            Record(ArtworkTraceEvent.CoverDecodeFinished, attempt);
        }
        catch { Record(ArtworkTraceEvent.CoverDecodeInterrupted, attempt); throw; }
    }

    private bool Reserve()
    {
        if (closed) return false;
        if (eventCount < eventLimit) { eventCount++; return true; }
        if (!truncated)
        {
            truncated = true;
            Write(ArtworkTraceEvent.TraceLimitReached, 0, eventLimit);
        }
        return false;
    }

    internal void Complete()
    {
        lock (gate)
        {
            if (closed) return;
            closed = true;
            Write(ArtworkTraceEvent.TraceFinished, 0, 0);
            entries.Writer.TryComplete();
        }
    }

    private void Write(ArtworkTraceEvent phase, int id, int detail) =>
        entries.Writer.TryWrite(new Entry(clock.ElapsedMilliseconds, phase, id, detail));

    private async Task WriteFileAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"library-artwork-{Guid.NewGuid():N}.tsv");
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
            await using var writer = new StreamWriter(file);
            string? version = typeof(LibraryArtworkTrace).Assembly.GetName().Version?.ToString(3);
            await writer.WriteLineAsync($"# music-library-artwork-trace schema=1 version={version}").ConfigureAwait(false);
            await writer.WriteLineAsync("elapsed_ms\tevent\tid\tdetail").ConfigureAwait(false);
            while (await entries.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (entries.Reader.TryRead(out var entry))
                    await writer.WriteLineAsync(FormattableString.Invariant($"{entry.Ms}\t{entry.Event}\t{entry.Id}\t{entry.Detail}")).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
            }
        }
        catch (Exception) { /* An unavailable trace directory must not affect the app. */ }
    }
}
