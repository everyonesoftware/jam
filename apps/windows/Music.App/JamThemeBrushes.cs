using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Music.App;

/// <summary>Dispatcher-owned brushes shared by the one shell and its native popups.
/// Keep the brush objects stable, including when Windows contrast changes.</summary>
internal static partial class JamThemeBrushes
{
    internal static SolidColorBrush Background { get; } = new();
    internal static SolidColorBrush Surface { get; } = new();
    internal static SolidColorBrush Raised { get; } = new();
    internal static SolidColorBrush Border { get; } = new();
    internal static SolidColorBrush Accent { get; } = new();
    internal static SolidColorBrush Fill { get; } = new();
    internal static SolidColorBrush HoverFill { get; } = new();
    internal static SolidColorBrush PressFill { get; } = new();
    internal static SolidColorBrush OnAccent { get; } = new();
    internal static SolidColorBrush Text { get; } = new();
    internal static SolidColorBrush Muted { get; } = new();
    internal static SolidColorBrush DisabledText { get; } = new();
    internal static SolidColorBrush LinkText { get; } = new();
    internal static SolidColorBrush LinkInteractionBackground { get; } = new();
    internal static SolidColorBrush LinkInteractionText { get; } = new();
    internal static SolidColorBrush LinkInteractionBorder { get; } = new();
    private static SolidColorBrush DisabledFill { get; } = new();
    internal static SolidColorBrush Track { get; } = new();
    private static SolidColorBrush DisabledTrack { get; } = new();

    internal static void Install(ResourceDictionary resources)
    {
        void Map(SolidColorBrush brush, params string[] keys)
        {
            foreach (string key in keys) resources[key] = brush;
        }

        // Unique, preloaded keys also support root attributes and runtime XAML templates.
        Map(Background, "JamBackground");
        Map(Surface, "JamSurface", "SettingsCardBackground", "CardBackgroundFillColorDefaultBrush", "ContentDialogBackground",
            "MenuFlyoutPresenterBackground", "FlyoutPresenterBackground");
        Map(Raised, "JamRaised");
        Map(Border, "SettingsCardBorder", "CardStrokeColorDefaultBrush");
        Map(Text, "JamText");
        Map(Muted, "Muted");
        Map(LinkText, "JamLinkText");
        Map(Accent, "Sage", "AccentTextFillColorPrimaryBrush", "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush");
        Map(Fill, "JamAccentFill", "AccentFillColorDefaultBrush", "AccentButtonBackground", "SliderThumbBackground", "SliderTrackValueFill");
        Map(HoverFill, "AccentFillColorSecondaryBrush", "AccentButtonBackgroundPointerOver", "SliderThumbBackgroundPointerOver", "SliderTrackValueFillPointerOver");
        Map(PressFill, "AccentFillColorTertiaryBrush", "AccentButtonBackgroundPressed", "SliderThumbBackgroundPressed", "SliderTrackValueFillPressed");
        Map(OnAccent, "JamOnAccent", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed");
        Map(DisabledText, "AccentButtonForegroundDisabled");
        Map(DisabledFill, "AccentButtonBackgroundDisabled", "SliderThumbBackgroundDisabled", "SliderTrackValueFillDisabled");
        Map(Track, "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed");
        Map(DisabledTrack, "SliderTrackFillDisabled");
    }

    // The normal transport is a Button, not the SDK AccentButtonStyle. Map its
    // presenter states locally so the filled glyph and its background stay paired.
    internal static void StyleFilledButton(Microsoft.UI.Xaml.Controls.Button button, bool usesFixedFill = false)
    {
        button.Background = Fill;
        button.Foreground = OnAccent;
        button.Resources["ButtonBackgroundPointerOver"] = HoverFill;
        button.Resources["ButtonBackgroundPressed"] = PressFill;
        button.Resources["ButtonForegroundPointerOver"] = OnAccent;
        button.Resources["ButtonForegroundPressed"] = OnAccent;
        if (usesFixedFill) button.Resources["ButtonBackgroundDisabled"] = Fill;
    }

    internal static Color FromRgb(uint rgb) => ColorHelper.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Color Blend(Color source, Color toward, double amount) => ColorHelper.FromArgb(255,
        (byte)Math.Round(source.R + (toward.R - source.R) * amount),
        (byte)Math.Round(source.G + (toward.G - source.G) * amount),
        (byte)Math.Round(source.B + (toward.B - source.B) * amount));

    internal static void Apply(JamThemePalette palette, bool highContrast)
    {
        Background.Color = highContrast ? SystemColor(SystemRole.Window) : FromRgb(palette.Background);
        Surface.Color = highContrast ? SystemColor(SystemRole.Window) : FromRgb(palette.Surface);
        Raised.Color = highContrast ? SystemColor(SystemRole.Window) : FromRgb(palette.Raised);
        Border.Color = highContrast ? SystemColor(SystemRole.WindowText) : FromRgb(palette.Border);
        Text.Color = highContrast ? SystemColor(SystemRole.WindowText) : FromRgb(palette.Text);
        Muted.Color = highContrast ? Text.Color : FromRgb(palette.Muted);
        Accent.Color = highContrast ? Text.Color : FromRgb(palette.Accent);
        Fill.Color = highContrast ? SystemColor(SystemRole.Highlight) : Accent.Color;
        OnAccent.Color = highContrast ? SystemColor(SystemRole.HighlightText) : FromRgb(palette.OnAccent);
        HoverFill.Color = highContrast ? Fill.Color : Blend(Fill.Color, OnAccent.Color, .08);
        PressFill.Color = highContrast ? Fill.Color : Blend(Fill.Color, OnAccent.Color, .15);
        DisabledText.Color = highContrast ? SystemColor(SystemRole.GrayText) : Muted.Color;
        LinkText.Color = highContrast ? SystemColor(SystemRole.Hotlight) : Accent.Color;
        LinkInteractionBackground.Color = highContrast ? Fill.Color : Raised.Color;
        LinkInteractionText.Color = highContrast ? OnAccent.Color : Accent.Color;
        LinkInteractionBorder.Color = Fill.Color;
        DisabledFill.Color = highContrast ? SystemColor(SystemRole.Window) : Raised.Color;
        // Keep the unfilled rail visible against the footer, instead of using the decorative border token.
        Track.Color = highContrast ? SystemColor(SystemRole.ButtonText) : Muted.Color;
        DisabledTrack.Color = highContrast ? DisabledText.Color : Blend(Border.Color, Muted.Color, .35);
    }

    // Win32 GetSysColor gives the exact user-configured roles, including HighlightText
    // (which Windows.UI.ViewManagement.UISettings.GetColorValue does not expose).
    internal static Color SystemColor(SystemRole role)
    {
        uint color = GetSysColor((int)role);
        return ColorHelper.FromArgb(255, (byte)color, (byte)(color >> 8), (byte)(color >> 16));
    }

    internal enum SystemRole { Window = 5, WindowText = 8, Highlight = 13, HighlightText = 14, GrayText = 17, ButtonText = 18, Hotlight = 26 }

    [LibraryImport("user32.dll")]
    private static partial uint GetSysColor(int nIndex);
}
