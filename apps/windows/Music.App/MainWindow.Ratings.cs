using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Music.Core;

namespace Music.App;

public sealed partial class MainWindow
{
    private SongRatingSession? ratingSession;
    private bool ratingWritePending;
    private Flyout? activeRatingFlyout;
    private long? playerRatingFlyoutVersion;
    private event Action? RatingViewsChanged;
    private Action<int, bool> refreshPlayerRating = null!;

    private void InitializeRatings()
    {
        C<ContentControl>("PlayerRatingHost").Content = SongRatingView.CreateInline(rating =>
        {
            if (queueIndex >= 0 && queueIndex < queue.Count)
                _ = ChangeRatingAsync(queue[queueIndex], rating, connectionLease);
        }, out refreshPlayerRating, previewOnHover: false, captureClear: CapturePlayerRatingClear);
        C<Button>("PlayerRatingButton").Click += (sender, _) =>
        {
            if (sender is not Button { Visibility: Visibility.Visible } button || queueIndex < 0 || queueIndex >= queue.Count) return;
            var song = queue[queueIndex];
            long version = playbackVersion;
            ShowRatingPicker(button, song, connectionLease, FlyoutPlacementMode.Top, version);
        };
        UpdatePlayerRating();
    }

    private void SetPlayerRatingCompact(bool compact)
    {
        var badge = C<Button>("PlayerRatingButton");
        if ((badge.Visibility == Visibility.Visible) == compact) return;
        var host = C<ContentControl>("PlayerRatingHost");
        var stars = ((StackPanel)host.Content).Children.OfType<Button>();
        var focused = host.XamlRoot is { } xamlRoot ? FocusManager.GetFocusedElement(xamlRoot) as Button : null;
        bool transferFocus = focused is not null && (compact ? stars.Contains(focused) : focused == badge);
        if (compact)
        {
            foreach (var star in stars) star.ContextFlyout?.Hide();
            badge.Visibility = Visibility.Visible;
            if (transferFocus) badge.Focus(FocusState.Keyboard);
            host.Visibility = Visibility.Collapsed;
        }
        else
        {
            host.Visibility = Visibility.Visible;
            if (activeRatingFlyout is { } picker && ReferenceEquals(picker.Target, badge))
            {
                // Standard flyouts move focus off the badge. After native dismissal,
                // move it into the replacement rather than the now-hidden launcher.
                picker.Closed += RestoreWideRatingFocus;
                picker.Hide();
                void RestoreWideRatingFocus(object? sender, object args)
                {
                    picker.Closed -= RestoreWideRatingFocus;
                    if (host.Visibility == Visibility.Visible) stars.FirstOrDefault(star => star.IsTabStop)?.Focus(FocusState.Keyboard);
                }
            }
            if (transferFocus) stars.FirstOrDefault(star => star.IsTabStop)?.Focus(FocusState.Keyboard);
            badge.Visibility = Visibility.Collapsed;
        }
    }

    private Action? CapturePlayerRatingClear()
    {
        if (queueIndex < 0 || queueIndex >= queue.Count || !RatingAvailable(connectionLease)) return null;
        var song = queue[queueIndex];
        var owner = connectionLease;
        long version = playbackVersion;
        return () =>
        {
            if (version == playbackVersion && queueIndex >= 0 && queueIndex < queue.Count && queue[queueIndex].Id == song.Id)
                _ = ChangeRatingAsync(song, 0, owner);
        };
    }

    private void ResetRatings(NavidromeClient? target)
    {
        activeRatingFlyout?.Hide();
        ratingSession = null;
        if (target is not null) ratingSession = new SongRatingSession(target.RateSongAsync, target.GetSongRatingAsync);
        ratingWritePending = false;
        C<InfoBar>("RatingNotice").IsOpen = false;
        RefreshRatingViews();
    }

    private bool RatingAvailable(RequestGate.Lease owner) => !closed && !accountChangePending &&
        !offlineSettings.Offline && !ratingWritePending && ratingSession is not null && connectionGate.IsCurrent(owner);

    private int GetRating(Song song, RequestGate.Lease owner) => connectionGate.IsCurrent(owner)
        ? ratingSession?.Get(song) ?? Math.Clamp(song.UserRating, 0, 5) : Math.Clamp(song.UserRating, 0, 5);

    private Song ApplyConfirmedRating(Song song) => ratingSession?.Apply(song) ?? song;

    private void BindRatingView(FrameworkElement element, Song song, RequestGate.Lease owner, Action<int, bool> paint)
    {
        void Refresh() => paint(GetRating(song, owner), RatingAvailable(owner));
        element.Loaded += (_, _) => { RatingViewsChanged -= Refresh; RatingViewsChanged += Refresh; Refresh(); };
        element.Unloaded += (_, _) => RatingViewsChanged -= Refresh;
        Refresh();
    }

    private FrameworkElement CreateInlineRating(Song song, RequestGate.Lease owner)
    {
        var control = SongRatingView.CreateInline(rating => _ = ChangeRatingAsync(song, rating, owner), out var paint);
        BindRatingView(control, song, owner, paint);
        return control;
    }

    private Button CreateCompactRating(Song song, RequestGate.Lease owner, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var button = new Button { Width = 40, MinWidth = 0, Height = 32, Padding = new(2, 0, 2, 0),
            BorderThickness = new(0), Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = alignment };
        button.Click += (_, _) => ShowRatingPicker(button, song, owner);
        button.Unloaded += (_, _) => { if (ReferenceEquals(activeRatingFlyout?.Target, button)) activeRatingFlyout.Hide(); };
        BindRatingView(button, song, owner, (rating, enabled) => SongRatingView.UpdateTrigger(button, song, rating, enabled));
        return button;
    }

    private void ShowRatingPicker(Button button, Song song, RequestGate.Lease owner,
        FlyoutPlacementMode placement = FlyoutPlacementMode.Left, long? playerVersion = null)
    {
        if (!RatingAvailable(owner)) return;
        activeRatingFlyout?.Hide();
        var picker = SongRatingView.CreatePicker(song, GetRating(song, owner), rating =>
        {
            if (!button.IsLoaded || (playerVersion is long version &&
                (version != playbackVersion || button.Visibility != Visibility.Visible ||
                 queueIndex < 0 || queueIndex >= queue.Count || queue[queueIndex].Id != song.Id))) return;
            _ = ChangeRatingAsync(song, rating, owner);
        });
        picker.Placement = placement;
        activeRatingFlyout = picker;
        playerRatingFlyoutVersion = playerVersion;
        picker.Closed += (_, _) =>
        {
            if (!ReferenceEquals(activeRatingFlyout, picker)) return;
            activeRatingFlyout = null;
            playerRatingFlyoutVersion = null;
        };
        picker.ShowAt(button);
    }

    private void RefreshRatingViews()
    {
        if (!RatingAvailable(connectionLease)) activeRatingFlyout?.Hide();
        RatingViewsChanged?.Invoke();
        UpdatePlayerRating();
    }

    private void UpdatePlayerRating()
    {
        Song? song = queueIndex >= 0 && queueIndex < queue.Count ? queue[queueIndex] : null;
        if (playerRatingFlyoutVersion is long version && version != playbackVersion) activeRatingFlyout?.Hide();
        int rating = song is null ? 0 : GetRating(song, connectionLease);
        bool enabled = song is not null && RatingAvailable(connectionLease);
        refreshPlayerRating(rating, enabled);
        SongRatingView.UpdateTrigger(C<Button>("PlayerRatingButton"), song, rating, enabled);
    }

    private async Task ChangeRatingAsync(Song song, int rating, RequestGate.Lease owner)
    {
        var state = ratingSession;
        if (state is null || !RatingAvailable(owner)) return;

        ratingWritePending = true;
        RefreshRatingViews();
        try
        {
            var result = await state.SetAsync(song, rating, owner.Token);
            if (!OwnsRatingResult(state, owner) || result is null) return;
            C<InfoBar>("RatingNotice").IsOpen = false;
            SavePlayback();
        }
        catch (Exception) when (!OwnsRatingResult(state, owner)) { }
        catch
        {
            var notice = C<InfoBar>("RatingNotice");
            notice.Message = "Could not confirm the rating with the server. Try again when connected.";
            notice.IsOpen = true;
        }
        finally
        {
            if (ReferenceEquals(state, ratingSession) && !closed)
            {
                ratingWritePending = false;
                RefreshRatingViews();
            }
        }
    }

    private bool OwnsRatingResult(SongRatingSession session, RequestGate.Lease owner) =>
        !closed && ReferenceEquals(session, ratingSession) && connectionGate.IsCurrent(owner);
}
