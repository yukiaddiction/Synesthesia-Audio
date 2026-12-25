using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Desktop navigation rail housing only top-level destinations (Library, Playlists, Settings), the persistent
/// global Privacy Shield pod (Discreet Mode + R-18 Lock), and the active storage source pill.
/// Shelf-specific filters (All Age / All / R-18) live in the Library's own Filter Deck.
/// </summary>
public sealed class GlassSidebar : Border
{
    private readonly GlassNavItem _library;
    private readonly GlassNavItem _playlists;
    private readonly GlassNavItem _settings;
    private readonly Button _discreetButton;
    private readonly Button _r18LockButton;
    private readonly Label _storageLabel;

    private readonly DiscreetModeService? _discreetMode;
    private readonly SettingsService? _settingsService;
    private readonly ILogger _logger;
    private Shell? _shell;
    private bool _hooked;

    public GlassSidebar(ILogger? logger = null)
    {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        var services = IPlatformApplication.Current?.Services;
        _discreetMode = services?.GetService<DiscreetModeService>();
        _settingsService = services?.GetService<SettingsService>();

        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius };
        Margin = new Thickness(12, 12, 0, 12);
        Padding = new Thickness(10);

        _library = new GlassNavItem("\u25C8  Library", (_, _) => NavigateAsync("//Library"));
        _playlists = new GlassNavItem("\u2630  Playlists", (_, _) => NavigateAsync("//Playlists"));
        _settings = new GlassNavItem("\u2699  Settings", (_, _) => NavigateAsync("//Settings"));

        var brand = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = AppLayout.SpacingLarge,
            Padding = new Thickness(8, 8, 8, 10),
            Children =
            {
                GlassTheme.BrandMark("\u266B").Column(0),

                new VerticalStackLayout
                {
                    Spacing = 0,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { Text = "Synesthesia Audio", FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold }
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                        new Label { Text = "ASMR \u00B7 Voice drama", FontSize = AppFontSizes.Caption }
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }.Column(1)
            }
        };

        var nav = new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                GlassTheme.SectionLabel("DESTINATIONS"),
                _library,
                _playlists,
                _settings
            }
        };

        _discreetButton = GlassTheme.PillButton("\uD83D\uDC41  Discreet OFF", AppFontSizes.Caption, height: 34);
        _discreetButton.HorizontalOptions = LayoutOptions.Fill;
        _discreetButton.Clicked += (_, _) => _discreetMode?.ToggleDiscreetMode();
        SemanticProperties.SetDescription(_discreetButton, "Toggle Discreet Mode");

        _r18LockButton = GlassTheme.PillButton("\uD83D\uDD13  R-18 Lock", AppFontSizes.Caption, height: 34);
        _r18LockButton.HorizontalOptions = LayoutOptions.Fill;
        _r18LockButton.Clicked += OnR18LockClicked;
        SemanticProperties.SetDescription(_r18LockButton, "Lock or unlock R-18 shelf");

        var privacyPod = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
            Padding = new Thickness(10),
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Label
                    {
                        Text = "PRIVACY SHIELD",
                        FontSize = AppFontSizes.Overline,
                        FontAttributes = AppFonts.Bold,
                        CharacterSpacing = 1.4
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
                    _discreetButton,
                    _r18LockButton
                }
            }
        }.GlassRecessed();

        _storageLabel = new Label
        {
            FontSize = AppFontSizes.Caption,
            LineBreakMode = LineBreakMode.TailTruncation,
            VerticalOptions = LayoutOptions.Center
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var storagePill = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(10, 8),
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Auto, Star, Auto),
                ColumnSpacing = 6,
                Children =
                {
                    new Label { Text = "\u25CF", FontSize = 10, VerticalOptions = LayoutOptions.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                        .Column(0),
                    _storageLabel.Column(1),
                    new Label { Text = "\u203A", FontSize = AppFontSizes.BodyBold, VerticalOptions = LayoutOptions.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                        .Column(2)
                }
            }
        }.GlassSoft();

        var storageTap = new TapGestureRecognizer();
        storageTap.Tapped += (_, _) => NavigateAsync("//Settings");
        storagePill.GestureRecognizers.Add(storageTap);
        ToolTipProperties.SetText(storagePill, "Open Library & Storage settings");
        SemanticProperties.SetDescription(storagePill, "Library storage source");

        var footer = new VerticalStackLayout
        {
            Spacing = 8,
            Margin = new Thickness(2, 8, 2, 2),
            Children =
            {
                privacyPod,
                storagePill,
                new Label
                {
                    Text = $"Version {AppInfo.Current.VersionString}",
                    FontSize = AppFontSizes.Overline,
                    HorizontalTextAlignment = TextAlignment.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark)
            }
        };

        Content = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto, Star, Auto),
            Children =
            {
                brand.Row(0),
                GlassTheme.HairlineHorizontal(new Thickness(8, 0, 8, 6)).Row(1),
                nav.Row(2),
                footer.Row(3)
            }
        };

        this.Glass(strong: true, elevated: true);

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        if (_hooked) return;

        _shell = Shell.Current;
        if (_shell != null)
            _shell.Navigated += OnNavigated;
        if (_discreetMode != null)
            _discreetMode.PropertyChanged += OnDiscreetPropertyChanged;

        _hooked = true;
        Refresh();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (!_hooked) return;

        if (_shell != null)
            _shell.Navigated -= OnNavigated;
        if (_discreetMode != null)
            _discreetMode.PropertyChanged -= OnDiscreetPropertyChanged;

        _hooked = false;
    }

    private void OnNavigated(object? sender, ShellNavigatedEventArgs e) => Refresh();

    private void OnDiscreetPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        MainThread.BeginInvokeOnMainThread(RefreshPrivacyControls);

    private async void OnR18LockClicked(object? sender, EventArgs e)
    {
        if (_discreetMode == null) return;

        if (!_discreetMode.IsR18LockEnabled)
        {
            NavigateAsync("//Settings");
            return;
        }

        if (_discreetMode.IsR18Unlocked)
            _discreetMode.LockR18();
        else
            await _discreetMode.EnsureR18UnlockedAsync("Verify your identity to unlock the R-18 shelf");

        RefreshPrivacyControls();
    }

    public void Refresh()
    {
        var location = Shell.Current?.CurrentState?.Location?.OriginalString ?? string.Empty;
        var onSettings = location.Contains("Settings", StringComparison.OrdinalIgnoreCase)
                      || location.Contains("LogViewer", StringComparison.OrdinalIgnoreCase);
        var onPlaylists = location.Contains("Playlists", StringComparison.OrdinalIgnoreCase);
        var onLibrary = !onSettings && !onPlaylists;

        _library.SetActive(onLibrary);
        _playlists.SetActive(onPlaylists);
        _settings.SetActive(onSettings);

        RefreshPrivacyControls();
        RefreshStoragePill();
    }

    private void RefreshPrivacyControls()
    {
        if (_discreetMode == null) return;

        var on = _discreetMode.IsDiscreetModeEnabled;
        var scopeShort = string.Equals(_discreetMode.DiscreetModeScope, DiscreetScopes.AllWorks, StringComparison.OrdinalIgnoreCase)
            ? "All"
            : "R-18";

        _discreetButton.Text = on ? $"\uD83D\uDEE1 Discreet ON \u00B7 {scopeShort}" : "\uD83D\uDC41 Discreet OFF";
        _discreetButton.GlassPill(accent: on);
        ToolTipProperties.SetText(_discreetButton, _discreetMode.QuickToggleTooltip);

        if (!_discreetMode.IsR18LockEnabled)
        {
            _r18LockButton.Text = "\uD83D\uDD13 R-18 Lock Off";
            _r18LockButton.Opacity = 0.72;
            ToolTipProperties.SetText(_r18LockButton, "Configure R-18 shelf lock in Settings");
        }
        else if (_discreetMode.IsR18LockedNow)
        {
            _r18LockButton.Text = "\uD83D\uDD12 R-18 Locked";
            _r18LockButton.Opacity = 1.0;
            ToolTipProperties.SetText(_r18LockButton, "Tap to authenticate and unlock R-18 works");
        }
        else
        {
            _r18LockButton.Text = "\uD83D\uDD13 R-18 Unlocked \u00B7 Lock";
            _r18LockButton.Opacity = 1.0;
            ToolTipProperties.SetText(_r18LockButton, "Tap to lock R-18 works immediately");
        }
    }

    private void RefreshStoragePill()
    {
        if (_settingsService == null)
        {
            _storageLabel.Text = "Storage";
            return;
        }

        var settings = _settingsService.CurrentSettings;
        var isCloud = StorageTypes.IsWebDav(settings.StorageType);
        var hasPath = !string.IsNullOrWhiteSpace(settings.BaseAudioFolderPath);
        _storageLabel.Text = isCloud
            ? (hasPath ? "WebDAV Cloud" : "WebDAV \u00B7 Not set")
            : (hasPath ? "Local Folder" : "Local \u00B7 Not set");
    }

    private async void NavigateAsync(string route)
    {
        try
        {
            if (Shell.Current is { } shell)
                await shell.GoToAsync(route);
            Refresh();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sidebar navigation failed");
        }
    }
}
