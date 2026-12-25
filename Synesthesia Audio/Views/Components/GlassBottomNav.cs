using System;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Styles;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Compact phone bottom navigation bar mirroring the desktop sidebar's 3 equal top-level destinations
/// (Library, Playlists, Settings). Hidden on desktop and on pushed detail pages.
/// </summary>
public sealed class GlassBottomNav : Border
{
    private readonly NavTab _library;
    private readonly NavTab _playlists;
    private readonly NavTab _settings;
    private readonly ILogger _logger;
    private Shell? _shell;
    private bool _hooked;

    public GlassBottomNav(ILogger? logger = null)
    {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        VerticalOptions = LayoutOptions.End;
        Margin = new Thickness(12, 0, 12, 10);
        Padding = new Thickness(6, 4);
        HeightRequest = AppLayout.BottomNavHeight;
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassBarRadius };

        _library = CreateTab("\u25C8", "Library", "//Library");
        _playlists = CreateTab("\u2630", "Playlists", "//Playlists");
        _settings = CreateTab("\u2699", "Settings", "//Settings");

        Content = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star, Star),
            ColumnSpacing = 4,
            Children =
            {
                _library.Container.Column(0),
                _playlists.Container.Column(1),
                _settings.Container.Column(2)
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
        _hooked = true;
        Refresh();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (!_hooked) return;
        if (_shell != null)
            _shell.Navigated -= OnNavigated;
        _hooked = false;
    }

    private void OnNavigated(object? sender, ShellNavigatedEventArgs e) => Refresh();

    public void Refresh()
    {
        var location = Shell.Current?.CurrentState?.Location?.OriginalString ?? string.Empty;
        var onSettings = location.Contains("Settings", StringComparison.OrdinalIgnoreCase);
        var onPlaylists = location.Contains("Playlists", StringComparison.OrdinalIgnoreCase);
        var onLibrary = !onSettings && !onPlaylists;

        ApplyTabState(_library, onLibrary);
        ApplyTabState(_playlists, onPlaylists);
        ApplyTabState(_settings, onSettings);
    }

    private NavTab CreateTab(string glyph, string title, string route)
    {
        var icon = new Label
        {
            Text = glyph,
            FontSize = 15,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        var label = new Label
        {
            Text = title,
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };

        var container = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 0,
            Padding = new Thickness(4, 4),
            Content = new VerticalStackLayout
            {
                Spacing = 1,
                VerticalOptions = LayoutOptions.Center,
                Children = { icon, label }
            }
        };

        SemanticProperties.SetDescription(container, title);
        SemanticProperties.SetHint(container, $"Navigates to {title}");

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            try
            {
                if (Shell.Current is { } shell)
                    await shell.GoToAsync(route);
                Refresh();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Bottom navigation to {Route} failed", route);
            }
        };
        container.GestureRecognizers.Add(tap);

        return new NavTab(container, icon, label);
    }

    private static void ApplyTabState(NavTab tab, bool isActive)
    {
        tab.Container.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            isActive ? AppColors.GlassTintLight : Colors.Transparent,
            isActive ? AppColors.GlassTintDark : Colors.Transparent);

        tab.Icon.AppThemeBinding(
            Label.TextColorProperty,
            isActive ? AppColors.PrimaryLight : AppColors.TextSecondaryLight,
            isActive ? AppColors.PrimaryDark : AppColors.TextSecondaryDark);

        tab.Label.AppThemeBinding(
            Label.TextColorProperty,
            isActive ? AppColors.ActiveTextLight : AppColors.TextSecondaryLight,
            isActive ? AppColors.ActiveTextDark : AppColors.TextSecondaryDark);
    }

    private sealed record NavTab(Border Container, Label Icon, Label Label);
}
