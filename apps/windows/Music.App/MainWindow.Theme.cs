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
    private string ThemePreferencePath => Path.Combine(ProfileStore.LocalDirectoryPath, "theme-choice");
    private JamThemeChoice jamChoice;
    private ThemeSettings? jamSystemTheme;
    private string? appliedJamIcon;
    private readonly TaskbarRelaunch jamTaskbarIcon = new("Jam", "Music.exe", () =>
    {
        var locator = VelopackLocator.Current;
        return (locator.RootAppDir, locator.AppUserModelId);
    });
    private readonly List<(string Flavor, Border Face, Ellipse Dot, Border Line, Border Chip)> jamSwatches = [];
    private readonly HashSet<ContentDialog> jamDialogs = [];

    private void InitializeJamTheme()
    {
        jamChoice = JamThemeChoice.Read(ThemePreferencePath);
        jamSystemTheme = ThemeSettings.CreateForWindowId(AppWindow.Id);
        jamSystemTheme.Changed += JamSystemThemeChanged;
        UpdateJamTheme();

        var modeHost = C<StackPanel>("ThemeModes");
        foreach (string mode in new[] { "dark", "light" })
        {
            string label = mode == "dark" ? "Dark" : "Light";
            var button = ThemeRadio(label, "Appearance", jamChoice.Mode == mode);
            modeHost.Children.Add(button);
            button.Checked += (_, _) => SelectJamTheme(jamChoice with { Mode = mode });
        }

        var choices = C<Grid>("ThemeChoices");
        foreach (string flavor in JamThemeChoice.Flavors)
        {
            string label = char.ToUpperInvariant(flavor[0]) + flavor[1..];
            var face = new Border
            {
                Height = 34, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
                Padding = new Thickness(6), IsHitTestVisible = false,
                Background = new SolidColorBrush(), BorderBrush = new SolidColorBrush()
            };
            AutomationProperties.SetAccessibilityView(face, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            var sample = new Grid { ColumnSpacing = 5 };
            sample.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            sample.ColumnDefinitions.Add(new ColumnDefinition());
            sample.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(23) });
            var dot = new Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush() };
            var line = new Border { Height = 4, Background = new SolidColorBrush(), CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center };
            var chip = new Border { Height = 12, Background = new SolidColorBrush(), CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(line, 1);
            Grid.SetColumn(chip, 2);
            sample.Children.Add(dot);
            sample.Children.Add(line);
            sample.Children.Add(chip);
            face.Child = sample;
            jamSwatches.Add((flavor, face, dot, line, chip));
            var button = ThemeRadio(label, "Flavor", jamChoice.Flavor == flavor, face);
            choices.Children.Add(button);
            button.Checked += (_, _) => SelectJamTheme(jamChoice with { Flavor = flavor });
        }
        ArrangeThemeChoices(choices, 3);
        choices.SizeChanged += (_, args) => ArrangeThemeChoices(choices, args.NewSize.Width >= 390 ? 3 : args.NewSize.Width >= 255 ? 2 : 1);
        UpdateSwatches(jamSystemTheme.HighContrast);
    }

    private RadioButton ThemeRadio(string label, string group, bool selected, Border? swatch = null)
    {
        var choice = new RadioButton
        {
            Style = (Style)root.Resources["JamChoiceStyle"], GroupName = group, IsChecked = selected
        };
        AutomationProperties.SetName(choice, label);
        var caption = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        caption.Children.Add(ThemeLabel(label));
        var check = new TextBlock { Text = "✓", Foreground = JamThemeBrushes.Accent, Opacity = 0, IsHitTestVisible = false };
        AutomationProperties.SetAccessibilityView(check, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        caption.Children.Add(check);
        var content = new StackPanel { Spacing = 5 };
        if (swatch is not null) content.Children.Add(swatch);
        content.Children.Add(caption);
        var card = new Border { Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Child = content };
        choice.Content = card;
        bool hovered = false;
        void Paint()
        {
            bool isSelected = choice.IsChecked == true;
            card.Background = isSelected ? JamThemeBrushes.Raised : JamThemeBrushes.Surface;
            card.BorderBrush = isSelected || hovered ? JamThemeBrushes.Accent : JamThemeBrushes.Border;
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

    private static void ArrangeThemeChoices(Grid choices, int columns)
    {
        if (choices.ColumnDefinitions.Count == columns) return;
        choices.ColumnDefinitions.Clear();
        choices.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) choices.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < choices.Children.Count; i++)
        {
            if (i % columns == 0) choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var child = (FrameworkElement)choices.Children[i];
            Grid.SetColumn(child, i % columns);
            Grid.SetRow(child, i / columns);
        }
    }

    private void SelectJamTheme(JamThemeChoice choice)
    {
        if (closed || choice == jamChoice) return;
        jamChoice = choice;
        UpdateJamTheme();
        choice.TrySave(ThemePreferencePath);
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
        foreach (var (flavor, face, dot, line, chip) in jamSwatches)
        {
            var preview = jamPalettes[new(flavor, jamChoice.Mode)];
            ((SolidColorBrush)face.Background).Color = highContrast ? JamThemeBrushes.Background.Color : JamThemeBrushes.FromRgb(preview.Background);
            ((SolidColorBrush)face.BorderBrush).Color = highContrast ? JamThemeBrushes.Border.Color : JamThemeBrushes.FromRgb(preview.Border);
            ((SolidColorBrush)dot.Fill).Color = highContrast ? JamThemeBrushes.Fill.Color : JamThemeBrushes.FromRgb(preview.Accent);
            ((SolidColorBrush)line.Background).Color = highContrast ? JamThemeBrushes.Text.Color : JamThemeBrushes.FromRgb(preview.Muted);
            ((SolidColorBrush)chip.Background).Color = highContrast ? JamThemeBrushes.Fill.Color : JamThemeBrushes.FromRgb(preview.Raised);
        }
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
