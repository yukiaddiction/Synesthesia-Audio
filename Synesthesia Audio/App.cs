using System.ComponentModel;
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views;

namespace Synesthesia_Audio;

public class App : Application
{
    private readonly IServiceProvider _services;
    private readonly SettingsService _settingsService;
    private readonly AudioService _audioService;
    private readonly PlaybackSessionService _sessionService;
    private readonly TagMappingService _tagMappingService;
    private readonly LibraryCacheService _cacheService;
    private readonly ScanStateService _scanStateService;
    private readonly WorkProgressService _workProgressService;
    private readonly PlaylistService _playlistService;
    private readonly DiscreetModeService _discreetMode;
    private readonly MainViewModel _mainViewModel;
    private readonly ILogger<App> _logger;
    private bool _sessionRestoreStarted;

    public App(
        IServiceProvider services,
        SettingsService settingsService,
        AudioService audioService,
        PlaybackSessionService sessionService,
        TagMappingService tagMappingService,
        LibraryCacheService cacheService,
        ScanStateService scanStateService,
        WorkProgressService workProgressService,
        PlaylistService playlistService,
        DiscreetModeService discreetMode,
        MainViewModel mainViewModel,
        ILogger<App> logger)
    {
        _services = services;
        _settingsService = settingsService;
        _audioService = audioService;
        _sessionService = sessionService;
        _tagMappingService = tagMappingService;
        _cacheService = cacheService;
        _scanStateService = scanStateService;
        _workProgressService = workProgressService;
        _playlistService = playlistService;
        _discreetMode = discreetMode;
        _mainViewModel = mainViewModel;
        _logger = logger;
        UserAppTheme = settingsService.CurrentSettings.IsDarkMode ? AppTheme.Dark : AppTheme.Light;

        _logger.LogInformation("App started — theme: {Theme}", UserAppTheme);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // A re-created activity needs a fresh Shell; reusing one crashed with a null MauiContext.
        var shell = _services.GetRequiredService<AppShell>();

        // A view can't be re-parented into a new window, so each window gets its own element.
        var mediaElement = new MediaElement
        {
            ShouldShowPlaybackControls = false,
            WidthRequest = 0,
            HeightRequest = 0,
            Opacity = 0
        };
        _audioService.SetMediaElement(mediaElement);
        shell.SetMediaElement(mediaElement);

        // Log purging is file I/O, so it runs off the UI thread once the window exists, not on the startup path.
        Task.Run(static () => Services.Logging.FileLogger.PurgeOldLogs()).FireAndForget(ex =>
            _logger.LogDebug(ex, "Purging old log files failed"));

        var window = new Window(shell);

        // Declared outside the WINDOWS block because shutdown unsubscribes it on every platform.
        EventHandler<AppThemeChangedEventArgs>? themeChangedHandler = null;

#if WINDOWS
        // The minimum size is what the wide desktop layout needs to fit.
        window.Width = Preferences.Get("WindowWidth", 1440d);
        window.Height = Preferences.Get("WindowHeight", 900d);
        window.MinimumWidth = 880;
        window.MinimumHeight = 640;

        // Per window, not a field on the singleton App, so a re-created window gets its chrome and shortcuts again.
        var desktopChromeApplied = false;

        window.HandlerChanged += (_, _) =>
        {
            if (desktopChromeApplied)
                return;

            if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native)
            {
                desktopChromeApplied = true;
                Desktop.WindowChrome.Apply(native, Application.Current?.RequestedTheme == AppTheme.Dark);
                Desktop.KeyboardShortcuts.Attach(
                    native,
                    _services.GetService<Services.AudioService>(),
                    _services.GetService<ViewModels.MainViewModel>());
            }
        };

        // Application outlives the window, so this handler is removed in Destroying or it would leak per re-created window.
        if (Application.Current != null)
        {
            themeChangedHandler = (_, args) => MainThread.BeginInvokeOnMainThread(() => ApplyDesktopChrome(window, args.RequestedTheme));
            Application.Current.RequestedThemeChanged += themeChangedHandler;
        }
#endif

        window.Destroying += (s, e) =>
        {
            try
            {
                if (themeChangedHandler != null && Application.Current != null)
                {
                    Application.Current.RequestedThemeChanged -= themeChangedHandler;
                }

                SaveWindowBounds(window);
                _audioService.DetachMediaElement();
                FlushStoresOnShutdown();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "App shutdown cleanup failed");
            }
        };
        window.Stopped += (s, e) =>
        {
            try
            {
                _discreetMode.LockR18();
                SaveWindowBounds(window);
                FlushStoresOnShutdown();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Cache flush on window stop failed");
            }
        };
        window.Resumed += (s, e) =>
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    await _mainViewModel.HandleResumeAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Resume handling failed");
                }
            });
        };
        if (!_sessionRestoreStarted)
        {
            _sessionRestoreStarted = true;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    await Task.Delay(300);
                    await _audioService.TryRestoreSessionAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Session restore failed");
                }
            });
        }

        return window;
    }

    private static void SaveWindowBounds(Window window)
    {
#if WINDOWS
        try
        {
            if (window.Width > 0)
                Preferences.Set("WindowWidth", window.Width);
            if (window.Height > 0)
                Preferences.Set("WindowHeight", window.Height);
        }
        catch
        {
            // Remembering the size is a convenience; never let it fail shutdown.
        }
#endif
    }

    private void FlushStoresOnShutdown()
    {
        _cacheService.FlushPendingSave();
        _scanStateService.FlushPendingSave();
        _workProgressService.FlushPendingSave();
        _playlistService.FlushPendingSave();
        try { _settingsService.FlushAsync().GetAwaiter().GetResult(); } catch (Exception ex) { _logger.LogDebug(ex, "Settings flush failed"); }
        try { _sessionService.FlushAsync().GetAwaiter().GetResult(); } catch (Exception ex) { _logger.LogDebug(ex, "Session flush failed"); }
        try { _tagMappingService.FlushAsync().GetAwaiter().GetResult(); } catch (Exception ex) { _logger.LogDebug(ex, "Tag mappings flush failed"); }
        Services.Logging.FileLogWriter.FlushSync();
    }

#if WINDOWS
    private static void ApplyDesktopChrome(Window window, AppTheme requestedTheme)
    {
        if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native)
        {
            var isDark = requestedTheme == AppTheme.Unspecified
                ? Application.Current?.RequestedTheme == AppTheme.Dark
                : requestedTheme == AppTheme.Dark;
            Desktop.WindowChrome.Apply(native, isDark);
        }
    }
#endif
}
