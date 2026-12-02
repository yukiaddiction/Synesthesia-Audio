using Android.Content;
using Android.Support.V4.Media;
using Android.Support.V4.Media.Session;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Synesthesia_Audio.Services.Logging;

namespace Synesthesia_Audio.Platforms.Android;

/// <summary>
/// The app's own media session, so nothing depends on CommunityToolkit's private MediaElement internals. The system
/// binds to it for the lock screen, notification and headset buttons; playback itself stays with MediaElement.
/// </summary>
internal static class AndroidMediaSession
{
    private const string Tag = "synesthesia-audio";
    private const string LogCategory = "MediaSession";

    // Static classes cannot be generic arguments (CS0718), so the log category is a nested marker type.
    private sealed class LogMarker { }
    private static readonly ILogger<LogMarker> Log = AppLog.Get<LogMarker>();

    private static MediaSessionCompat? _session;
    private static Callback? _callback;
    private static string _lastAlbumFolderPath = string.Empty;

    // Process-wide on purpose: the system holds a reference to the session, so it belongs to the process, not a window.
    internal static MediaSessionCompat? Current => _session;

    internal static MediaSessionCompat EnsureSession()
    {
        if (_session != null)
        {
            if (!_session.Active) _session.Active = true;
            return _session;
        }

        var context = global::Android.App.Application.Context;
        var session = new MediaSessionCompat(context, Tag);
        session.SetFlags(MediaSessionCompat.FlagHandlesMediaButtons | MediaSessionCompat.FlagHandlesTransportControls);

        _callback = new Callback();
        session.SetCallback(_callback);
        session.Active = true;

        _session = session;
        UpdatePlaybackState(playing: false, positionMs: 0);
        UpdateActivityIntent();

        Log.LogInformation("{Category}: own media session created", LogCategory);
        return session;
    }

    // Without the actions the system shows a bare notification instead of transport controls.
    internal static void UpdatePlaybackState(bool playing, long positionMs)
    {
        var session = _session;
        if (session == null) return;

        const long actions =
            PlaybackStateCompat.ActionPlay |
            PlaybackStateCompat.ActionPause |
            PlaybackStateCompat.ActionPlayPause |
            PlaybackStateCompat.ActionSkipToNext |
            PlaybackStateCompat.ActionSkipToPrevious |
            PlaybackStateCompat.ActionSeekTo;

        var state = playing ? PlaybackStateCompat.StatePlaying : PlaybackStateCompat.StatePaused;

        var playbackState = new PlaybackStateCompat.Builder()
            .SetActions(actions)
            .SetState(state, Math.Max(0, positionMs), playing ? 1f : 0f)
            .Build();

        session.SetPlaybackState(playbackState);
    }

    internal static void UpdateMetadata(string? title, string? artist, long durationMs, global::Android.Graphics.Bitmap? artwork)
    {
        var session = _session;
        if (session == null) return;

        var builder = new MediaMetadataCompat.Builder()
            .PutString(MediaMetadataCompat.MetadataKeyTitle, title ?? string.Empty)
            .PutString(MediaMetadataCompat.MetadataKeyArtist, artist ?? string.Empty)
            .PutLong(MediaMetadataCompat.MetadataKeyDuration, Math.Max(0, durationMs));

        if (artwork != null)
        {
            builder.PutBitmap(MediaMetadataCompat.MetadataKeyArt, artwork);
            builder.PutBitmap(MediaMetadataCompat.MetadataKeyAlbumArt, artwork);
        }

        session.SetMetadata(builder.Build());
    }

    internal static void UpdateActivityIntent() =>
        UpdateActivityIntent(_lastAlbumFolderPath);

    internal static void UpdateActivityIntent(string albumFolderPath)
    {
        _lastAlbumFolderPath = albumFolderPath ?? string.Empty;

        var session = _session;
        if (session == null) return;

        var context = global::Android.App.Application.Context;
        session.SetSessionActivity(AndroidNotificationHelper.BuildContentIntent(context, _lastAlbumFolderPath));
    }

    /// <summary>
    /// The process outlives the window, so a session left behind would be replaced on the next attach while the system
    /// still pointed at the dead one.
    /// </summary>
    internal static void Reset()
    {
        var session = _session;
        _session = null;
        _callback = null;

        if (session == null) return;

        try
        {
            session.Active = false;
            session.Release();
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "{Category}: releasing the session failed", LogCategory);
        }
    }

    // Drives AudioService rather than a player, because the player belongs to MediaElement.
    private sealed class Callback : MediaSessionCompat.Callback
    {
        private static Services.AudioService? Audio =>
            IPlatformApplication.Current?.Services?.GetService<Services.AudioService>();

        private static void OnUi(Action<Services.AudioService> action)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var audio = Audio;
                if (audio != null) action(audio);
            });
        }

        public override void OnPlay()
        {
            base.OnPlay();
            OnUi(static audio => audio.Play());
        }

        public override void OnPause()
        {
            base.OnPause();
            OnUi(static audio => audio.Pause());
        }

        public override void OnStop()
        {
            base.OnStop();
            OnUi(static audio => audio.Pause());
        }

        public override void OnSkipToNext()
        {
            base.OnSkipToNext();
            OnUi(static audio => audio.PlayNext());
        }

        public override void OnSkipToPrevious()
        {
            base.OnSkipToPrevious();
            OnUi(static audio => audio.PreviousTrack());
        }

        public override void OnSeekTo(long positionMs)
        {
            base.OnSeekTo(positionMs);
            var target = TimeSpan.FromMilliseconds(Math.Max(0, positionMs));
            OnUi(audio => audio.SeekTo(target));
        }
    }
}
