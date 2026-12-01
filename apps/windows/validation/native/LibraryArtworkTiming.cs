#if MUSIC_NATIVE_ACCEPTANCE
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Music.Core;
using Windows.Foundation;
using Windows.Graphics;

namespace Music.App;

internal sealed class LibraryArtworkTiming
{
    internal static string? Output => Environment.GetEnvironmentVariable("MUSIC_LIBRARY_ARTWORK_TIMING");
    internal static bool IsRequested => !string.IsNullOrWhiteSpace(Output);
    internal static LibraryArtworkTiming? Active { get; set; }
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Dictionary<Image, Cover> covers = new();
    internal double Now => clock.Elapsed.TotalMilliseconds;

    internal sealed class Cover(string id)
    {
        public string Id { get; } = id;
        public List<double> Loaded { get; } = [];
        public List<double> Unloaded { get; } = [];
        public double? VisibleSince { get; set; }
        public List<Attempt> Attempts { get; } = [];
    }

    internal sealed class Attempt(LibraryArtworkTiming timing)
    {
        public Dictionary<string, double> Ms { get; } = new() { ["queued"] = timing.Now };
        internal void Mark(string phase) => Ms[phase] = timing.Now;
    }

    internal void Watch(Image image, string? id)
    {
        if (id is null) return;
        var cover = new Cover(id);
        covers.Add(image, cover);
        image.Loaded += (_, _) => cover.Loaded.Add(Now);
        image.Unloaded += (_, _) => { cover.Unloaded.Add(Now); cover.VisibleSince = null; };
    }

    internal Attempt? Begin(Image image)
    {
        if (!covers.TryGetValue(image, out var cover)) return null;
        var attempt = new Attempt(this);
        cover.Attempts.Add(attempt);
        return attempt;
    }

    internal Cover[] Sample(FrameworkElement viewport)
    {
        var visible = new List<Cover>();
        foreach (var (image, cover) in covers)
        {
            bool intersects = IsInViewport(image, viewport);
            if (intersects) { cover.VisibleSince ??= Now; visible.Add(cover); }
            else cover.VisibleSince = null;
        }
        return visible.OrderBy(cover => cover.Id, StringComparer.Ordinal).ToArray();
    }

    private static bool IsInViewport(Image image, FrameworkElement viewport)
    {
        if (!image.IsLoaded || image.ActualWidth <= 0 || image.ActualHeight <= 0) return false;
        var bounds = image.TransformToVisual(null).TransformBounds(new Rect(0, 0, image.ActualWidth, image.ActualHeight));
        for (DependencyObject? node = image; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not FrameworkElement element) continue;
            if (element.Visibility != Visibility.Visible) return false;
            if (element is ScrollViewer or ScrollView)
            {
                var clip = element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                bounds.Intersect(clip);
                if (bounds.Width <= 1 || bounds.Height <= 1) return false;
            }
            if (ReferenceEquals(element, viewport)) return true;
        }
        return false;
    }

    internal Cover[] Snapshot() => covers.Values.ToArray();

    internal sealed partial class Fixture(int latencyMs) : HttpMessageHandler
    {
        internal const int Playlists = 64, Albums = 96;
        private readonly byte[] bitmap = MakeBitmap();
        private static readonly string playlistJson = Cards("playlist", Playlists);
        private static readonly string albumJson = Cards("album", Albums);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri?.Host != "music-art-timing.invalid") throw new InvalidOperationException("Unexpected fixture host");
            if (request.RequestUri.AbsolutePath == "/rest/getCoverArt.view")
            {
                if (latencyMs != 0) await Task.Delay(latencyMs, token).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bitmap) };
            }
            string data = request.RequestUri.AbsolutePath switch
            {
                "/rest/getAlbumList2.view" => "\"albumList2\":{\"album\":" + albumJson + "}",
                "/rest/getPlaylists.view" => "\"playlists\":{\"playlist\":" + playlistJson + "}",
                "/rest/getArtists.view" => "\"artists\":{\"index\":[]}",
                "/rest/search3.view" => "\"searchResult3\":{\"song\":[]}",
                _ => throw new InvalidOperationException("Unexpected fixture endpoint")
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"subsonic-response\":{\"status\":\"ok\"," + data + "}}", Encoding.UTF8, "application/json")
            };
        }

        private static string Cards(string kind, int count) => JsonSerializer.Serialize(Enumerable.Range(0, count).Select(i =>
            new { id = $"{kind}-{i:D3}", coverArt = $"{kind}-{i:D3}", name = $"Fixture {kind} {i:D3}", songCount = 2, artist = "Fixture", year = 2026 }));

        private static byte[] MakeBitmap()
        {
            const int side = 512, pixels = side * side * 3;
            using var stream = new MemoryStream(54 + pixels);
            using var writer = new BinaryWriter(stream);
            writer.Write((ushort)0x4d42); writer.Write(54 + pixels); writer.Write(0); writer.Write(54);
            writer.Write(40); writer.Write(side); writer.Write(side); writer.Write((ushort)1); writer.Write((ushort)24);
            writer.Write(0); writer.Write(pixels); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
            var colors = new byte[pixels];
            new Random(740).NextBytes(colors);
            writer.Write(colors);
            return stream.ToArray();
        }
    }
}

public sealed partial class MainWindow
{
    internal async Task RunLibraryArtworkTimingAsync()
    {
        string output = LibraryArtworkTiming.Output!;
        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
        LibraryArtworkTiming.Cover[] visible = [];
        string phase = "fixture";
        int latency = 0;
        try
        {
            latency = int.Parse(Environment.GetEnvironmentVariable("MUSIC_LIBRARY_ARTWORK_LATENCY")!);
            AppWindow.MoveAndResize(new RectInt32(20, 20, 1240, 870));
            using var http = new HttpClient(new LibraryArtworkTiming.Fixture(latency));
            var profile = new ConnectionProfile("art-timing-fixture", "Artwork timing fixture", "https://music-art-timing.invalid", "fixture-user");
            var target = new NavidromeClient(profile, "fixture-only-password", http);
            var library = await ReadLibraryAsync(target, CancellationToken.None);
            if (library.Albums.Count != LibraryArtworkTiming.Fixture.Albums || library.Playlists.Count != LibraryArtworkTiming.Fixture.Playlists)
                throw new InvalidOperationException("Incomplete catalog");
            ActivateConnection(profile, target, library.Albums, library.Playlists);
            timer.Stop();

            phase = "navigate";
            var timing = LibraryArtworkTiming.Active = new LibraryArtworkTiming();
            await NavigateAsync("library", remember: false);
            phase = "visible-artwork";
            var legacy = C<ScrollViewer>("MainScroll");
            FrameworkElement viewport = legacy.Visibility == Visibility.Visible ? legacy : C<ScrollView>("LibraryScroll");
            string[] prior = [];
            double changed = timing.Now;
            while (timing.Now < 20000)
            {
                visible = timing.Sample(viewport);
                var ids = visible.Select(cover => cover.Id).ToArray();
                if (!ids.SequenceEqual(prior)) { prior = ids; changed = timing.Now; }
                if (timing.Now - changed >= 120 && ids.Distinct().Count() == ids.Length &&
                    ids.Count(id => id.StartsWith("album-", StringComparison.Ordinal)) >= 3 &&
                    ids.Count(id => id.StartsWith("playlist-", StringComparison.Ordinal)) >= 3 &&
                    visible.All(cover => cover.Attempts.LastOrDefault()?.Ms.ContainsKey("sourceAssigned") == true))
                {
                    var ready = visible.Select(cover => Math.Max(cover.VisibleSince!.Value, cover.Attempts[^1].Ms["sourceAssigned"])).ToArray();
                    File.WriteAllText(output, JsonSerializer.Serialize(new
                    {
                        status = "passed", version, latency, firstMs = ready.Min(), lastMs = ready.Max(),
                        viewportWidth = viewport.ActualWidth, viewportHeight = viewport.ActualHeight,
                        visible = ids, covers = timing.Snapshot()
                    }));
                    return;
                }
                await Task.Delay(15);
            }
            throw new TimeoutException("Visible covers did not settle");
        }
        catch (Exception error)
        {
            File.WriteAllText(output, JsonSerializer.Serialize(new
            {
                status = "failed", phase, version, latency, error = error.ToString(),
                visible = visible.Select(cover => cover.Id), covers = LibraryArtworkTiming.Active?.Snapshot()
            }));
        }
        finally
        {
            LibraryArtworkTiming.Active = null;
            Close();
        }
    }
}
#endif
