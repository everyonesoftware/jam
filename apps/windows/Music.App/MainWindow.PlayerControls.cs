using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Music.App;

public sealed partial class MainWindow
{
    private void InitializePlayerControls()
    {
        JamThemeBrushes.StyleFilledButton(C<Button>("PlayButton"));
        var queueButton = C<Button>("QueueButton");
        var queueLabel = C<TextBlock>("QueueButtonLabel");
        var transport = C<Grid>("PlayerTransportRow");
        var leading = C<Grid>("PlayerTransportLeading");
        C<Grid>("PlayerComposition").SizeChanged += (_, args) =>
        {
            bool compact = args.NewSize.Width < 704;
            queueLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            queueButton.Width = compact ? 52 : double.NaN;
            // Cap the metadata's measured width before its natural text size can push Queue out of the footer.
            double remaining = args.NewSize.Width - transport.ColumnDefinitions[1].Width.Value - 2 * transport.ColumnSpacing;
            double trailing = Math.Max(remaining / 2, transport.ColumnDefinitions[2].MinWidth);
            leading.MaxWidth = Math.Max(0, remaining - trailing);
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
