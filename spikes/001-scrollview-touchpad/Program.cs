using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ScrollViewLab;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(callback =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new LabApp();
        });
    }
}

public sealed partial class LabApp : Application, IXamlMetadataProvider
{
    private readonly Microsoft.UI.Xaml.XamlTypeInfo.XamlControlsXamlMetaDataProvider metadata = new();
    private Window? window;
    [DllImport("user32.dll")]
    private static extern nint GetWindowDpiAwarenessContext(nint hwnd);
    [DllImport("user32.dll")]
    private static extern int AreDpiAwarenessContextsEqual(nint first, nint second);
    public IXamlType GetXamlType(Type type) => metadata.GetXamlType(type);
    public IXamlType GetXamlType(string name) => metadata.GetXamlType(name);
    public XmlnsDefinition[] GetXmlnsDefinitions() => metadata.GetXmlnsDefinitions();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        bool smoke = Environment.GetCommandLineArgs().Contains("--smoke");
        if (smoke) UnhandledException += (_, e) => File.WriteAllText("scrollview-error.txt", e.Exception.ToString());
        Resources.MergedDictionaries.Add(new XamlControlsResources());
        window = new Window { Title = "ScrollView Touchpad Lab · Wheel Diagnostics" };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1024, 760));
        window.Content = BuildLab(smoke);
        window.Activate();
    }

    private Grid BuildLab(bool smoke)
    {
        var layout = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        var header = new StackPanel { Padding = new Thickness(20, 12, 20, 12), Spacing = 8 };
        header.Children.Add(new TextBlock { Text = "ScrollView Touchpad Lab", FontSize = 24 });
        header.Children.Add(new TextBlock
        {
            Text = "Over the cards: start on one axis, pause, then turn without lifting. Lift before trying the other direction.",
            TextWrapping = TextWrapping.Wrap
        });
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var rails = new CheckBox { Content = "Rails enabled", IsChecked = true };
        var chain = new ComboBox { Header = "Shelf → page vertical chaining" };
        foreach (var mode in Enum.GetValues<ScrollingChainMode>()) chain.Items.Add(mode);
        chain.SelectedItem = ScrollingChainMode.Auto;
        var reset = new Button { Content = "Center offsets", VerticalAlignment = VerticalAlignment.Bottom };
        var readout = new TextBlock { FontFamily = new FontFamily("Consolas") };
        var wheelReadout = new TextBlock { Text = "Wheel events: 0", FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap };
        var routeWheel = new CheckBox { Content = "Route wheel explicitly (plain → page, Shift or tilt over shelf → shelf)" };
        controls.Children.Add(rails);
        controls.Children.Add(chain);
        controls.Children.Add(reset);
        header.Children.Add(controls);
        header.Children.Add(readout);
        header.Children.Add(routeWheel);
        header.Children.Add(wheelReadout);
        layout.Children.Add(header);

        var page = new ScrollView
        {
            ContentOrientation = ScrollingContentOrientation.Vertical,
            HorizontalScrollMode = ScrollingScrollMode.Disabled,
            VerticalScrollMode = ScrollingScrollMode.Enabled
        };
        var shelf = new ScrollView
        {
            ContentOrientation = ScrollingContentOrientation.Horizontal,
            HorizontalScrollMode = ScrollingScrollMode.Enabled,
            VerticalScrollMode = ScrollingScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollingScrollBarVisibility.Auto
        };
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        for (int i = 1; i <= 40; i++)
        {
            cards.Children.Add(new Border
            {
                Width = 132, Height = 124, CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(255, (byte)(45 + i * 7 % 70), (byte)(72 + i * 11 % 80), (byte)(95 + i * 17 % 95))),
                Child = new TextBlock
                {
                    Text = $"Album {i:00}", Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            });
        }
        shelf.Content = cards;
        var content = new StackPanel { Padding = new Thickness(20), Spacing = 10, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        for (int i = 1; i <= 5; i++) content.Children.Add(PageMarker(i));
        content.Children.Add(new TextBlock { Text = "Albums · test over this shelf", FontSize = 20 });
        content.Children.Add(shelf);
        for (int i = 6; i <= 45; i++) content.Children.Add(PageMarker(i));
        page.Content = content;
        Grid.SetRow(page, 1);
        layout.Children.Add(page);

        void UpdateOffsets() => readout.Text = $"Shelf X: {shelf.HorizontalOffset,7:F1}    Page Y: {page.VerticalOffset,7:F1}  (DIPs)";
        void ApplySettings()
        {
            var rail = rails.IsChecked == true ? ScrollingRailMode.Enabled : ScrollingRailMode.Disabled;
            shelf.HorizontalScrollRailMode = rail;
            shelf.VerticalScrollRailMode = rail;
            page.HorizontalScrollRailMode = rail;
            page.VerticalScrollRailMode = rail;
            if (chain.SelectedItem is ScrollingChainMode mode) shelf.VerticalScrollChainMode = mode;
        }
        var immediate = new ScrollingScrollOptions(ScrollingAnimationMode.Disabled, ScrollingSnapPointsMode.Ignore);
        int wheelEvents = 0;
        void SetWheelRouting()
        {
            page.IgnoredInputKinds = shelf.IgnoredInputKinds = routeWheel.IsChecked == true
                ? ScrollingInputKinds.MouseWheel : ScrollingInputKinds.None;
            wheelEvents = 0;
            wheelReadout.Text = "Wheel events: 0";
        }
        bool IsInside(DependencyObject? source, DependencyObject target)
        {
            for (var element = source; element is not null; element = VisualTreeHelper.GetParent(element))
                if (ReferenceEquals(element, target)) return true;
            return false;
        }
        layout.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
        {
            var point = e.GetCurrentPoint(layout);
            var properties = point.Properties;
            var source = e.OriginalSource as DependencyObject;
            bool inShelf = IsInside(source, shelf);
            bool inPage = inShelf || IsInside(source, page);
            bool horizontal = properties.IsHorizontalMouseWheel;
            bool shift = (e.KeyModifiers & Windows.System.VirtualKeyModifiers.Shift) != 0;
            int delta = properties.MouseWheelDelta;
            bool handled = e.Handled;
            string area = inShelf ? "shelf" : inPage ? "page" : "header";
            string routed = "none";
            if (routeWheel.IsChecked == true && inPage && delta != 0)
            {
                double amount = delta / 120.0 * 48;
                if (inShelf && (horizontal || shift))
                {
                    shelf.ScrollBy(horizontal ? amount : -amount, 0, immediate);
                    routed = "shelf";
                }
                else if (!horizontal && !shift)
                {
                    page.ScrollBy(0, -amount, immediate);
                    routed = "page";
                }
                e.Handled = routed != "none" || handled;
            }
            wheelReadout.Text = $"Wheel {++wheelEvents} · {area} · {(horizontal ? "H" : "V")} {delta} · handled: {handled} · routed: {routed} · at {point.Position.X:F0},{point.Position.Y:F0} DIPs · scale {layout.XamlRoot.RasterizationScale:P0}";
        }), handledEventsToo: true);
        void CenterOffsets()
        {
            shelf.ScrollTo(300, 0, immediate);
            page.ScrollTo(0, 175, immediate);
        }
        ApplySettings();
        rails.Checked += (_, _) => ApplySettings();
        rails.Unchecked += (_, _) => ApplySettings();
        chain.SelectionChanged += (_, _) => ApplySettings();
        routeWheel.Checked += (_, _) => SetWheelRouting();
        routeWheel.Unchecked += (_, _) => SetWheelRouting();
        reset.Click += (_, _) => CenterOffsets();
        shelf.ViewChanged += (_, _) => UpdateOffsets();
        page.ViewChanged += (_, _) => UpdateOffsets();
        var initialOffsetTimer = layout.DispatcherQueue.CreateTimer();
        initialOffsetTimer.Interval = TimeSpan.FromMilliseconds(800);
        initialOffsetTimer.IsRepeating = false;
        initialOffsetTimer.Tick += (_, _) => { CenterOffsets(); UpdateOffsets(); };
        layout.Loaded += (_, _) => initialOffsetTimer.Start();
        if (smoke)
        {
            var timer = layout.DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(3);
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window!);
                bool perMonitorV2 = AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(hwnd), -4) != 0;
                if (!perMonitorV2 || page.ScrollableHeight <= 0 || shelf.ScrollableWidth <= 0 ||
                    Math.Abs(page.VerticalOffset - 175) > 1 || Math.Abs(shelf.HorizontalOffset - 300) > 1)
                {
                    File.WriteAllText("scrollview-error.txt", $"Unexpected test geometry: {readout.Text}; extents X={shelf.ScrollableWidth}, Y={page.ScrollableHeight}; PerMonitorV2={perMonitorV2}");
                    window!.Close();
                    return;
                }
                File.WriteAllText("scrollview-smoke.txt", $"{readout.Text}; PerMonitorV2={perMonitorV2}");
                window!.Close();
            };
            layout.Loaded += (_, _) => timer.Start();
        }
        return layout;
    }

    private static Border PageMarker(int number) => new()
    {
        Height = 42,
        Background = new SolidColorBrush(Color.FromArgb(35, 120, 145, 160)),
        Child = new TextBlock { Text = $"    Page marker {number:00}", VerticalAlignment = VerticalAlignment.Center }
    };
}
