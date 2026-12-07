using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Music.App;

public sealed partial class MainWindow
{
    private const double MinimumPlayerWidth = 320;

    private void InitializePlayerControls()
    {
        JamThemeBrushes.StyleFilledButton(C<Button>("PlayButton"));
        var queueButton = C<Button>("QueueButton");
        var queueLabel = C<TextBlock>("QueueButtonLabel");
        var transport = C<Grid>("PlayerTransportRow");
        var leading = C<Grid>("PlayerTransportLeading");
        var previous = C<Button>("PreviousButton");
        var next = C<Button>("NextButton");
        var timeline = C<Grid>("PlayerTimeline");
        var output = C<Button>("OutputButton");
        var outputLabels = C<StackPanel>("PlayerOutputLabels");
        var composition = C<Grid>("PlayerComposition");
        XamlRoot? observedRoot = null;
        void UpdateMinimumWindowWidth()
        {
            if (observedRoot is not { } xamlRoot || AppWindow.Presenter is not OverlappedPresenter presenter) return;
            // Include the footer's horizontal padding and the actual nonclient frame.
            double clientWidth = MinimumPlayerWidth + 36;
            int frame = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
            int minimum = frame + (int)Math.Ceiling(clientWidth * xamlRoot.RasterizationScale);
            if (presenter.PreferredMinimumWidth != minimum)
                presenter.PreferredMinimumWidth = minimum;
        }
        void PlayerRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateMinimumWindowWidth();
        composition.Loaded += (_, _) =>
        {
            if (observedRoot is not null) observedRoot.Changed -= PlayerRootChanged;
            observedRoot = composition.XamlRoot;
            if (observedRoot is not null) observedRoot.Changed += PlayerRootChanged;
            UpdateMinimumWindowWidth();
        };
        composition.Unloaded += (_, _) =>
        {
            if (observedRoot is not null) observedRoot.Changed -= PlayerRootChanged;
            observedRoot = null;
        };
        composition.SizeChanged += (_, args) =>
        {
            double width = args.NewSize.Width;
            bool compact = width < 704;
            bool tight = width < 400;
            queueLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            queueButton.Width = compact ? 52 : double.NaN;
            previous.Width = next.Width = tight ? 28 : 36;
            transport.ColumnSpacing = tight ? 6 : 10;
            // Cap the metadata's measured width before its natural text size can push Queue out of the footer.
            double remaining = width - transport.ColumnDefinitions[1].Width.Value - 2 * transport.ColumnSpacing;
            leading.MaxWidth = Math.Max(0, remaining / 2);

            bool compactRating = width < 840;
            // Reserve side gutters for Queue (including its label) and the output button.
            double gutter = tight ? 56 : compact ? 62 : 130;
            timeline.Width = Math.Max(0, Math.Min(620, Math.Min(width * (compactRating ? .65 : .54), width - 2 * gutter)));
            output.MaxWidth = Math.Clamp((width - timeline.Width) / 2 - 8, 0, 320);
            outputLabels.Visibility = output.MaxWidth < 106 ? Visibility.Collapsed : Visibility.Visible;
            SetPlayerRatingCompact(compactRating);
        };
        var slider = C<Slider>("SeekSlider");
        slider.Loaded += (_, _) =>
        {
            slider.ApplyTemplate();
            ApplyPlayerSliderThumb(slider);
        };
    }

    private void ApplyPlayerSliderThumb(DependencyObject element)
    {
        if (element is Thumb { Name: "HorizontalThumb" } thumb)
        {
            // Keep the SDK Slider template and its drag, keyboard, focus and color
            // states. Only replace the circular thumb artwork, not its hit target.
            thumb.Width = 24;
            thumb.Height = 32;
            thumb.Template = (ControlTemplate)root.Resources["PlayerSliderThumbTemplate"];
            return;
        }
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
            ApplyPlayerSliderThumb(VisualTreeHelper.GetChild(element, index));
    }
}
