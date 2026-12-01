using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Music.Core;
using Windows.Storage.Streams;

namespace Music.App;

internal sealed class ArtworkLoader
{
    private readonly SemaphoreSlim slots = new(4, 4);
    private readonly Dictionary<string, byte[]> cache = new();
    private readonly Queue<string> order = new();
    private long cachedBytes;
    private const long MaximumCacheBytes = 24 * 1024 * 1024;
    private const int MaximumImageBytes = 8 * 1024 * 1024;
    public void Clear() { cache.Clear(); order.Clear(); cachedBytes = 0; }

    // Called on the UI context; cache entries and image assignments stay there.
    // Cache contains only bytes; no authenticated URL can enter a XAML property.
    public async Task SetAsync(Image image, string? id, NavidromeClient client, CancellationToken token, int traceCard = 0)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        var trace = traceCard != 0 ? LibraryArtworkTrace.Current : null;
        int attempt = trace?.Begin(ArtworkTraceEvent.CoverQueued, traceCard) ?? 0;
        try
        {
            await slots.WaitAsync(token);
            try
            {
                trace?.Record(ArtworkTraceEvent.CoverSlotAcquired, attempt);
                token.ThrowIfCancellationRequested();
                if (!cache.TryGetValue(id, out var bytes))
                {
                    trace?.Record(ArtworkTraceEvent.CoverDownloadStarted, attempt);
                    var request = client.GetCoverArtAsync(id, token);
                    bytes = await (trace is null ? request : trace.ObserveDownloadAsync(request, attempt));
                    trace?.Record(ArtworkTraceEvent.CoverDownloadResumed, attempt);
                    token.ThrowIfCancellationRequested();
                    if (bytes.Length == 0 || bytes.Length > MaximumImageBytes)
                    {
                        trace?.Record(ArtworkTraceEvent.CoverRejected, attempt);
                        return;
                    }
                    while (order.Count > 0 && (cache.Count >= 96 || cachedBytes + bytes.Length > MaximumCacheBytes))
                    {
                        var oldest = order.Dequeue();
                        if (cache.Remove(oldest, out var removed)) cachedBytes -= removed.Length;
                    }
                    // Two concurrent requests may have completed for the same id.
                    if (!cache.ContainsKey(id)) { cache[id] = bytes; order.Enqueue(id); cachedBytes += bytes.Length; }
                }
                else trace?.Record(ArtworkTraceEvent.CoverCacheHit, attempt, bytes.Length);
                token.ThrowIfCancellationRequested();
                trace?.Record(ArtworkTraceEvent.CoverStreamStarted, attempt);
                using var stream = new InMemoryRandomAccessStream();
                using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
                { writer.WriteBytes(bytes); await writer.StoreAsync(); writer.DetachStream(); }
                stream.Seek(0);
                var bitmap = new BitmapImage { DecodePixelWidth = 320 };
                trace?.Record(ArtworkTraceEvent.CoverDecodeStarted, attempt);
                var decode = bitmap.SetSourceAsync(stream);
                if (trace is null) await decode;
                else await trace.ObserveDecodeAsync(decode.AsTask(), attempt);
                token.ThrowIfCancellationRequested();
                image.Source = bitmap;
                trace?.Record(ArtworkTraceEvent.CoverAssigned, attempt);
            }
            finally { slots.Release(); }
        }
        catch (OperationCanceledException) { trace?.Record(ArtworkTraceEvent.CoverCanceled, attempt); }
        catch { trace?.Record(ArtworkTraceEvent.CoverFailed, attempt); /* Never log transport exceptions. */ }
    }
}
