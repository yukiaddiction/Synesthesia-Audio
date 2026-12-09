#if WINDOWS
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Microsoft.UI.Xaml.Controls;
using Windows.Media;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Integrates playback state, metadata, and hardware media keys with Windows System Media Transport Controls (SMTC).
/// </summary>
public sealed class WindowsAudioPlatformService : IAudioPlatformService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<WindowsAudioPlatformService> _logger;
    private SystemMediaTransportControls? _smtc;

    public WindowsAudioPlatformService(IServiceProvider services, ILogger<WindowsAudioPlatformService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public void OnPlayStarted(MediaElement mediaElement)
    {
        MainThread.BeginInvokeOnMainThread(() => TryAttachSmtc(mediaElement));
    }

    public void OnAlbumChanged(string albumFolderPath) { }

    public void OnPlaybackStateChanged(bool isPlaying, string? trackTitle, string albumFolderPath, long positionMs = 0)
    {
        var smtc = _smtc;
        if (smtc == null) return;

        try
        {
            smtc.PlaybackStatus = isPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Updating Windows SMTC playback status failed");
        }
    }

    public void OnMediaOpened(string? trackTitle, string? artist, string albumFolderPath, long durationMs = 0, string? coverPath = null, bool isRedacted = false)
    {
        var smtc = _smtc;
        if (smtc == null) return;

        try
        {
            var updater = smtc.DisplayUpdater;
            updater.Type = MediaPlaybackType.Music;
            updater.MusicProperties.Title = trackTitle ?? "Synesthesia Audio";
            updater.MusicProperties.Artist = string.IsNullOrWhiteSpace(artist) ? AppConstants.DefaultArtist : artist;
            updater.Thumbnail = (!isRedacted && !string.IsNullOrEmpty(coverPath) && File.Exists(coverPath))
                ? Windows.Storage.Streams.RandomAccessStreamReference.CreateFromUri(new Uri(coverPath))
                : null;
            updater.Update();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Updating Windows SMTC metadata failed");
        }
    }

    public void OnPlaybackStopped()
    {
        var smtc = _smtc;
        if (smtc == null) return;
        try
        {
            smtc.PlaybackStatus = MediaPlaybackStatus.Stopped;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Stopping Windows SMTC failed");
        }
    }

    public bool RequestAudioFocus() => true;

    public void AbandonAudioFocus() { }

    public string PublishArtwork(string coverPath) => new Uri(coverPath).AbsoluteUri;

    public void OnMediaDetached()
    {
        var smtc = _smtc;
        _smtc = null;
        if (smtc != null)
        {
            try
            {
                smtc.ButtonPressed -= OnSmtcButtonPressed;
                smtc.IsEnabled = false;
            }
            catch { }
        }
    }

    private void TryAttachSmtc(MediaElement mediaElement)
    {
        try
        {
            var platformView = mediaElement.Handler?.PlatformView;
            MediaPlayerElement? mpe = platformView as MediaPlayerElement;

            if (mpe == null && platformView != null)
            {
                var prop = platformView.GetType().GetProperty("MediaPlayerElement")
                    ?? platformView.GetType().GetProperty("PlatformView");
                mpe = prop?.GetValue(platformView) as MediaPlayerElement;
            }

            var player = mpe?.MediaPlayer;
            if (player == null) return;

            var smtc = player.SystemMediaTransportControls;
            if (ReferenceEquals(_smtc, smtc)) return;

            OnMediaDetached();

            // Let our service handle Next/Prev/Play/Pause so playlist navigation works via hardware media keys.
            player.CommandManager.IsEnabled = false;
            smtc.IsEnabled = true;
            smtc.IsPlayEnabled = true;
            smtc.IsPauseEnabled = true;
            smtc.IsNextEnabled = true;
            smtc.IsPreviousEnabled = true;
            smtc.IsStopEnabled = true;
            smtc.ButtonPressed += OnSmtcButtonPressed;
            _smtc = smtc;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Attaching Windows SMTC failed");
        }
    }

    private void OnSmtcButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            var audio = _services.GetService<AudioService>();
            if (audio == null) return;

            switch (args.Button)
            {
                case SystemMediaTransportControlsButton.Play:
                    audio.Play();
                    break;
                case SystemMediaTransportControlsButton.Pause:
                    audio.Pause();
                    break;
                case SystemMediaTransportControlsButton.Next:
                    audio.PlayNext();
                    break;
                case SystemMediaTransportControlsButton.Previous:
                    audio.PlayPrevious();
                    break;
                case SystemMediaTransportControlsButton.Stop:
                    audio.Stop();
                    break;
            }
        });
    }
}
#endif
