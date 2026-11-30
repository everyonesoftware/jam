using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Music.App;

// Opt-in observer only: no input or view mutations and no file I/O during a gesture.
internal sealed class ShelfInputTrace
{
    private const int MaxEntries = 8192;
    private readonly List<string> entries = [];
    private int nextShelf;
    private bool truncated;

    public static ShelfInputTrace? FromCommandLine() =>
        Environment.GetCommandLineArgs().Contains("--trace-shelf-input", StringComparer.Ordinal) ? new() : null;

    public void Observe(ListViewBase view, Func<ScrollViewer> getPage)
    {
        Action? detach = null;
        void Attach()
        {
            if (detach is not null) return;
            if (FindScroller(view) is not { } row) return;
            var page = getPage();
            int shelf = ++nextShelf;
            void Sample(string kind) => Record(shelf, FormattableString.Invariant(
                $"{kind} rowX={row.HorizontalOffset:F2} pageY={page.VerticalOffset:F2} rowMode={row.HorizontalScrollMode}"));
            void RowStart(object? _, object args) => Sample("row-pan-start");
            void RowEnd(object? _, object args) => Sample("row-pan-end");
            void PageStart(object? _, object args) => Sample("page-pan-start");
            void PageEnd(object? _, object args) => Sample("page-pan-end");
            void RowView(object? _, ScrollViewerViewChangedEventArgs e) => Sample(e.IsIntermediate ? "row-moving" : "row-settled");
            void PageView(object? _, ScrollViewerViewChangedEventArgs e) => Sample(e.IsIntermediate ? "page-moving" : "page-settled");
            PointerEventHandler wheel = (_, e) =>
            {
                var point = e.GetCurrentPoint(null);
                Sample(FormattableString.Invariant($"wheel device={point.PointerDeviceType} horizontal={point.Properties.IsHorizontalMouseWheel} delta={point.Properties.MouseWheelDelta} handled={e.Handled}"));
            };
            view.AddHandler(UIElement.PointerWheelChangedEvent, wheel, handledEventsToo: true);
            row.DirectManipulationStarted += RowStart;
            row.DirectManipulationCompleted += RowEnd;
            row.ViewChanged += RowView;
            page.DirectManipulationStarted += PageStart;
            page.DirectManipulationCompleted += PageEnd;
            page.ViewChanged += PageView;
            Sample("attached");
            detach = () =>
            {
                view.RemoveHandler(UIElement.PointerWheelChangedEvent, wheel);
                row.DirectManipulationStarted -= RowStart;
                row.DirectManipulationCompleted -= RowEnd;
                row.ViewChanged -= RowView;
                page.DirectManipulationStarted -= PageStart;
                page.DirectManipulationCompleted -= PageEnd;
                page.ViewChanged -= PageView;
            };
        }
        view.Loaded += (_, _) => Attach();
        view.Unloaded += (_, _) => { detach?.Invoke(); detach = null; };
        if (view.IsLoaded) Attach();
    }

    private void Record(int shelf, string sample)
    {
        if (entries.Count < MaxEntries) entries.Add(FormattableString.Invariant($"{Environment.TickCount64} shelf={shelf} {sample}"));
        else truncated = true;
    }

    public void Save(uint? nativeTouchpadBatches = null)
    {
        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EveryoneSoftware", "Music");
            Directory.CreateDirectory(directory);
            File.WriteAllLines(Path.Combine(directory, "Music-scroll-trace.txt"),
                new[] { $"Music shelf input trace v1; app={typeof(ShelfInputTrace).Assembly.GetName().Version}; truncated={truncated}; nativeTouchpadBatches={nativeTouchpadBatches?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unattached"}" }.Concat(entries));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer scroller) return scroller;
            if (FindScroller(child) is { } descendant) return descendant;
        }
        return null;
    }
}
