using EveryoneSoftware.WindowsCommon;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Velopack.Locators;
using Path = System.IO.Path;

namespace Music.App;

public sealed partial class MainWindow
{
    private readonly IReadOnlyDictionary<JamThemeChoice, JamThemePalette> jamPalettes = JamThemePalette.LoadEmbedded();
    private string? ThemePreferencePath
    {
        get
        {
#if MUSIC_NATIVE_ACCEPTANCE
            if (NativeAcceptance.IsRequested) return NativeAcceptance.ThemePreferencePath;
#endif
            return Path.Combine(ProfileStore.LocalDirectoryPath, "theme-choice");
        }
    }
    private JamThemeChoice jamChoice;
    private ThemeSettings? jamSystemTheme;
    private string? appliedJamIcon;
    private readonly TaskbarRelaunch jamTaskbarIcon = new("Jam", "Music.exe", () =>
    {
        var locator = VelopackLocator.Current;
        return (locator.RootAppDir, locator.AppUserModelId);
    });
    private readonly List<(string Flavor, SolidColorBrush Brush)> jamSwatches = [];
    private readonly HashSet<ContentDialog> jamDialogs = [];

    private void InitializeJamTheme()
    {
        jamChoice = ThemePreferencePath is { } path ? JamThemeChoice.Read(path) : JamThemeChoice.Default;
        jamSystemTheme = ThemeSettings.CreateForWindowId(AppWindow.Id);
        jamSystemTheme.Changed += JamSystemThemeChanged;
        UpdateJamTheme();

        var modeHost = C<Grid>("ThemeModes");
        int column = 0;
        foreach (string mode in new[] { "dark", "light" })
        {
            string label = mode == "dark" ? "Dark" : "Light";
            var button = ThemeModeButton(label, jamChoice.Mode == mode);
            Grid.SetColumn(button, column++);
            modeHost.Children.Add(button);
            button.Checked += (_, _) => SelectJamTheme(jamChoice with { Mode = mode });
        }

        var picker = C<ComboBox>("ThemeFlavor");
        foreach (string flavor in JamThemeChoice.Flavors)
        {
            string label = char.ToUpperInvariant(flavor[0]) + flavor[1..];
            var swatch = new SolidColorBrush();
            var dot = new Ellipse
            {
                Width = 13, Height = 13, Fill = swatch, Stroke = JamThemeBrushes.Border,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            AutomationProperties.SetAccessibilityView(dot, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(dot);
            content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            var item = new ComboBoxItem { Content = content, Tag = flavor };
            AutomationProperties.SetName(item, label);
            jamSwatches.Add((flavor, swatch));
            picker.Items.Add(item);
            if (jamChoice.Flavor == flavor) picker.SelectedItem = item;
        }
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is ComboBoxItem { Tag: string flavor })
                SelectJamTheme(jamChoice with { Flavor = flavor });
        };

        var flavorRow = C<Grid>("ThemeFlavorRow");
        var appearanceRow = C<Grid>("ThemeAppearanceRow");
        C<StackPanel>("ThemeRows").SizeChanged += (_, args) =>
        {
            bool stacked = args.NewSize.Width < 375;
            ArrangeThemeRow(flavorRow, picker, stacked);
            ArrangeThemeRow(appearanceRow, modeHost, stacked);
        };
        UpdateSwatches(jamSystemTheme.HighContrast);
    }

    private RadioButton ThemeModeButton(string label, bool selected)
    {
        var choice = new RadioButton
        {
            Style = (Style)root.Resources["JamChoiceStyle"], GroupName = "Appearance", IsChecked = selected
        };
        AutomationProperties.SetName(choice, label);
        var caption = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
        caption.Children.Add(ThemeLabel(label));
        var check = new TextBlock { Text = "✓", Foreground = JamThemeBrushes.Accent, Opacity = 0, IsHitTestVisible = false };
        AutomationProperties.SetAccessibilityView(check, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        caption.Children.Add(check);
        var card = new Border { Padding = new Thickness(4, 3, 4, 3), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = caption };
        choice.Content = card;
        bool hovered = false;
        void Paint()
        {
            bool isSelected = choice.IsChecked == true;
            card.Background = isSelected || hovered ? JamThemeBrushes.Raised : JamThemeBrushes.Background;
            card.BorderBrush = isSelected || hovered ? JamThemeBrushes.Accent : null;
            check.Opacity = isSelected ? 1 : 0;
        }
        choice.Checked += (_, _) => Paint();
        choice.Unchecked += (_, _) => Paint();
        choice.PointerEntered += (_, _) => { hovered = true; Paint(); };
        choice.PointerExited += (_, _) => { hovered = false; Paint(); };
        Paint();
        return choice;
    }

    private static TextBlock ThemeLabel(string label) => new()
    {
        Text = label, Foreground = JamThemeBrushes.Text, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap
    };

    private static void ArrangeThemeRow(Grid row, FrameworkElement control, bool stacked)
    {
        int column = stacked ? 0 : 1;
        if (Grid.GetColumn(control) == column) return;
        row.ColumnDefinitions[1].Width = new GridLength(stacked ? 0 : 192);
        row.ColumnSpacing = stacked ? 0 : 12;
        row.RowSpacing = stacked ? 5 : 0;
        Grid.SetColumn(control, column);
        Grid.SetRow(control, stacked ? 1 : 0);
    }

    private void SelectJamTheme(JamThemeChoice choice)
    {
        if (closed || choice == jamChoice) return;
        jamChoice = choice;
        UpdateJamTheme();
        if (ThemePreferencePath is { } path) choice.TrySave(path);
    }

    private void JamSystemThemeChanged(ThemeSettings sender, object args) => DispatcherQueue.TryEnqueue(() =>
    {
        if (!closed && jamSystemTheme == sender) UpdateJamTheme();
    });

    private void UpdateJamTheme()
    {
        bool highContrast = jamSystemTheme?.HighContrast == true;
        JamThemeBrushes.Apply(jamPalettes[jamChoice], highContrast);
        if (!highContrast) updatesPanel.UpdateBadgeColors();
        root.RequestedTheme = highContrast ? ElementTheme.Default : jamChoice.Mode == "light" ? ElementTheme.Light : ElementTheme.Dark;
        foreach (var dialog in jamDialogs) dialog.RequestedTheme = root.RequestedTheme;
        UpdateSwatches(highContrast);
        UpdateJamIcon(highContrast);

        // Native caption colors are copied values, not binding targets. Restore
        // OS defaults in High Contrast so custom caption colors do not mask it.
        var caption = AppWindow.TitleBar;
        caption.ButtonBackgroundColor = highContrast ? null : JamThemeBrushes.Surface.Color;
        caption.ButtonForegroundColor = highContrast ? null : JamThemeBrushes.Text.Color;
        caption.ButtonInactiveBackgroundColor = highContrast ? null : JamThemeBrushes.Surface.Color;
        caption.ButtonInactiveForegroundColor = highContrast ? null : JamThemeBrushes.Muted.Color;
        caption.ButtonHoverBackgroundColor = highContrast ? null : JamThemeBrushes.Raised.Color;
        caption.ButtonHoverForegroundColor = highContrast ? null : JamThemeBrushes.Text.Color;
        caption.ButtonPressedBackgroundColor = highContrast ? null : JamThemeBrushes.Fill.Color;
        caption.ButtonPressedForegroundColor = highContrast ? null : JamThemeBrushes.OnAccent.Color;
    }

    private void UpdateJamIcon(bool highContrast)
    {
        var name = highContrast ? "Music" : Path.Combine("ThemeIcons", $"{jamChoice.Flavor}-{jamChoice.Mode}");
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", name);
        if (icon == appliedJamIcon) return;
        jamTaskbarIcon.Apply(AppWindow, WinRT.Interop.WindowNative.GetWindowHandle(this), icon + ".ico");
        C<Image>("AppIcon").Source = new BitmapImage(new Uri(icon + ".png"));
        appliedJamIcon = icon;
    }

    private void UpdateSwatches(bool highContrast)
    {
        foreach (var (flavor, brush) in jamSwatches)
            brush.Color = highContrast ? JamThemeBrushes.Fill.Color : JamThemeBrushes.FromRgb(jamPalettes[new(flavor, jamChoice.Mode)].Accent);
    }

    private async Task<ContentDialogResult> ShowJamDialogAsync(ContentDialog dialog)
    {
        dialog.RequestedTheme = root.RequestedTheme;
        dialog.Background = JamThemeBrushes.Surface;
        dialog.Foreground = JamThemeBrushes.Text;
        jamDialogs.Add(dialog);
        try { return await dialog.ShowAsync(); }
        finally { jamDialogs.Remove(dialog); }
    }

    private void ReleaseJamTheme()
    {
        if (jamSystemTheme is { } theme) theme.Changed -= JamSystemThemeChanged;
        jamSystemTheme = null;
    }

    private void ClearJamTaskbarIcon()
    {
        jamTaskbarIcon.Clear(WinRT.Interop.WindowNative.GetWindowHandle(this));
        appliedJamIcon = null;
    }

    private void RestoreJamTaskbarIcon()
    {
        if (!closed) UpdateJamIcon(jamSystemTheme?.HighContrast == true);
    }
}
