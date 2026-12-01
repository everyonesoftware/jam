using EveryoneSoftware.WindowsCommon;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Music.Core;
using Windows.Foundation;

namespace Music.App;

public sealed partial class MainWindow
{
    private ShelfScrollHost? libraryScrollHost;
    private ScrollView LibraryScroll => C<ScrollView>("LibraryScroll");
    private bool UseLibraryViewport => page == "library" && client is not null && !offlineSettings.Offline;
    private StackPanel BrowseContent => UseLibraryViewport ? C<StackPanel>("LibraryPanel") : C<StackPanel>("BrowsePanel");

    private void ClearLibraryViewport()
    {
        ReleaseLibraryScrollHost();
        LibraryScroll.Visibility = Visibility.Collapsed;
        C<TextBlock>("StartupLibraryStatus").Visibility = Visibility.Collapsed;
        C<StackPanel>("LibraryPanel").Children.Clear();
    }

    private void ReleaseLibraryScrollHost()
    {
        libraryScrollHost?.Dispose();
        libraryScrollHost = null;
    }

    private StackPanel ClearBrowseContent()
    {
        var panel = BrowseContent;
        if (UseLibraryViewport)
        {
            // The shared host owns shelf bindings until disposal. Retire old
            // bindings with their rows rather than keeping every search alive.
            ReleaseLibraryScrollHost();
            libraryScrollHost = new ShelfScrollHost(LibraryScroll);
        }
        panel.Children.Clear();
        return panel;
    }

    private void SetBrowseViewport()
    {
        bool library = UseLibraryViewport;
        C<ScrollViewer>("MainScroll").Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        LibraryScroll.Visibility = library ? Visibility.Visible : Visibility.Collapsed;
        if (library) LibraryScroll.ScrollTo(0, 0, new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
        else C<ScrollViewer>("MainScroll").ChangeView(null, 0, null);
    }

    private static Grid CreateLibraryShelfHeader(HyperlinkButton heading, string title)
    {
        var arrows = new HorizontalShelf(heading, Sage);
        arrows.SetTitle(title);
        arrows.Header.Tag = arrows;
        return arrows.Header;
    }

    private void AddLibraryShelf(StackPanel section, IReadOnlyList<Card> cards, CancellationToken token)
    {
        var owner = connectionLease;
        long renderedVersion = browseResultsVersion;
        var view = new ItemsView
        {
            Layout = new StackLayout { Orientation = Orientation.Horizontal },
            ItemTemplate = new LibraryCardFactory(card => CardElement(card, "grid", token, deferArtwork: true)),
            ItemsSource = cards,
            SelectionMode = ItemsViewSelectionMode.None,
            IsItemInvokedEnabled = true
        };
        static void HideShelfScrollbars(ItemsView items)
        {
            if (items.ScrollView is not { } scroller) return;
            scroller.HorizontalScrollBarVisibility = ScrollingScrollBarVisibility.Hidden;
            scroller.VerticalScrollBarVisibility = ScrollingScrollBarVisibility.Hidden;
        }
        view.RegisterPropertyChangedCallback(ItemsView.ScrollViewProperty, static (sender, _) => HideShelfScrollbars((ItemsView)sender));
        HideShelfScrollbars(view);
        bool IsCurrent() => !closed && !token.IsCancellationRequested && UseLibraryViewport &&
            renderedVersion == browseResultsVersion && connectionGate.IsCurrent(owner);
        view.ItemInvoked += async (_, args) =>
        {
            if (IsCurrent() && args.InvokedItem is Card item) await OpenCollectionAsync(item.Value);
        };
        if (section.Children.OfType<Grid>().FirstOrDefault()?.Tag is HorizontalShelf arrows)
            arrows.Bind(view, libraryScrollHost!);
        section.Children.Add(view);
    }

    // ItemsView owns navigation/activation and container lifetime while
    // realizing artwork and menus only for the currently materialized cards.
    private sealed partial class LibraryCardFactory(Func<Card, FrameworkElement> createCard) : IElementFactory
    {
        public UIElement GetElement(ElementFactoryGetArgs args)
        {
            var container = new ItemContainer();
            var card = createCard((Card)args.Data);
            var host = new Grid();
            host.Children.Add(card);
            container.Child = host;
            container.ContextFlyout = card.ContextFlyout;
            AutomationProperties.SetName(container, AutomationProperties.GetName(card));
            return container;
        }

        public void RecycleElement(ElementFactoryRecycleArgs args)
        {
            var container = (ItemContainer)args.Element;
            container.ContextFlyout?.Hide();
            container.ContextFlyout = null;
            AutomationProperties.SetName(container, "");
            // WinUI rejects a null ItemContainer.Child. Release the card from
            // its host instead, keeping the container's child non-null.
            if (container.Child is Grid host) host.Children.Clear();
            // Without a recycle pool, the factory is responsible for removing
            // the old container from the repeater's children.
            if ((args.Parent ?? VisualTreeHelper.GetParent(container)) is Panel parent)
                parent.Children.Remove(container);
        }
    }

    private static int TraceLibraryCard(object value) => LibraryArtworkTrace.Current?.Begin(value switch
    {
        Playlist => ArtworkTraceEvent.PlaylistCardCreated,
        Artist => ArtworkTraceEvent.ArtistCardCreated,
        _ => ArtworkTraceEvent.AlbumCardCreated
    }) ?? 0;

    private static void WatchLibraryCoverViewport(FrameworkElement element, LibraryArtworkTrace? trace, int traceCard)
    {
        if (trace is null) return;
        bool Sample()
        {
            int viewport = CoverViewport(element);
            if (viewport == 0) return false;
            trace.Record(ArtworkTraceEvent.CoverViewportSample, traceCard, viewport);
            return true;
        }
        void AfterLayout(object? sender, object args)
        {
            if (Sample()) element.LayoutUpdated -= AfterLayout;
        }
        element.Loaded += (_, _) =>
        {
            element.LayoutUpdated -= AfterLayout;
            if (!Sample()) element.LayoutUpdated += AfterLayout;
        };
        element.Unloaded += (_, _) => element.LayoutUpdated -= AfterLayout;
    }

    // This is a geometry sample, not a compositor or screen-paint measurement.
    private static int CoverViewport(FrameworkElement element)
    {
        try
        {
            if (!element.IsLoaded || element.ActualWidth <= 0 || element.ActualHeight <= 0 || element.XamlRoot is not { } root) return 0;
            var bounds = element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            bounds.Intersect(new Rect(0, 0, root.Size.Width, root.Size.Height));
            for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
            {
                if (node is not FrameworkElement ancestor) continue;
                if (ancestor.Visibility != Visibility.Visible) return 1;
                if (ancestor is ScrollView or ScrollViewer)
                    bounds.Intersect(ancestor.TransformToVisual(null).TransformBounds(new Rect(0, 0, ancestor.ActualWidth, ancestor.ActualHeight)));
            }
            return bounds.Width > 1 && bounds.Height > 1 ? 2 : 1;
        }
        catch (Exception) { return 0; /* A detached visual has no sample. */ }
    }

    private void BindLibraryCover(Image image, string? artId, CancellationToken token, int traceCard)
    {
        var trace = traceCard != 0 ? LibraryArtworkTrace.Current : null;
        if (string.IsNullOrWhiteSpace(artId)) { trace?.Record(ArtworkTraceEvent.CoverMissing, traceCard); return; }
        if (client is not { } target) return;
        WatchLibraryCoverViewport(image, trace, traceCard);
        var owner = connectionLease;
        CancellationTokenSource? lifetime = null;
        void Release()
        {
            lifetime?.Cancel();
            lifetime?.Dispose();
            lifetime = null;
            image.Source = null;
        }
        image.Loaded += async (_, _) =>
        {
            Release();
            if (closed || offlineSettings.Offline || token.IsCancellationRequested || !connectionGate.IsCurrent(owner)) return;
            trace?.Record(ArtworkTraceEvent.CoverLoaded, traceCard);
            lifetime = CancellationTokenSource.CreateLinkedTokenSource(token, owner.Token);
            var active = lifetime;
            await artwork.SetAsync(image, artId, target, lifetime.Token, traceCard);
            if (trace is not null && ReferenceEquals(lifetime, active) && !active.IsCancellationRequested && image.Source is not null)
                trace.Record(ArtworkTraceEvent.CoverDisplayReady, traceCard, CoverViewport(image));
        };
        image.Unloaded += (_, _) =>
        {
            trace?.Record(ArtworkTraceEvent.CoverUnloaded, traceCard);
            Release();
        };
    }
}
