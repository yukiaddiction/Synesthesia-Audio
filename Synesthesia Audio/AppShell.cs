using CommunityToolkit.Maui.Markup;
using CommunityToolkit.Maui.Views;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views;

namespace Synesthesia_Audio;

/// <summary>
/// Hosts top-level routes and the process-wide MediaElement. Navigation chrome is owned by GlassSidebar
/// (desktop) and GlassBottomNav (phone) inside GlassScaffold so both platforms share one navigation model.
/// </summary>
public class AppShell : Shell
{
    private readonly VerticalStackLayout _mediaHost = new();
    private readonly ILogger<AppShell> _logger;
    private MediaElement? _mediaElement;

    public AppShell(AudioService audioService, MainViewModel mainViewModel, ILogger<AppShell> logger)
    {
        _logger = logger;
        FlyoutBehavior = FlyoutBehavior.Disabled;

        this.AppThemeBinding(Shell.ForegroundColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
        this.AppThemeBinding(Shell.TitleColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
        this.AppThemeBinding(Shell.UnselectedColorProperty, AppColors.TextTertiaryLight, AppColors.TextTertiaryDark);
        this.AppThemeBinding(Shell.BackgroundColorProperty, AppColors.BackgroundLight, AppColors.BackgroundDark);

        Items.Add(new ShellContent
        {
            Title = "Library",
            Route = "Library",
            ContentTemplate = new DataTemplate(() => IPlatformApplication.Current!.Services.GetRequiredService<MainPage>())
        });

        Items.Add(new ShellContent
        {
            Title = "Playlists",
            Route = "Playlists",
            ContentTemplate = new DataTemplate(() => IPlatformApplication.Current!.Services.GetRequiredService<PlaylistsPage>())
        });

        Items.Add(new ShellContent
        {
            Title = "Settings",
            Route = "Settings",
            ContentTemplate = new DataTemplate(() => IPlatformApplication.Current!.Services.GetRequiredService<SettingsPage>())
        });

        Routing.RegisterRoute(nameof(AlbumPage), typeof(AlbumPage));
        Routing.RegisterRoute(nameof(ExtrasViewerPage), typeof(ExtrasViewerPage));
        Routing.RegisterRoute(nameof(SubtitleViewerPage), typeof(SubtitleViewerPage));
        Routing.RegisterRoute(nameof(LogViewerPage), typeof(LogViewerPage));

        // Kept as the invisible MediaElement host so the platform handler stays attached across route switches.
        FlyoutContent = _mediaHost;
        _logger.LogDebug("AppShell initialized with unified 3-destination routing");
    }

    public void SetMediaElement(MediaElement? mediaElement)
    {
        if (mediaElement is null) return;

        if (_mediaElement != null)
            _mediaHost.Children.Remove(_mediaElement);

        _mediaElement = mediaElement;
        _mediaHost.Children.Insert(0, _mediaElement);
    }
}
