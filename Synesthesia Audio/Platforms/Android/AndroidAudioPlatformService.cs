using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;

namespace Synesthesia_Audio.Services;

public class AndroidAudioPlatformService : IAudioPlatformService
{
    private readonly ILogger<AndroidAudioPlatformService> _logger;

    public AndroidAudioPlatformService(ILogger<AndroidAudioPlatformService> logger) => _logger = logger;
    public void OnPlayStarted(MediaElement mediaElement)
    {
        // Audio focus is not requested here: AudioService takes it before playback starts, so nothing plays over the
        // previous focus holder.
        Platforms.Android.MediaSessionHelper.TryWrapSessionPlayer(mediaElement);
    }

    public void OnAlbumChanged(string albumFolderPath)
    {
        Platforms.Android.MediaSessionHelper.UpdateSessionActivityIntent(albumFolderPath);
    }

    public void OnPlaybackStateChanged(bool isPlaying, string? trackTitle, string albumFolderPath, long positionMs = 0)
    {
        if (isPlaying)
            Platforms.Android.AndroidMediaSession.EnsureSession();

        // Our session carries the transport state; otherwise the notification shows the wrong play/pause and headset
        // buttons act on a session that thinks it is stopped.
        Platforms.Android.MediaSessionHelper.UpdatePlaybackState(isPlaying, positionMs);

        if (isPlaying)
        {
            Platforms.Android.WakeLockHelper.Acquire();
            Platforms.Android.MediaPlaybackForegroundService.UpdateNotification();
            // Resuming re-promotes a notification the pause made dismissible.
            Platforms.Android.MediaPlaybackForegroundService.PromoteToForeground();
        }
        else
        {
            Platforms.Android.WakeLockHelper.Release();

            // Refresh the Play action icon before detaching so a paused notification stays accurate and swipeable.
            Platforms.Android.MediaPlaybackForegroundService.RefreshNotification(isPlaying: false);
            Platforms.Android.MediaPlaybackForegroundService.DemoteToBackground();
        }
    }

    public void OnMediaOpened(string? trackTitle, string? artist, string albumFolderPath, long durationMs = 0, string? coverPath = null, bool isRedacted = false)
    {
        if (trackTitle == null) return;

        var resolvedArtist = string.IsNullOrWhiteSpace(artist) ? AppConstants.DefaultArtist : artist;

        // Ensure the session exists before starting the foreground service so the first track's notification binds MediaStyle immediately.
        Platforms.Android.AndroidMediaSession.EnsureSession();
        global::Android.Graphics.Bitmap? artwork = null;
        if (!isRedacted && !string.IsNullOrEmpty(coverPath) && File.Exists(coverPath))
        {
            // Reuse the subsampled (<=512px) cached bitmap instead of full-resolution BitmapFactory.DecodeFile.
            try { artwork = Platforms.Android.MediaPlaybackForegroundService.LoadArtworkBitmap(coverPath); }
            catch (Exception ex) { _logger.LogDebug(ex, "Decoding initial MediaSession artwork failed"); }
        }
        Platforms.Android.MediaSessionHelper.UpdateMetadata(trackTitle, resolvedArtist, durationMs, artwork: artwork);
        if (!isRedacted)
            Platforms.Android.MediaPlaybackForegroundService.UpdateNotification();
        Platforms.Android.MediaPlaybackForegroundService.StartPlaybackService(trackTitle, resolvedArtist, albumFolderPath, isRedacted);
    }

    public void OnPlaybackStopped()
    {
        Platforms.Android.WakeLockHelper.Release();
        Platforms.Android.AudioFocusHelper.Instance.AbandonFocus();
        Platforms.Android.MediaPlaybackForegroundService.StopPlaybackService();
    }

    // Remembered so the system UI's read grant can be revoked when the cover changes.
    private string? _grantedArtworkUri;

    public string PublishArtwork(string coverPath)
    {
        if (string.IsNullOrWhiteSpace(coverPath) || !File.Exists(coverPath)) return string.Empty;

        try
        {
            var context = global::Android.App.Application.Context;
            var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(
                context,
                context.PackageName + ".fileprovider",
                new Java.IO.File(coverPath));

            // Otherwise the process accumulates one grant per cover.
            RevokeGrantedArtwork(context);

            context.GrantUriPermission(
                "com.android.systemui", uri, global::Android.Content.ActivityFlags.GrantReadUriPermission);

            _grantedArtworkUri = uri?.ToString();
            return _grantedArtworkUri ?? string.Empty;
        }
        catch (Exception ex)
        {
            // Cover may reside outside FileProvider's configured roots (e.g. an arbitrary local folder).
            _logger.LogDebug(ex, "PublishArtwork skipped for cover outside FileProvider paths");
            return string.Empty;
        }
    }

    public void OnMediaDetached()
    {
        Platforms.Android.WakeLockHelper.Release();
        try
        {
            // The process outlives the activity, so the session statics must be cleared or the next window's session is
            // never wrapped and its next/previous buttons are dead.
            Platforms.Android.MediaSessionHelper.ResetSession();
        }
        catch (System.Exception ex)
        {
            _logger.LogWarning(ex, "Resetting the Android media session during detach failed");
        }

        RevokeGrantedArtwork(global::Android.App.Application.Context);
    }

    private void RevokeGrantedArtwork(global::Android.Content.Context context)
    {
        var previous = _grantedArtworkUri;
        _grantedArtworkUri = null;
        if (previous == null) return;

        try
        {
            context.RevokeUriPermission(
                global::Android.Net.Uri.Parse(previous),
                global::Android.Content.ActivityFlags.GrantReadUriPermission);
        }
        catch (System.Exception ex)
        {
            _logger.LogDebug(ex, "Revoking a previous artwork grant failed");
        }
    }
    public bool RequestAudioFocus() => Platforms.Android.AudioFocusHelper.Instance.RequestFocus();

    public void AbandonAudioFocus() => Platforms.Android.AudioFocusHelper.Instance.AbandonFocus();
}
