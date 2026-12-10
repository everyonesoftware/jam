using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Music.Core;
using Windows.Foundation;
using Windows.System;

namespace Music.App;

public sealed partial class MainWindow
{
    private const double QueueRowHeight = 68;
    private const double QueueWheelStep = 48;
    private QueueBody playedBody = null!, currentQueueBody = null!, upcomingBody = null!;
    private Grid queueSections = null!;
    private QueueScrollLayout queueScrollLayout;
    private double queueScrollOffset;
    private QueueSection? queueJumpTarget;
    private bool queueDirectJump;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? queueJumpTimer;
    private Action? queueShuffleAction;

    private void InitializeQueueSections()
    {
        queueSections = C<Grid>("QueueSections");
        playedBody = CreateQueueBody("PlayedList", "PlayedViewport", "PlayedSpace");
        currentQueueBody = CreateQueueBody("CurrentQueueList", "CurrentQueueViewport", "CurrentQueueSpace");
        upcomingBody = CreateQueueBody("QueueList", "UpNextViewport", "UpNextSpace");
        C<Button>("PlayedJump").Click += (_, _) => JumpQueue(QueueSection.Played);
        C<Button>("NowPlayingJump").Click += (_, _) => JumpQueue(QueueSection.NowPlaying);
        C<Button>("UpNextJump").Click += (_, _) => JumpQueue(QueueSection.UpNext);
        C<Button>("QueueShuffle").Click += (_, _) => queueShuffleAction?.Invoke();
        WireRepeatToggle(C<ToggleButton>("RepeatQueueButton"), RepeatMode.Queue);
        var repeatSong = C<ToggleButton>("RepeatSongButton");
        repeatSong.Content = ((char)Symbol.RepeatOne).ToString();
        WireRepeatToggle(repeatSong, RepeatMode.Song);

        queueSections.SizeChanged += (_, _) => MeasureQueueScroll();
        queueSections.Unloaded += (_, _) => StopQueueJump();
        queueSections.ManipulationMode = ManipulationModes.TranslateY | ManipulationModes.TranslateInertia;
        queueSections.ManipulationStarting += (_, args) =>
        {
            // Use a stationary coordinate space while the rows change height.
            args.Container = queueSections;
            StopQueueJump();
        };
        queueSections.AddHandler(UIElement.ManipulationDeltaEvent, new ManipulationDeltaEventHandler((_, args) =>
        {
            ScrollQueueBy(-args.Delta.Translation.Y);
            args.Handled = true;
        }), true);
        queueSections.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnQueueWheel), true);
        queueSections.PreviewKeyDown += (_, args) =>
        {
            var move = args.Key switch
            {
                VirtualKey.PageUp => -Math.Max(QueueWheelStep, queueScrollLayout.Room - QueueRowHeight),
                VirtualKey.PageDown => Math.Max(QueueWheelStep, queueScrollLayout.Room - QueueRowHeight),
                VirtualKey.Home => queueScrollLayout.Minimum - queueScrollOffset,
                VirtualKey.End => queueScrollLayout.Maximum - queueScrollOffset,
                VirtualKey.Up when args.OriginalSource is ButtonBase => -QueueWheelStep,
                VirtualKey.Down when args.OriginalSource is ButtonBase => QueueWheelStep,
                _ => double.NaN
            };
            if (double.IsNaN(move)) return;
            ScrollQueueBy(move);
            args.Handled = true;
        };
    }

    private QueueBody CreateQueueBody(string listName, string viewportName, string rowName)
    {
        var list = C<ListView>(listName);
        var viewport = C<Canvas>(viewportName);
        var body = new QueueBody(list, viewport, C<RowDefinition>(rowName));
        InitializeQueueList(list);
        ScrollViewer.SetHorizontalScrollMode(list, ScrollMode.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Hidden);
        void AttachScroller(object? sender, object args)
        {
            if (FindQueueScroller(list) is not { } scroller) return;
            list.LayoutUpdated -= AttachScroller;
            if (ReferenceEquals(body.Scroller, scroller)) return;
            body.Scroller = scroller;
            if (scroller.Content is UIElement content)
            {
                // Handle wheel below the native ScrollViewer in the bubble route, once.
                content.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnQueueWheel), true);
                content.ManipulationMode = ManipulationModes.TranslateY | ManipulationModes.TranslateInertia;
            }
            // The item's first realization or a replacement source can change the extent
            // after the frame is painted. Retry the anchor after the native view lays out.
            void AlignAfterLayout()
            {
                DispatcherQueue.TryEnqueue(() => { if (!closed) body.Align(); });
            }
            scroller.RegisterPropertyChangedCallback(ScrollViewer.ExtentHeightProperty, (_, _) => AlignAfterLayout());
            scroller.SizeChanged += (_, _) => AlignAfterLayout();
            body.Align();
        }
        // Loaded can precede the default ListView template in a collapsed pane.
        list.LayoutUpdated += AttachScroller;
        list.Loaded += (_, _) => AttachScroller(null, EventArgs.Empty);
        return body;
    }

    private static ScrollViewer? FindQueueScroller(DependencyObject element)
    {
        if (element is ScrollViewer scroller) return scroller;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (FindQueueScroller(VisualTreeHelper.GetChild(element, i)) is { } child) return child;
        return null;
    }

    private void OnQueueWheel(object sender, PointerRoutedEventArgs args)
    {
        if (args.Handled) return;
        var pointer = args.GetCurrentPoint(queueSections).Properties;
        if (pointer.IsHorizontalMouseWheel || pointer.MouseWheelDelta == 0) return;
        ScrollQueueBy(-QueueWheelStep * pointer.MouseWheelDelta / 120.0);
        args.Handled = true;
    }

    private void MeasureQueueScroll()
    {
        if (queueSections.ActualWidth <= 0 || C<Border>("QueuePane").Visibility != Visibility.Visible) return;
        double headerHeight = queueSections.RowDefinitions[0].Height.Value + queueSections.RowDefinitions[2].Height.Value + queueSections.RowDefinitions[4].Height.Value;
        double room = Math.Max(0, queueSections.ActualHeight - headerHeight);
        var next = new QueueScrollLayout(room, Math.Min(room, QueueRowHeight), playedBody.Extent, upcomingBody.Extent,
            EmptyPlayed: (playbackOrder?.Played.Count ?? 0) == 0);
        if (next != queueScrollLayout)
        {
            StopQueueJump();
            queueScrollOffset = next.Rebase(queueScrollLayout, queueScrollOffset);
            queueScrollLayout = next;
        }
        PaintQueueScroll();
    }

    private void ResetQueueScroll()
    {
        StopQueueJump();
        queueScrollOffset = 0;
    }

    private void ScrollQueueBy(double delta)
    {
        StopQueueJump();
        queueScrollOffset = Math.Clamp(queueScrollOffset + delta, queueScrollLayout.Minimum, queueScrollLayout.Maximum);
        PaintQueueScroll();
    }

    private void JumpQueue(QueueSection section)
    {
        if (queueJumpTarget == section || (!queueDirectJump && queueScrollLayout.IsExpanded(section, queueScrollOffset))) return;
        bool direct = queueScrollLayout.CanJumpAcrossLists && section != QueueSection.NowPlaying && (queueDirectJump || queueScrollLayout.IsExpanded(
            section == QueueSection.Played ? QueueSection.UpNext : QueueSection.Played, queueScrollOffset));
        StopQueueJump();
        double from = queueScrollOffset, to = queueScrollLayout.Target(section);
        if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            queueScrollOffset = to;
            PaintQueueScroll();
            return;
        }
        queueJumpTarget = section;
        queueDirectJump = direct;
        long start = Stopwatch.GetTimestamp();
        var tick = queueJumpTimer = DispatcherQueue.CreateTimer();
        tick.Interval = TimeSpan.FromMilliseconds(16);
        tick.Tick += (_, _) =>
        {
            if (!ReferenceEquals(queueJumpTimer, tick)) return;
            double t = Math.Min(1, Stopwatch.GetElapsedTime(start).TotalMilliseconds / 380);
            queueScrollOffset = t == 1 ? to : from + (to - from) * t * t * (3 - 2 * t);
            if (t == 1) StopQueueJump();
            PaintQueueScroll();
        };
        tick.Start();
    }

    private void StopQueueJump()
    {
        queueJumpTimer?.Stop();
        queueJumpTimer = null;
        queueJumpTarget = null;
        queueDirectJump = false;
    }

    private void PaintQueueScroll()
    {
        var frame = queueScrollLayout.At(queueScrollOffset, queueDirectJump);
        double width = queueSections.ActualWidth;
        playedBody.Paint(frame.Played, queueScrollLayout.Room, width, frame.Older, bottomAligned: true);
        currentQueueBody.Paint(frame.Current, QueueRowHeight, width, 0);
        upcomingBody.Paint(frame.Upcoming, queueScrollLayout.Room, width, frame.Later);
    }

    // Stable native list viewport preserves recycling while its outer clip grows. In
    // Played, the list sits against the clip bottom, with its most recent row last.
    private sealed class QueueBody(ListView list, Canvas viewport, RowDefinition row)
    {
        private readonly RectangleGeometry clip = new();
        private double scrollTarget;
        internal ListView List => list;
        internal ScrollViewer? Scroller { get; set; }
        internal double Extent => list.Items.Count * QueueRowHeight;

        internal void Paint(double visible, double capacity, double width, double relativeOffset, bool bottomAligned = false)
        {
            row.Height = new GridLength(visible);
            list.Visibility = visible > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (visible <= 0) return;
            if (!ReferenceEquals(viewport.Clip, clip)) viewport.Clip = clip;
            clip.Rect = new Rect(0, 0, width, visible);
            double height = Math.Min(Extent, capacity);
            list.Height = height;
            list.Width = width;
            Canvas.SetTop(list, bottomAligned ? visible - height : 0);
            scrollTarget = bottomAligned ? Math.Max(0, Extent - height - relativeOffset) : relativeOffset;
            Align();
        }

        internal void Align()
        {
            if (Scroller is not { } scroller || list.Visibility != Visibility.Visible) return;
            double target = Math.Clamp(scrollTarget, 0, scroller.ScrollableHeight);
            if (Math.Abs(scroller.VerticalOffset - target) > .25) scroller.ChangeView(null, target, null, true);
        }
    }
}
