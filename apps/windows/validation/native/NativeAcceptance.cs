#if MUSIC_NATIVE_ACCEPTANCE
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Music.Core;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;
using Windows.Media.Playback;

namespace Music.App;

// Linked only into explicit acceptance builds. Never contains a real account.
internal static partial class NativeAcceptance
{
    internal static bool IsRequested => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_STAGE"));
    internal static string? ThemePreferencePath
    {
        get
        {
            string? directory = Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_DIRECTORY");
            return string.IsNullOrWhiteSpace(directory) ? null : Path.Combine(directory, "theme-choice");
        }
    }
    internal static Uri MediaUri => new(Path.GetFullPath(Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_MEDIA") ?? throw new InvalidOperationException()));
    internal const string ProfileId = "native-acceptance-disposable-profile";
    internal const string Password = "native-acceptance-fixture-only";
    internal const double Position = 7.25;

    internal static async Task WaitAsync(Func<bool> condition, int milliseconds = 10000)
    {
        var deadline = Environment.TickCount64 + milliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 >= deadline) throw new TimeoutException();
            await Task.Delay(50);
        }
    }

    // Deliberately inspect only the path. Never retain or report signed query strings.
    internal sealed partial class FixtureHandler : HttpMessageHandler
    {
        internal readonly HashSet<string> Seen = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (request.RequestUri?.Host != "music-native-acceptance.invalid") throw new InvalidOperationException();
            string path = request.RequestUri.AbsolutePath;
            Seen.Add(path);
            const string tracks = "[{\"id\":\"native-song-a\",\"title\":\"Native fixture A\",\"artist\":\"Fixture artist\",\"album\":\"Fixture album\",\"duration\":30},{\"id\":\"native-song-b\",\"title\":\"Native fixture B\",\"artist\":\"Fixture artist\",\"album\":\"Fixture album\",\"duration\":30}]";
            string payload = path switch
            {
                "/rest/ping.view" => "",
                "/rest/getAlbumList2.view" => ",\"albumList2\":{\"album\":[{\"id\":\"native-album\",\"name\":\"Fixture album\",\"artist\":\"Fixture artist\",\"songCount\":2,\"year\":2026}]}",
                "/rest/getPlaylists.view" => ",\"playlists\":{\"playlist\":[{\"id\":\"native-playlist\",\"name\":\"Fixture playlist\",\"songCount\":2}]}",
                "/rest/getArtists.view" => ",\"artists\":{\"index\":[{\"name\":\"F\",\"artist\":[{\"id\":\"native-artist\",\"name\":\"Fixture artist\",\"albumCount\":1}]}]}",
                "/rest/getArtist.view" => ",\"artist\":{\"id\":\"native-artist\",\"name\":\"Fixture artist\",\"albumCount\":1,\"album\":[{\"id\":\"native-album\",\"name\":\"Fixture album\",\"songCount\":2}]}",
                "/rest/search3.view" => ",\"searchResult3\":{\"song\":" + tracks + "}",
                "/rest/getAlbum.view" => ",\"album\":{\"id\":\"native-album\",\"name\":\"Fixture album\",\"song\":" + tracks + "}",
                "/rest/getPlaylist.view" => ",\"playlist\":{\"entry\":" + tracks + "}",
                _ => throw new InvalidOperationException()
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"subsonic-response\":{\"status\":\"ok\"" + payload + "}}", Encoding.UTF8, "application/json") });
        }
    }

    internal static void Write(string directory, string filename, string stage, string status, string category, IReadOnlyDictionary<string, bool> checks, string? mediaStatus = null)
    {
        Directory.CreateDirectory(directory);
        using var stream = new MemoryStream();
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteNumber("schemaVersion", 1);
        json.WriteString("stage", stage);
        json.WriteString("TargetVersion", typeof(MainWindow).Assembly.GetName().Version?.ToString(3));
        json.WriteString("status", status);
        json.WriteString("category", category);
        json.WriteBoolean("audibleOutputVerified", false);
        if (mediaStatus is not null)
        {
            json.WriteStartObject("media");
            json.WriteString("status", mediaStatus);
            json.WriteBoolean("audibleOutputVerified", false);
            json.WriteEndObject();
        }
        json.WriteStartObject("checks");
        foreach (var entry in checks) json.WriteBoolean(entry.Key, entry.Value);
        json.WriteEndObject();
        json.WriteEndObject();
        json.Flush();
        string destination = Path.Combine(directory, filename);
        string temporary = destination + ".new";
        File.WriteAllBytes(temporary, stream.ToArray());
        File.Move(temporary, destination, true);
    }
}

public sealed partial class MainWindow
{
    private static IEnumerable<DependencyObject> NativeTree(DependencyObject parent)
    {
        yield return parent;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (var child in NativeTree(VisualTreeHelper.GetChild(parent, i))) yield return child;
    }
    private static void NativeRequire(Dictionary<string, bool> checks, string name, bool value)
    {
        checks[name] = value;
        if (!value) throw new InvalidOperationException();
    }
    private static bool NativeHasRealizedFixtureText(DependencyObject parent) => NativeTree(parent).OfType<TextBlock>().Any(text =>
        text.ActualWidth > 0 && text.ActualHeight > 0 && (text.Text.StartsWith("Fixture", StringComparison.Ordinal) || text.Text.StartsWith("Native fixture", StringComparison.Ordinal)));
    private void NativeInvoke(string name) => ((IInvokeProvider)new ButtonAutomationPeer(C<Button>(name)).GetPattern(PatternInterface.Invoke)).Invoke();

    private async Task NativeCheckThemePickerAsync(Dictionary<string, bool> checks)
    {
        var picker = C<ComboBox>("ThemeFlavor");
        var modes = C<Grid>("ThemeModes").Children.OfType<RadioButton>().ToArray();
        var choices = picker.Items.OfType<ComboBoxItem>().ToArray();
        await NativeAcceptance.WaitAsync(() => picker.ActualHeight > 0 && modes.All(mode => mode.ActualHeight > 0));
        NativeRequire(checks, "themeControls", choices.Select(item => item.Tag).SequenceEqual(JamThemeChoice.Flavors) &&
            modes.Select(AutomationProperties.GetName).SequenceEqual(new[] { "Dark", "Light" }) &&
            Equals(((ComboBoxItem)picker.SelectedItem).Tag, jamChoice.Flavor));

        var initial = jamChoice;
        var initialFlavor = picker.SelectedItem;
        var initialMode = modes.Single(mode => mode.IsChecked == true);
        var secondFlavor = choices.First(choice => !Equals(choice.Tag, initial.Flavor));
        var secondMode = modes.Single(mode => mode != initialMode);
        var disclosure = (IExpandCollapseProvider)new ComboBoxAutomationPeer(picker).GetPattern(PatternInterface.ExpandCollapse);
        try
        {
            disclosure.Expand();
            await NativeAcceptance.WaitAsync(() => picker.IsDropDownOpen && secondFlavor.ActualHeight > 0);
            disclosure.Collapse();
            await NativeAcceptance.WaitAsync(() => !picker.IsDropDownOpen);
            NativeRequire(checks, "themeDismissalKeepsChoice", jamChoice == initial);
            picker.SelectedItem = secondFlavor;
            NativeRequire(checks, "themeFlavorIndependent", Equals(secondFlavor.Tag, jamChoice.Flavor) &&
                jamChoice.Mode == initial.Mode && initialMode.IsChecked == true);
            secondMode.IsChecked = true;
            NativeRequire(checks, "themeAppearanceIndependent", jamChoice.Mode != initial.Mode &&
                Equals(secondFlavor.Tag, jamChoice.Flavor) && Equals(picker.SelectedItem, secondFlavor));
            NativeRequire(checks, "themeChoicePersisted", ThemePreferencePath is { } path && JamThemeChoice.Read(path) == jamChoice);
        }
        finally
        {
            if (picker.IsDropDownOpen) disclosure.Collapse();
            picker.SelectedItem = initialFlavor;
            initialMode.IsChecked = true;
        }
    }

    private void NativeCheckPlayerTitleLayout(Dictionary<string, bool> checks)
    {
        var composition = C<Grid>("PlayerComposition");
        var title = C<TextBlock>("TrackTitle");
        var previous = C<Button>("PreviousButton");
        var play = C<Button>("PlayButton");
        var rating = C<ContentControl>("PlayerRatingHost");
        var compactRating = C<Button>("PlayerRatingButton");
        var queueButton = C<Button>("QueueButton");
        string selectedTitle = title.Text;
        double Left(FrameworkElement control) => control.TransformToVisual(composition).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        try
        {
            NativeRequire(checks, "playerTitleWithSelectedSong", rating.Content is StackPanel stars && stars.Children.OfType<Button>().Count() == 5);
            foreach (int width in new[] { 640, 940 })
            {
                composition.Width = width;
                title.Text = "Attack on Titan Theme";
                root.UpdateLayout();
                double gap = Left(previous) - (Left(title) + title.ActualWidth);
                NativeRequire(checks, $"playerTitleUsesGap-{width}", title.ActualWidth > 0 && gap >= 0 && gap <= 14);
                NativeRequire(checks, $"playerTitleFits-{width}", !title.IsTextTrimmed);
                FrameworkElement displayedRating = width == 640 ? compactRating : rating;
                NativeRequire(checks, $"playerTransportFits-{width}",
                    Math.Abs(Left(play) + play.ActualWidth / 2 - composition.ActualWidth / 2) <= 1 &&
                    displayedRating.Visibility == Visibility.Visible && Left(displayedRating) + displayedRating.ActualWidth <= Left(queueButton) + 1 &&
                    Left(queueButton) + queueButton.ActualWidth <= composition.ActualWidth + 1);
                NativeRequire(checks, $"queueLabelResponsive-{width}",
                    C<TextBlock>("QueueButtonLabel").Visibility == (width == 640 ? Visibility.Collapsed : Visibility.Visible));
                title.Text = string.Join(" — ", Enumerable.Repeat(title.Text, 8));
                root.UpdateLayout();
                NativeRequire(checks, $"playerTitleTrimsOnOverflow-{width}", title.IsTextTrimmed);
            }
        }
        finally
        {
            composition.ClearValue(FrameworkElement.WidthProperty);
            title.Text = selectedTitle;
            root.UpdateLayout();
        }
    }

    private async Task NativeCheckPlayerRatingsAsync(Dictionary<string, bool> checks)
    {
        var composition = C<Grid>("PlayerComposition");
        var badge = C<Button>("PlayerRatingButton");
        var host = C<ContentControl>("PlayerRatingHost");
        var buttons = ((StackPanel)host.Content).Children.OfType<Button>().ToArray();
        composition.Width = 940;
        await NativeAcceptance.WaitAsync(() => host.Visibility == Visibility.Visible && buttons.All(b => b.ActualWidth > 0));
        NativeRequire(checks, "windowMinimumCoversFooter", AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter &&
            presenter.PreferredMinimumWidth >= Math.Ceiling(356 * composition.XamlRoot.RasterizationScale) +
                Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width));
        int Filled() => buttons.Count(b => b.Content is FontIcon { Glyph: "\uE735" });
        NativeRequire(checks, "emptyRatingGroup", buttons.Length == 5 && buttons.All(b => !b.IsEnabled) && Filled() == 0);

        var stored = new Dictionary<string, int> { ["rating-a"] = 3, ["rating-b"] = 1 };
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writes = new List<(string Id, int Value)>();
        connectionLease = connectionGate.Begin();
        ratingSession = new SongRatingSession(async (id, value, token) =>
        {
            writes.Add((id, value));
            await write.Task.WaitAsync(token);
            return stored[id] = value;
        }, (id, _) => Task.FromResult(stored[id]));
        queue = new List<Song> { new("rating-a", "Fixture A", "Fixture artist", "Fixture album", null, 30, UserRating: 3),
            new("rating-b", "Fixture B", "Fixture artist", "Fixture album", null, 30, UserRating: 1) };
        queueIndex = 0;
        UpdatePlayerRating();
        NativeRequire(checks, "currentRatingGlyphs", Filled() == 3 && buttons.All(b => b.IsEnabled) && buttons[2].IsTabStop);
        var next = C<Button>("NextButton");
        var play = C<Button>("PlayButton");
        var queueButton = C<Button>("QueueButton");
        var queueLabel = C<TextBlock>("QueueButtonLabel");
        var duration = C<TextBlock>("DurationText");
        var slider = C<Slider>("SeekSlider");
        var output = C<Button>("OutputButton");
        Windows.Foundation.Point Location(FrameworkElement element) =>
            element.TransformToVisual(composition).TransformPoint(new Windows.Foundation.Point(0, 0));
        double Right(FrameworkElement element) => Location(element).X + element.ActualWidth;
        StackPanel BadgeContent() => (StackPanel)badge.Content;
        try
        {
            foreach (int width in new[] { 320, 460, 640, 703, 704, 839, 840, 940, 1120 })
            {
                composition.Width = width;
                bool compact = width < 840;
                duration.Text = width is 320 or 839 or 840 ? "10:37:45" : "1:37";
                await NativeAcceptance.WaitAsync(() => Math.Abs(composition.ActualWidth - width) <= 1 &&
                    queueLabel.Visibility == (width < 704 ? Visibility.Collapsed : Visibility.Visible) &&
                    badge.Visibility == (compact ? Visibility.Visible : Visibility.Collapsed));
                root.UpdateLayout();
                FrameworkElement first = compact ? badge : buttons[0];
                FrameworkElement last = compact ? badge : buttons[4];
                var glyphOrNumber = compact ? (FrameworkElement)BadgeContent().Children.Last() : (FontIcon)buttons[4].Content;
                string stageDirectory = Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_DIRECTORY")!;
                File.WriteAllText(Path.Combine(stageDirectory, $"rating-layout-{width}.json"), JsonSerializer.Serialize(new
                {
                    composition = composition.ActualWidth, transport = C<Grid>("PlayerTransportRow").ActualWidth,
                    nextEnd = Right(next), ratingStart = Location(first).X, ratingEnd = Right(last),
                    ratingMarkEnd = Right(glyphOrNumber), durationEnd = Right(duration),
                    queueStart = Location(queueButton).X, queueWidth = queueButton.ActualWidth, sliderWidth = slider.ActualWidth
                }));
                NativeRequire(checks, $"ratingClearsTransportAndQueue-{width}", Right(next) + 3 <= Location(first).X &&
                    Right(last) + 3 <= Location(queueButton).X && Right(queueButton) <= width + 1);
                NativeRequire(checks, $"ratingAlignsWithDuration-{width}", Math.Abs(Right(glyphOrNumber) - Right(duration)) <= 1 &&
                    Location(duration).X >= Right(slider) && slider.ActualWidth > 80);
                NativeRequire(checks, $"correctRatingForm-{width}", host.Visibility == (compact ? Visibility.Collapsed : Visibility.Visible) &&
                    (compact ? badge.IsEnabled && badge.ActualWidth >= 40 && glyphOrNumber is TextBlock { Text: "3" }
                             : Filled() == 3 && buttons.All(b => b.ActualWidth >= 27)));
                NativeRequire(checks, $"playRemainsCentered-{width}", Math.Abs(Location(play).X + play.ActualWidth / 2 - width / 2d) <= 1 &&
                    Math.Abs(Location(first).Y + first.ActualHeight / 2 - Location(next).Y - next.ActualHeight / 2) <= 1 &&
                    Right(output) <= Location(C<TextBlock>("ElapsedText")).X + 1);
            }
            composition.Width = 940;
            root.UpdateLayout();
            ((IInvokeProvider)new ButtonAutomationPeer(buttons[4]).GetPattern(PatternInterface.Invoke)).Invoke();
        }
        finally { composition.ClearValue(FrameworkElement.WidthProperty); }
        try
        {
            await NativeAcceptance.WaitAsync(() => writes.Count == 1);
            NativeRequire(checks, "pendingShowsConfirmed", writes.Single() == ("rating-a", 5) &&
                buttons.All(b => !b.IsEnabled) && Filled() == 3);
        }
        finally { write.TrySetResult(); }
        await NativeAcceptance.WaitAsync(() => buttons.All(b => b.IsEnabled) && Filled() == 5);
        var clearFirstSong = CapturePlayerRatingClear() ?? throw new InvalidOperationException();
        queueIndex = 1;
        playbackVersion++;
        UpdatePlayerRating();
        NativeRequire(checks, "nextSongUpdatesSameStars", Filled() == 1 && ((StackPanel)host.Content).Children.SequenceEqual(buttons));
        clearFirstSong();
        NativeRequire(checks, "staleClearDoesNotRetarget", writes.Count == 1);
        queueIndex = 0;
        playbackVersion++;
        UpdatePlayerRating();
        clearFirstSong();
        NativeRequire(checks, "staleClearDoesNotRevive", writes.Count == 1 && Filled() == 5);
        queueIndex = 1;
        playbackVersion++;
        UpdatePlayerRating();
        NativeRequire(checks, "ratingDoesNotAffectPlayback", player.Source is null && stored["rating-a"] == 5 && stored["rating-b"] == 1);
        var menu = (MenuFlyout)buttons[0].ContextFlyout;
        bool menuOpened = false;
        menu.Opened += (_, _) => menuOpened = true;
        menu.ShowAt(buttons[0]);
        await NativeAcceptance.WaitAsync(() => menuOpened);
        ((IInvokeProvider)new MenuFlyoutItemAutomationPeer((MenuFlyoutItem)menu.Items[0]).GetPattern(PatternInterface.Invoke)).Invoke();
        await NativeAcceptance.WaitAsync(() => buttons.All(b => b.IsEnabled) && Filled() == 0);
        NativeRequire(checks, "clearCurrentRating", writes.Count == 2 && writes[1] == ("rating-b", 0));
        composition.Width = 460;
        try
        {
            await NativeAcceptance.WaitAsync(() => badge.Visibility == Visibility.Visible && badge.ActualWidth > 0);
            NativeRequire(checks, "unratedBadgeHasNoNumber", BadgeContent().Children.Count == 1 &&
                BadgeContent().Children[0] is FontIcon { Glyph: "\uE734" } outline && Math.Abs(Right(outline) - Right(duration)) <= 1);
            var invokeBadge = (IInvokeProvider)new ButtonAutomationPeer(badge).GetPattern(PatternInterface.Invoke);
            invokeBadge.Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout?.Content is StackPanel panel && panel.IsLoaded);
            var sheet = activeRatingFlyout!;
            var stars = ((StackPanel)sheet.Content).Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
            NativeRequire(checks, "compactPickerOpensAbove", sheet.Placement == FlyoutPlacementMode.Top && stars.Length == 5);
            ((IInvokeProvider)new ButtonAutomationPeer(stars[3]).GetPattern(PatternInterface.Invoke)).Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout is null && badge.IsEnabled && BadgeContent().Children.Count == 2);
            NativeRequire(checks, "compactPickerUpdatesBadgeAndStars", writes.Count == 3 && writes[2] == ("rating-b", 4) &&
                BadgeContent().Children[0] is FontIcon { Glyph: "\uE735" } && BadgeContent().Children[1] is TextBlock { Text: "4" } && Filled() == 4);
            invokeBadge.Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout?.Content is StackPanel panel && panel.IsLoaded);
            var retiredStars = ((StackPanel)activeRatingFlyout!.Content).Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
            // Advance playback before refreshing the controls, leaving the original button invokable.
            queueIndex = 0;
            playbackVersion++;
            ((IInvokeProvider)new ButtonAutomationPeer(retiredStars[1]).GetPattern(PatternInterface.Invoke)).Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout is null);
            NativeRequire(checks, "retiredCompactSelectionDoesNotWrite", writes.Count == 3);
            queueIndex = 1;
            playbackVersion++;
            UpdatePlayerRating();
            invokeBadge.Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout?.Content is StackPanel panel && panel.IsLoaded);
            var focusedStars = ((StackPanel)activeRatingFlyout!.Content).Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
            bool Focused(Button button) => ReferenceEquals(FocusManager.GetFocusedElement(composition.XamlRoot), button);
            await NativeAcceptance.WaitAsync(() => Focused(focusedStars[3]));
            composition.Width = 940;
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout is null && host.Visibility == Visibility.Visible &&
                Focused(buttons[3]));
            NativeRequire(checks, "pickerFocusMovesToWideStars", badge.Visibility == Visibility.Collapsed);
            composition.Width = 460;
            await NativeAcceptance.WaitAsync(() => badge.Visibility == Visibility.Visible && host.Visibility == Visibility.Collapsed);
            NativeRequire(checks, "wideStarFocusMovesToBadge", Focused(badge));
            invokeBadge.Invoke();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout?.Content is StackPanel panel && panel.IsLoaded);
            queueIndex = 0;
            playbackVersion++;
            UpdatePlayerRating();
            await NativeAcceptance.WaitAsync(() => activeRatingFlyout is null);
            NativeRequire(checks, "trackChangeDismissesCompactPicker", writes.Count == 3 && BadgeContent().Children[1] is TextBlock { Text: "5" });
            queue.Clear();
            queueIndex = -1;
            ResetRatings(null);
            NativeRequire(checks, "emptyCompactBadgeDisabled", !badge.IsEnabled && BadgeContent().Children.Count == 1);
        }
        finally { composition.ClearValue(FrameworkElement.WidthProperty); }
        composition.Width = 940;
        root.UpdateLayout();
        NativeRequire(checks, "emptyStarsRemainVisible", host.Visibility == Visibility.Visible && Filled() == 0 && buttons.All(b => !b.IsEnabled));
        composition.ClearValue(FrameworkElement.WidthProperty);
    }

    private static bool NativeVaultIsEmpty()
    {
        try { return !new Windows.Security.Credentials.PasswordVault().RetrieveAll().Any(c => c.Resource == "EveryoneSoftware.Music"); }
        catch (Exception error) when (error.HResult == unchecked((int)0x80070490)) { return true; }
    }

    private bool NativeCleanupFixtureCredential()
    {
        try
        {
            var store = profiles ?? new ProfileStore();
            if (store.ReadProfile() is not { Id: NativeAcceptance.ProfileId, Username: "fixture-user", ServerUrl: "https://music-native-acceptance.invalid" }) return false;
            if (store.ReadPassword(store.ReadProfile()!) != NativeAcceptance.Password) return false;
            var vault = new Windows.Security.Credentials.PasswordVault();
            vault.Remove(vault.Retrieve("EveryoneSoftware.Music", NativeAcceptance.ProfileId));
            try { vault.Retrieve("EveryoneSoftware.Music", NativeAcceptance.ProfileId); return false; }
            catch (Exception error) when (error.HResult == unchecked((int)0x80070490)) { return true; }
        }
        catch { return false; }
    }

    internal async Task RunNativeAcceptanceAsync()
    {
        string requested = Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_STAGE") ?? "invalid";
        string stage = requested is "seed" or "restore" or "theme" or "rating" ? requested : "invalid";
        string? directory = Environment.GetEnvironmentVariable("MUSIC_NATIVE_ACCEPTANCE_DIRECTORY");
        var checks = new Dictionary<string, bool>();
        string status = "failed", category = "configuration";
        bool mediaWritten = false;
        string? mediaStatus = null;
        try
        {
            if (stage == "invalid" || string.IsNullOrWhiteSpace(directory) ||
                ((stage is "seed" or "restore") && !File.Exists(NativeAcceptance.MediaUri.LocalPath))) throw new InvalidOperationException();
            category = "shell";
            await NativeAcceptance.WaitAsync(() => root.IsLoaded && initialized);
            root.UpdateLayout();
            NativeRequire(checks, "renderedShell", root.ActualWidth > 0 && root.ActualHeight > 0 && NativeTree(root).OfType<Button>().Count() >= 10);
            if (stage == "rating")
            {
                category = "player-rating";
                await NativeCheckPlayerRatingsAsync(checks);
                status = "passed";
                category = "none";
                return;
            }
            // Native acceptance mode skips launch discovery, so the shared view must be idle.
            NativeInvoke("SettingsNav");
            var updatesHost = C<ContentControl>("UpdatesPanelHost");
            await NativeAcceptance.WaitAsync(() => page == "settings" && updatesHost.XamlRoot is not null &&
                NativeTree(updatesHost).OfType<Button>().Any(b => Equals(b.Content, "Check for updates") && b.ActualWidth > 0));
            var updateLabels = NativeTree(updatesHost).OfType<TextBlock>().Where(t => t.ActualHeight > 0).Select(t => t.Text).ToArray();
            NativeRequire(checks, "sharedUpdatesPanel", updateLabels.Count(t => t == $"Current Version: {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}") == 1 &&
                updateLabels.Contains("Not checked yet") && NativeTree(updatesHost).OfType<Button>().Any(b =>
                    Equals(b.Content, "Check for updates") && b.IsEnabled && b.ActualWidth > 0));
            category = "theme-picker";
            await NativeCheckThemePickerAsync(checks);
            if (stage == "theme")
            {
                status = "passed";
                category = "none";
                return;
            }
            category = "profile-vault";
            profiles = new ProfileStore();
            var profile = profiles.ReadProfile();
            if (stage == "seed")
            {
                NativeRequire(checks, "freshProfile", profile is null && !File.Exists(Path.Combine(profiles.DirectoryPath, "connection.json")) && !File.Exists(Path.Combine(profiles.DirectoryPath, "session.sqlite3")) && NativeVaultIsEmpty());
                profile = new ConnectionProfile(NativeAcceptance.ProfileId, "Native acceptance fixture", "https://music-native-acceptance.invalid", "fixture-user");
                profiles.Commit(profile, NativeAcceptance.Password);
            }
            NativeRequire(checks, "legacyProfile", profile is { Id: NativeAcceptance.ProfileId, Username: "fixture-user", ServerUrl: "https://music-native-acceptance.invalid" });
            string password = profiles.ReadPassword(profile!);
            NativeRequire(checks, "passwordVault", password == NativeAcceptance.Password);
            sessions = new SessionStore(Path.Combine(profiles.DirectoryPath, "session.sqlite3"));
            using var handler = new NativeAcceptance.FixtureHandler();
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
            var target = new NavidromeClient(profile!, password, http);
            category = "fixture-library";
            await target.PingAsync();
            var library = await ReadLibraryAsync(target, CancellationToken.None);
            ActivateConnection(profile!, target, library.Albums, library.Playlists);
            await cacheInitialization;
            timer.Stop(); // No periodic mutation while observing upgrade state.
            NativeRequire(checks, "libraryLoaded", albums.Count == 1 && playlists.Count == 1);
            if (stage == "restore")
            {
                category = "session-restore";
                var saved = sessions.LoadPlayback(profile!.Id);
                NativeRequire(checks, "persistedSession", saved is { Index: 2, Shuffle: false, Repeat: true } && Math.Abs(saved.PositionSeconds - NativeAcceptance.Position) < .1);
                RestorePlayback(); // Actual app restoration; never reconstruct expected queue on this path.
                NativeRequire(checks, "duplicateQueue", queue.Select(s => s.Id).SequenceEqual(new[] { "native-song-a", "native-song-b", "native-song-a" }) && queueIndex == 2);
                NativeRequire(checks, "pausedRestoration", player.PlaybackSession.PlaybackState != MediaPlaybackState.Playing && !player.AutoPlay);
                NativeRequire(checks, "positionRestoration", Math.Abs((restoredPosition > 0 ? restoredPosition : player.PlaybackSession.Position.TotalSeconds) - NativeAcceptance.Position) < .5);
                NativeRequire(checks, "transportRestoration", C<ToggleButton>("RepeatQueueButton").IsChecked == true && C<ListView>("QueueList").SelectedItem is QueueEntry { Index: 2, Current: true } && playbackOrder?.Played.Count == 0);
                NativeRequire(checks, "remainingOrderRestoration", playbackOrder!.RemainingOrder.SequenceEqual(new[] { 1, 0 }));
            }
            category = "native-controls";
            await NavigateAsync("library", remember: false);
            root.UpdateLayout();
            var libraryPanel = C<StackPanel>("LibraryPanel");
            var shelves = NativeTree(libraryPanel).OfType<ItemsView>().ToArray();
            // Accept either card shape in setup so the pre-fix build reaches recycling.
            static FrameworkElement? ShelfCard(ItemContainer item) =>
                item.Child is Grid { Children: [FrameworkElement child] } ? child : item.Child as FrameworkElement;
            NativeRequire(checks, "populatedLibraryTree", LibraryScroll.Visibility == Visibility.Visible &&
                C<ScrollViewer>("MainScroll").Visibility == Visibility.Collapsed && shelves.Length == 3);
            await NativeAcceptance.WaitAsync(() => shelves.All(view => view.ItemsSource is IReadOnlyList<Card> { Count: > 0 } &&
                view.ScrollView is { ViewportWidth: > 0, HorizontalScrollBarVisibility: ScrollingScrollBarVisibility.Hidden } &&
                NativeTree(view).OfType<ItemContainer>().Any(item =>
                    ShelfCard(item) is { ActualWidth: > 0, ContextFlyout: not null } card &&
                    ReferenceEquals(item.ContextFlyout, card.ContextFlyout) && !string.IsNullOrEmpty(AutomationProperties.GetName(item)))));
            NativeRequire(checks, "realizedLibraryTree", NativeHasRealizedFixtureText(libraryPanel));
            for (int i = 0; i < shelves.Length; i++)
            {
                var shelf = shelves[i];
                var item = NativeTree(shelf).OfType<ItemContainer>()
                    .First(item => ShelfCard(item) is { ActualWidth: > 0, ContextFlyout: not null });
                var host = item.Child;
                shelf.ItemsSource = null; // Force the native repeater to recycle a realized card.
                await NativeAcceptance.WaitAsync(() => VisualTreeHelper.GetParent(item) is null);
                NativeRequire(checks, "libraryCardRecycled-" + i,
                    ReferenceEquals(item.Child, host) && host is Grid { Children.Count: 0 } &&
                    item.ContextFlyout is null && string.IsNullOrEmpty(AutomationProperties.GetName(item)));
            }
            foreach (var entry in new[] { ("AlbumsNav", "albums", "list"), ("PlaylistsNav", "playlists", "list"), ("ArtistsNav", "artists", "grid"), ("SongsNav", "songs", "grid") })
            {
                NativeInvoke(entry.Item1);
                await NativeAcceptance.WaitAsync(() => page == entry.Item2 && !browsePending);
                if (stage == "seed") SetMode(entry.Item3);
                else NativeRequire(checks, "viewRestoration-" + entry.Item2, mode == entry.Item3);
                root.UpdateLayout();
                NativeRequire(checks, "legacyViewport-" + entry.Item2, LibraryScroll.Visibility == Visibility.Collapsed &&
                    C<ScrollViewer>("MainScroll").Visibility == Visibility.Visible);
                NativeRequire(checks, "populatedTree-" + entry.Item2, NativeTree(C<StackPanel>("BrowsePanel")).OfType<ListViewBase>().Any(v => v.Items.Count > 0));
                await NativeAcceptance.WaitAsync(() => NativeHasRealizedFixtureText(C<StackPanel>("BrowsePanel")));
                NativeRequire(checks, "realizedTree-" + entry.Item2, NativeHasRealizedFixtureText(C<StackPanel>("BrowsePanel")));
            }
            NativeRequire(checks, "viewRestoration", ReadMode("albums") == "list" && ReadMode("playlists") == "list" && ReadMode("songs") == "grid");
            C<TextBox>("SearchBox").Text = "Native fixture";
            await NativeAcceptance.WaitAsync(() => !browsePending && query == "Native fixture");
            NativeRequire(checks, "searchControl", songs.Count == 2);
            await OpenCollectionAsync(artists[0]);
            NativeRequire(checks, "artistDetail", page == "detail" && detailIdentity.Kind == "artist" && detailSongs.Count == 2 && artistAlbums.Count == 1);
            root.UpdateLayout();
            await NativeAcceptance.WaitAsync(() => NativeHasRealizedFixtureText(C<GridView>("ArtistAlbumList")));
            var allSongs = NativeTree(C<StackPanel>("DetailHeader")).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "All songs");
            ((IInvokeProvider)new ButtonAutomationPeer(allSongs).GetPattern(PatternInterface.Invoke)).Invoke();
            root.UpdateLayout();
            await NativeAcceptance.WaitAsync(() => NativeHasRealizedFixtureText(C<ListView>("DetailList")));
            NativeRequire(checks, "artistSongsRealized", artistView == "songs" && C<ListView>("DetailList").Items.Count == 2);
            await OpenCollectionAsync(artistAlbums[0]);
            await GoBackAsync();
            NativeRequire(checks, "artistAlbumBack", detailIdentity.Kind == "artist" && artistView == "songs");
            await OpenCollectionAsync(albums[0]);
            NativeRequire(checks, "albumDetail", detailSongs.Count == 2 && page == "detail");
            await OpenCollectionAsync(playlists[0]);
            NativeRequire(checks, "playlistDetail", detailSongs.Count == 2);
            var detailHost = C<Grid>("DetailHost");
            var list = C<ListView>("DetailList");
            var heading = C<StackPanel>("DetailHeader").Children.OfType<Grid>().Single();
            Grid? FirstRatedRow() => NativeTree(list).OfType<Grid>().FirstOrDefault(g => g.Tag is 0 && g.ColumnDefinitions.Count == 5);
            // Resize the live detail viewport, independent of the runner's desktop DPI.
            detailHost.Width = 444;
            try
            {
                await NativeAcceptance.WaitAsync(() => FirstRatedRow() is { } row &&
                    row.Children.OfType<Button>().Any(b => Grid.GetColumn(b) == 3 && b.ActualWidth >= 40));
                var row = FirstRatedRow()!;
                NativeRequire(checks, "narrowPlaylistTitleBudget", row.ColumnDefinitions[1].ActualWidth - 52 >= 135);
                NativeRequire(checks, "narrowPlaylistColumnAlignment", heading.ColumnDefinitions.Zip(row.ColumnDefinitions)
                    .All(pair => Math.Abs(pair.First.ActualWidth - pair.Second.ActualWidth) <= 1));
            }
            finally { detailHost.ClearValue(FrameworkElement.WidthProperty); }
            if (stage == "seed")
            {
                queue = new List<Song> { detailSongs[0], detailSongs[1], detailSongs[0] };
                repeatMode = RepeatMode.Queue;
                playbackOrder = PlaybackOrder.Restore(new PlaybackSnapshot(profile!.Id, queue, 2, NativeAcceptance.Position, false, true)
                    { RemainingOrder = new[] { 0, 1 } });
                SelectTrack(2, false, NativeAcceptance.Position);
            }
            NativeCheckPlayerTitleLayout(checks);
            NativeInvoke("QueueButton");
            await NativeAcceptance.WaitAsync(() => C<Border>("QueuePane").Visibility == Visibility.Visible);
            root.UpdateLayout();
            await NativeAcceptance.WaitAsync(() => NativeHasRealizedFixtureText(C<ListView>("QueueList")));
            NativeRequire(checks, "populatedQueueTree", C<ListView>("QueueList").Items.OfType<QueueEntry>().Any(x => x.Heading == "Played") &&
                C<ListView>("QueueList").Items.OfType<QueueEntry>().Any(x => x.Current && x.Index == 2) &&
                NativeTree(C<ListView>("QueueList")).OfType<TextBlock>().Any(t => t.Text == "Native fixture A"));
            var queueList = C<ListView>("QueueList");
            ToggleButton? RealizedSongRepeat() => NativeTree(queueList).OfType<ToggleButton>()
                .SingleOrDefault(b => AutomationProperties.GetName(b) == "Repeat song" && b.ActualWidth > 0);
            await NativeAcceptance.WaitAsync(() => RealizedSongRepeat() is not null);
            var songRepeat = RealizedSongRepeat()!;
            var queueRepeat = C<ToggleButton>("RepeatQueueButton");
            var queueClose = C<Button>("CloseQueueButton");
            var nowHeading = NativeTree(queueList).OfType<TextBlock>().Single(t => t.Text == "Now playing");
            var queueRepeatPoint = queueRepeat.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, 0));
            var queueClosePoint = queueClose.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, 0));
            var songRepeatPoint = songRepeat.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, songRepeat.ActualHeight / 2));
            var nowHeadingPoint = nowHeading.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, nowHeading.ActualHeight / 2));
            NativeRequire(checks, "repeatSplitPlacement", queueRepeatPoint.X + queueRepeat.ActualWidth <= queueClosePoint.X &&
                Math.Abs(queueRepeatPoint.Y - queueClosePoint.Y) < 1 && songRepeatPoint.X > nowHeadingPoint.X &&
                Math.Abs(songRepeatPoint.Y - nowHeadingPoint.Y) < 1);
            void ToggleSongRepeat() => ((IToggleProvider)new ToggleButtonAutomationPeer(RealizedSongRepeat()!)
                .GetPattern(PatternInterface.Toggle)).Toggle();
            var queueToggle = (IToggleProvider)new ToggleButtonAutomationPeer(queueRepeat).GetPattern(PatternInterface.Toggle);
            ToggleSongRepeat();
            await NativeAcceptance.WaitAsync(() => RealizedSongRepeat()?.IsChecked == true && queueRepeat.IsChecked == true);
            NativeRequire(checks, "bothRepeatsSelected", sessions.LoadPlayback(profile!.Id)?.RepeatSetting == (RepeatMode.Queue | RepeatMode.Song));
            queueToggle.Toggle();
            await NativeAcceptance.WaitAsync(() => RealizedSongRepeat()?.IsChecked == true && queueRepeat.IsChecked == false);
            NativeRequire(checks, "repeatSongSelected", sessions.LoadPlayback(profile!.Id)?.RepeatSetting == RepeatMode.Song);
            queueToggle.Toggle();
            await NativeAcceptance.WaitAsync(() => RealizedSongRepeat()?.IsChecked == true && queueRepeat.IsChecked == true);
            ToggleSongRepeat();
            await NativeAcceptance.WaitAsync(() => RealizedSongRepeat()?.IsChecked == false && queueRepeat.IsChecked == true);
            NativeRequire(checks, "repeatQueueSelected", sessions.LoadPlayback(profile!.Id)?.RepeatSetting == RepeatMode.Queue);
            var pendingRows = queueList.Items.OfType<QueueEntry>().Where(x => x.PendingOffset >= 0).ToArray();
            NativeRequire(checks, "pendingOccurrenceRows", pendingRows.Select(x => x.PendingOffset).SequenceEqual(Enumerable.Range(0, pendingRows.Length)) &&
                pendingRows.Select(x => x.Index).SequenceEqual(playbackOrder!.RemainingOrder));
            await NativeAcceptance.WaitAsync(() => NativeTree(queueList).OfType<Button>().Any(b => AutomationProperties.GetName(b) == "Shuffle Up next" && b.ActualWidth > 0));
            var shuffle = NativeTree(queueList).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Shuffle Up next");
            NativeRequire(checks, "shuffleAccessibleAction", shuffle.IsEnabled && shuffle.ActualWidth >= 48 && shuffle.ActualHeight >= 48 &&
                new ButtonAutomationPeer(shuffle).GetPattern(PatternInterface.Toggle) is null);
            var sourceBefore = player.Source;
            long versionBefore = playbackVersion;
            var pendingBefore = playbackOrder!.RemainingOrder.ToArray();
            var playedBefore = playbackOrder.Played.ToArray();
            ((IInvokeProvider)new ButtonAutomationPeer(shuffle).GetPattern(PatternInterface.Invoke)).Invoke();
            await NativeAcceptance.WaitAsync(() => !pendingBefore.SequenceEqual(playbackOrder.RemainingOrder));
            NativeRequire(checks, "shuffleChangesOnlyPending", playbackOrder.RemainingOrder.Order().SequenceEqual(pendingBefore.Order()) &&
                queueIndex == 2 && playbackOrder.Played.SequenceEqual(playedBefore) && !playIntended && queueRepeat.IsChecked == true);
            NativeRequire(checks, "shufflePreservesSource", ReferenceEquals(sourceBefore, player.Source) && versionBefore == playbackVersion);
            root.UpdateLayout();
            await NativeAcceptance.WaitAsync(() => NativeTree(queueList).OfType<Expander>().Any());
            var playedDisclosure = NativeTree(queueList).OfType<Expander>().Single();
            var expand = (IExpandCollapseProvider)new ExpanderAutomationPeer(playedDisclosure).GetPattern(PatternInterface.ExpandCollapse);
            expand.Expand();
            await NativeAcceptance.WaitAsync(() => playedDisclosure.IsExpanded);
            NativeRequire(checks, "playedDisclosureExpansion", playedExpanded && expand.ExpandCollapseState == Microsoft.UI.Xaml.Automation.ExpandCollapseState.Expanded);
            expand.Collapse();
            NativeRequire(checks, "fixtureRequests", handler.Seen.Count == 6);
            category = "native-media";
            mediaStatus = await NativeMediaAsync(directory, stage);
            mediaWritten = true;
            // Preserve the exact paused upgrade fixture after the independent media probe.
            player.Pause();
            restoredPosition = NativeAcceptance.Position;
            category = "session-save";
            NativeRequire(checks, "sessionSaved", TrySavePlayback());
            var reread = sessions.LoadPlayback(profile!.Id);
            NativeRequire(checks, "duplicateQueue", reread is { Index: 2, Shuffle: false, Repeat: true } && reread.Queue.Select(s => s.Id).SequenceEqual(new[] { "native-song-a", "native-song-b", "native-song-a" }) && Math.Abs(reread.PositionSeconds - NativeAcceptance.Position) < .1);
            NativeRequire(checks, "remainingOrderSaved", reread!.RemainingOrder!.SequenceEqual(playbackOrder.RemainingOrder));
            category = "native-media";
            if (mediaStatus == "failed") throw new InvalidOperationException();
            status = "passed";
            category = "none";
        }
        catch (TimeoutException) { category += "-timeout"; }
        catch (Exception) { /* Only fixed phase codes leave this process. */ }
        finally
        {
            try
            {
                if (stage == "restore" && !string.IsNullOrWhiteSpace(directory))
                {
                    checks["vaultCleanup"] = NativeCleanupFixtureCredential();
                    if (!checks["vaultCleanup"] && status == "passed") { status = "failed"; category = "fixture-vault-cleanup"; }
                }
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    if (!mediaWritten && (stage is "seed" or "restore")) NativeAcceptance.Write(directory, stage + "-media-result.json", stage, "skipped", "prerequisite-failed", new Dictionary<string, bool> { ["audibleOutputVerified"] = false });
                    NativeAcceptance.Write(directory, stage + "-result.json", stage, status, category, checks, mediaStatus);
                    await Task.Delay(5000); // Bounded screenshot window for installed-app orchestration.
                }
            }
            finally { Close(); }
        }
    }

    private async Task<string> NativeMediaAsync(string directory, string stage)
    {
        var checks = new Dictionary<string, bool> { ["originalProductionPlayer"] = true, ["mediaOpened"] = false, ["seekVerified"] = false, ["pauseVerified"] = false, ["positionAdvanced"] = false, ["audibleOutputVerified"] = false };
        string status = "failed", category = "media-open";
        bool failed = false;
        Windows.Foundation.TypedEventHandler<MediaPlayer, MediaPlayerFailedEventArgs> onFailed = (_, _) => Volatile.Write(ref failed, true);
        try
        {
            var devices = await DeviceInformation.FindAllAsync(MediaDevice.GetAudioRenderSelector()).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
            checks["rendererAvailable"] = devices.Any(d => d.IsEnabled);
            // Missing renderer is a known prerequisite, not a catch-all excuse
            // for source, decoder, seek or pause failures later in this probe.
            if (!checks["rendererAvailable"])
            {
                status = "skipped";
                category = "no-audio-renderer";
                return "renderer-unavailable";
            }
            var expectedSource = player.Source ?? throw new InvalidOperationException();
            player.MediaFailed += onFailed;
            // SelectTrack/RestorePlayback already opened the supplied WAV via
            // the production MediaPlayer. Observe that one source throughout;
            // never let an earlier source event attest to a replacement opening.
            await NativeAcceptance.WaitAsync(() => Volatile.Read(ref failed) ||
                (ReferenceEquals(player.Source, expectedSource) && player.PlaybackSession.CanSeek && player.PlaybackSession.NaturalDuration.TotalSeconds >= 12), 15000);
            if (Volatile.Read(ref failed) || !ReferenceEquals(player.Source, expectedSource)) throw new InvalidOperationException();
            checks["mediaOpened"] = true;
            checks["sourceStable"] = true;
            if (stage == "restore")
            {
                category = "restored-native-position";
                await NativeAcceptance.WaitAsync(() => Volatile.Read(ref failed) || (player.PlaybackSession.CanSeek && player.PlaybackSession.NaturalDuration.TotalSeconds > 0 && restoredPosition == 0), 15000);
                checks["restoredNativeSeek"] = !Volatile.Read(ref failed) && Math.Abs(player.PlaybackSession.Position.TotalSeconds - NativeAcceptance.Position) < .5;
                checks["restoredNativePaused"] = player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused;
                if (!checks["restoredNativeSeek"] || !checks["restoredNativePaused"]) throw new InvalidOperationException();
            }
            category = "media-seek";
            if (!player.PlaybackSession.CanSeek || player.PlaybackSession.NaturalDuration.TotalSeconds < 12) throw new InvalidOperationException();
            player.PlaybackSession.Position = TimeSpan.FromSeconds(NativeAcceptance.Position);
            await NativeAcceptance.WaitAsync(() => Math.Abs(player.PlaybackSession.Position.TotalSeconds - NativeAcceptance.Position) < .5);
            checks["seekVerified"] = true;
            player.Pause();
            await NativeAcceptance.WaitAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused);
            double initialPause = player.PlaybackSession.Position.TotalSeconds;
            await Task.Delay(400);
            checks["pauseVerified"] = Math.Abs(player.PlaybackSession.Position.TotalSeconds - initialPause) < .15;
            if (!checks["pauseVerified"]) throw new InvalidOperationException();
            category = "media-advancement";
            double start = player.PlaybackSession.Position.TotalSeconds;
            player.Play();
            await NativeAcceptance.WaitAsync(() => Volatile.Read(ref failed) || (player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing && player.PlaybackSession.Position.TotalSeconds > start + .25));
            if (Volatile.Read(ref failed)) throw new InvalidOperationException();
            checks["positionAdvanced"] = true;
            category = "media-pause";
            player.Pause();
            await NativeAcceptance.WaitAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused);
            double paused = player.PlaybackSession.Position.TotalSeconds;
            await Task.Delay(400);
            checks["pauseVerified"] = Math.Abs(player.PlaybackSession.Position.TotalSeconds - paused) < .15;
            if (!checks["pauseVerified"] || !ReferenceEquals(player.Source, expectedSource)) throw new InvalidOperationException();
            status = "verified";
            category = "transport-only-not-audibility";
        }
        catch (Exception) { /* Independent source/seek/pause failures remain failed. */ }
        finally
        {
            player.MediaFailed -= onFailed;
            player.Pause();
            NativeAcceptance.Write(directory, stage + "-media-result.json", stage, status, category, checks);
        }
        return status switch { "verified" => "passed", "skipped" => "renderer-unavailable", _ => "failed" };
    }
}
#endif
