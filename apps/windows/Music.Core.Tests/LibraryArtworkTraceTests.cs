using System.Globalization;
using Music.App;
using Xunit;

public sealed class LibraryArtworkTraceTests
{
    private static string NewDirectory() => Path.Combine(Path.GetTempPath(), "music-art-trace-" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("true")]
    public void TraceRequiresExplicitOptIn(string? setting)
    {
        var directory = NewDirectory();
        Assert.Null(LibraryArtworkTrace.Start(setting, directory));
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task TracePersistsOnlyFixedEventsAndNumericCorrelationAndCapsTheWholeSession()
    {
        var directory = NewDirectory();
        try
        {
            var trace = LibraryArtworkTrace.Start("1", directory, eventLimit: 8)!;
            int card = trace.Begin(ArtworkTraceEvent.AlbumCardCreated);
            trace.Record(ArtworkTraceEvent.CoverLoaded, card);
            int attempt = trace.Begin(ArtworkTraceEvent.CoverQueued, card);
            trace.Record(ArtworkTraceEvent.CoverSlotAcquired, attempt);
            trace.Record(ArtworkTraceEvent.CoverDownloadStarted, attempt);
            trace.Record(ArtworkTraceEvent.CoverDownloadFinished, attempt, 12094);
            trace.Record(ArtworkTraceEvent.CoverDecodeStarted, attempt);
            trace.Record(ArtworkTraceEvent.CoverAssigned, attempt);
            Parallel.For(0, 512, _ => trace.Record(ArtworkTraceEvent.CoverUnloaded, card));
            Assert.Equal(0, trace.Begin(ArtworkTraceEvent.PlaylistCardCreated));
            trace.Complete();
            trace.Complete();
            trace.Record(ArtworkTraceEvent.CoverCanceled, attempt);
            await trace.Completion.WaitAsync(TimeSpan.FromSeconds(10));

            var path = Assert.Single(Directory.GetFiles(directory, "library-artwork-*.tsv"));
            var lines = await File.ReadAllLinesAsync(path);
            Assert.Matches(@"^# music-library-artwork-trace schema=1 version=\d+\.\d+\.\d+$", lines[0]);
            Assert.Equal("elapsed_ms\tevent\tid\tdetail", lines[1]);
            Assert.Equal(13, lines.Length);
            Assert.Equal($"CoverQueued\t{attempt}\t{card}", lines[5].Split('\t', 2)[1]);
            Assert.Equal($"CoverDownloadFinished\t{attempt}\t12094", lines[8].Split('\t', 2)[1]);
            Assert.Equal("TraceLimitReached\t0\t8", lines[^2].Split('\t', 2)[1]);
            Assert.Equal("TraceFinished\t0\t0", lines[^1].Split('\t', 2)[1]);
            long previous = -1;
            foreach (var line in lines.Skip(2))
            {
                var fields = line.Split('\t');
                Assert.Equal(4, fields.Length);
                long time = long.Parse(fields[0], CultureInfo.InvariantCulture);
                Assert.True(time >= previous);
                previous = time;
                Assert.True(Enum.IsDefined(Enum.Parse<ArtworkTraceEvent>(fields[1])));
                Assert.All(fields.Skip(2), field => Assert.True(int.TryParse(field, CultureInfo.InvariantCulture, out _)));
            }
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task DownloadAndDecodeAreRecordedEvenWhileTheUiContextIsHeld()
    {
        var directory = NewDirectory();
        try
        {
            var trace = LibraryArtworkTrace.Start("1", directory)!;
            var download = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            var decode = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var caller = SynchronizationContext.Current;
            var ui = new HeldContext();
            Task<byte[]> observedDownload;
            Task observedDecode;
            try
            {
                SynchronizationContext.SetSynchronizationContext(ui);
                observedDownload = trace.ObserveDownloadAsync(download.Task, 1);
                observedDecode = trace.ObserveDecodeAsync(decode.Task, 1);
            }
            finally { SynchronizationContext.SetSynchronizationContext(caller); }
            try
            {
                download.SetResult([1, 2, 3]);
                decode.SetResult();
                Assert.Equal(new byte[] { 1, 2, 3 }, await observedDownload.WaitAsync(TimeSpan.FromSeconds(5)));
                await observedDecode.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Equal(0, ui.Posts);

                var fault = new IOException("private fixture text must not be logged");
                var actual = await Assert.ThrowsAsync<IOException>(() => trace.ObserveDownloadAsync(Task.FromException<byte[]>(fault), 2));
                Assert.Same(fault, actual);
            }
            finally
            {
                trace.Complete();
                await trace.Completion.WaitAsync(TimeSpan.FromSeconds(10));
            }
            var text = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(directory)));
            Assert.Contains("\tCoverDownloadFinished\t1\t3", text);
            Assert.Contains("\tCoverDecodeFinished\t1\t0", text);
            Assert.Contains("\tCoverDownloadInterrupted\t2\t0", text);
            Assert.DoesNotContain("private fixture text", text);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    private sealed class HeldContext : SynchronizationContext
    {
        private int posts;
        public int Posts => Volatile.Read(ref posts);
        public override void Post(SendOrPostCallback d, object? state) => Interlocked.Increment(ref posts);
    }

    [Fact]
    public async Task TraceIsReadableWhileRunningAndAnUnavailableDestinationDoesNotFailTheCaller()
    {
        var directory = NewDirectory();
        try
        {
            var trace = LibraryArtworkTrace.Start("1", directory)!;
            string? path = null;
            try
            {
                trace.Record(ArtworkTraceEvent.StartupStarted);
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                while (true)
                {
                    path = Directory.Exists(directory) ? Directory.EnumerateFiles(directory).SingleOrDefault() : null;
                    if (path is not null)
                    {
                        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        using var reader = new StreamReader(file);
                        if ((await reader.ReadToEndAsync(deadline.Token)).Contains("\tStartupStarted\t", StringComparison.Ordinal)) break;
                    }
                    await Task.Delay(20, deadline.Token);
                }
            }
            finally
            {
                trace.Complete();
                await trace.Completion.WaitAsync(TimeSpan.FromSeconds(10));
            }
            Assert.NotNull(path);
            var failed = LibraryArtworkTrace.Start("1", path)!;
            failed.Complete();
            await failed.Completion.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(File.Exists(path));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
