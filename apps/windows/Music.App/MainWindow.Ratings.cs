using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Music.Core;

namespace Music.App;

public sealed partial class MainWindow
{
    private SongRatingSession? ratingSession;
    private bool ratingWritePending;
    private Flyout? activeRatingFlyout;
    private event Action? RatingViewsChanged;
    private Action<int, bool> refreshPlayerRating = null!;

    private void InitializeRatings()
    {
        C<ContentControl>("PlayerRatingHost").Content = SongRatingView.CreateInline(rating =>
        {
            if (queueIndex >= 0 && queueIndex < queue.Count)
                _ = ChangeRatingAsync(queue[queueIndex], rating, connectionLease);
        }, out refreshPlayerRating, previewOnHover: false, captureClear: CapturePlayerRatingClear);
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

    private void ShowRatingPicker(Button button, Song song, RequestGate.Lease owner)
    {
        if (!RatingAvailable(owner)) return;
        activeRatingFlyout?.Hide();
        var picker = SongRatingView.CreatePicker(song, GetRating(song, owner),
            rating => { if (button.IsLoaded) _ = ChangeRatingAsync(song, rating, owner); });
        picker.Placement = FlyoutPlacementMode.Left;
        activeRatingFlyout = picker;
        picker.Closed += (_, _) => { if (ReferenceEquals(activeRatingFlyout, picker)) activeRatingFlyout = null; };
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
        refreshPlayerRating(song is null ? 0 : GetRating(song, connectionLease), song is not null && RatingAvailable(connectionLease));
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
