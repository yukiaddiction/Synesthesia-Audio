using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Unified page frame that reflows one composition across desktop and phone:
/// - Wide (>=1000px): persistent left GlassSidebar (Destinations + Privacy Shield + Storage).
/// - Compact (<1000px): compact Privacy Shield quick controls in the top glass bar + GlassBottomNav on top-level pages.
/// Host pages hide Shell's nav bar since this scaffold draws the app bar.
/// </summary>
public sealed class GlassScaffold : Grid
{
    private readonly ColumnDefinition _sidebarColumn;
    private readonly GlassSidebar _sidebar;
    private readonly GlassBottomNav? _bottomNav;
    private readonly bool _showSidebar;
    private readonly bool _showBottomNav;
    private readonly bool _showGlobalPrivacy;
    private readonly HorizontalStackLayout _compactPrivacyHost;
    private readonly Button? _compactDiscreetBtn;
    private readonly Button? _compactLockBtn;
    private readonly Grid _bodyHost;
    private readonly Grid _overlayHost;
    private readonly HorizontalStackLayout _actionBar;

    private readonly DiscreetModeService? _discreetMode;
    private readonly ILogger _logger;
    private bool _isWide;
    private bool _modeInitialized;
    private bool _privacyHooked;

    public event EventHandler<bool>? LayoutModeChanged;

    public GlassScaffold(
        string title,
        string? subtitle = null,
        bool back = false,
        bool menu = true,
        ILogger? logger = null,
        bool showSidebar = true,
        bool showBottomNav = false,
        bool showGlobalPrivacy = true)
    {
        _showSidebar = showSidebar;
        _showBottomNav = showBottomNav;
        _showGlobalPrivacy = showGlobalPrivacy && !(!showSidebar && !showBottomNav);
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        _discreetMode = IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();

        RowDefinitions = Rows.Define(Star);
        ColumnDefinitions = Columns.Define(Star);
        BackgroundColor = Colors.Transparent;

        TitleLabel = new Label
        {
            Text = title,
            FontSize = AppFontSizes.SectionTitle,
            FontAttributes = AppFonts.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            VerticalOptions = LayoutOptions.Center
        }
        .Invoke(l => SemanticProperties.SetHeadingLevel(l, SemanticHeadingLevel.Level1))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        SubtitleLabel = new Label
        {
            Text = subtitle ?? string.Empty,
            FontSize = AppFontSizes.Caption,
            IsVisible = !string.IsNullOrEmpty(subtitle),
            LineBreakMode = LineBreakMode.TailTruncation
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        _actionBar = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center
        };

        _compactPrivacyHost = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            IsVisible = false
        };

        if (_showGlobalPrivacy && _discreetMode != null)
        {
            _compactDiscreetBtn = GlassTheme.IconButton("\uD83D\uDC41", AppFontSizes.ButtonLarge, 34);
            _compactDiscreetBtn.AutomationId = "GlobalDiscreetButton";
            _compactDiscreetBtn.Clicked += (_, _) => _discreetMode.ToggleDiscreetMode();
            SemanticProperties.SetDescription(_compactDiscreetBtn, "Toggle Discreet Mode");

            _compactLockBtn = GlassTheme.IconButton("\uD83D\uDD12", AppFontSizes.ButtonLarge, 34);
            _compactLockBtn.AutomationId = "GlobalLockR18Button";
            _compactLockBtn.Clicked += async (_, _) =>
            {
                if (_discreetMode.IsR18Unlocked)
                    _discreetMode.LockR18();
                else if (_discreetMode.IsR18LockedNow)
                    await _discreetMode.EnsureR18UnlockedAsync("Verify your identity to unlock R-18 works");
                RefreshCompactPrivacy();
            };
            SemanticProperties.SetDescription(_compactLockBtn, "Lock or unlock R-18 shelf");

            _compactPrivacyHost.Children.Add(_compactDiscreetBtn);
            _compactPrivacyHost.Children.Add(_compactLockBtn);
        }

        Backdrop = new GlassBackdrop();
        Backdrop.AppThemeBinding(GlassBackdrop.IsDarkProperty, false, true);

        _bodyHost = new Grid();
        _overlayHost = new Grid { InputTransparent = true, CascadeInputTransparent = false };

        var main = new Grid { RowDefinitions = Rows.Define(Auto, Star) };
        var appBar = BuildBar(back);

        main.Children.Add(appBar);
        appBar.Row(0);
        main.Children.Add(_bodyHost);
        _bodyHost.Row(1);
        main.Children.Add(_overlayHost);
        _overlayHost.Row(1);

        if (_showBottomNav)
        {
            _bottomNav = new GlassBottomNav(_logger) { IsVisible = false };
            _overlayHost.Children.Add(_bottomNav);
        }

        _sidebar = new GlassSidebar(logger: _logger) { IsVisible = false };
        _sidebarColumn = new ColumnDefinition(new GridLength(0));

        var shell = new Grid
        {
            ColumnDefinitions = { _sidebarColumn, new ColumnDefinition(GridLength.Star) }
        };
        shell.Children.Add(_sidebar);
        _sidebar.Column(0);
        shell.Children.Add(main);
        main.Column(1);

        Children.Add(Backdrop);
        Children.Add(shell);

        SizeChanged += OnSizeChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public Label TitleLabel { get; }

    public Label SubtitleLabel { get; }

    public GlassBackdrop Backdrop { get; }

    public GlassSidebar Sidebar => _sidebar;

    public bool IsWide => _isWide;

    public bool IsShowingBottomNav => !_isWide && _showBottomNav;

    public IList<IView> Actions => _actionBar.Children;

    public void SetBody(View body)
    {
        _bodyHost.Children.Clear();
        _bodyHost.Children.Add(body);
    }

    public void AddOverlay(View overlay)
    {
        // Keep bottom nav on top of overlays except full-screen lightboxes added later.
        if (_bottomNav != null && _overlayHost.Children.Contains(_bottomNav))
        {
            var idx = _overlayHost.Children.IndexOf(_bottomNav);
            _overlayHost.Children.Insert(idx, overlay);
            return;
        }
        _overlayHost.Children.Add(overlay);
    }

    /// <summary>Adds a full-screen overlay (lightbox / PDF fullscreen) above everything including bottom nav.</summary>
    public void AddTopOverlay(View overlay) => _overlayHost.Children.Add(overlay);

    private void OnLoaded(object? sender, EventArgs e)
    {
        if (!_privacyHooked && _discreetMode != null)
        {
            _discreetMode.PropertyChanged += OnDiscreetChanged;
            _privacyHooked = true;
        }
        RefreshCompactPrivacy();
        _bottomNav?.Refresh();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (_privacyHooked && _discreetMode != null)
        {
            _discreetMode.PropertyChanged -= OnDiscreetChanged;
            _privacyHooked = false;
        }
    }

    private void OnDiscreetChanged(object? sender, PropertyChangedEventArgs e) =>
        MainThread.BeginInvokeOnMainThread(RefreshCompactPrivacy);

    private void RefreshCompactPrivacy()
    {
        if (_discreetMode == null || _compactDiscreetBtn == null || _compactLockBtn == null)
            return;

        _compactDiscreetBtn.Text = _discreetMode.QuickToggleIcon;
        _compactDiscreetBtn.GlassPill(accent: _discreetMode.IsDiscreetModeEnabled);
        ToolTipProperties.SetText(_compactDiscreetBtn, _discreetMode.QuickToggleTooltip);

        _compactLockBtn.IsVisible = _discreetMode.IsR18LockEnabled;
        _compactLockBtn.Text = _discreetMode.IsR18LockedNow ? "\uD83D\uDD12" : "\uD83D\uDD13";
        ToolTipProperties.SetText(_compactLockBtn, _discreetMode.IsR18LockedNow
            ? "R-18 shelf locked — tap to unlock"
            : "R-18 shelf unlocked — tap to lock now");
    }

    private void OnSizeChanged(object? sender, EventArgs e) => ApplyWidth(Width);

    private void ApplyWidth(double width)
    {
        if (width <= 0)
            return;

        var wide = AppBreakpoints.IsWide(width);
        if (_modeInitialized && wide == _isWide)
            return;

        _isWide = wide;
        _modeInitialized = true;

        var displaySidebar = wide && _showSidebar;
        _sidebarColumn.Width = new GridLength(displaySidebar ? AppBreakpoints.SidebarWidth : 0);
        _sidebar.IsVisible = displaySidebar;
        _compactPrivacyHost.IsVisible = !displaySidebar && _showGlobalPrivacy && _discreetMode != null;

        if (_bottomNav != null)
            _bottomNav.IsVisible = !wide && _showBottomNav;

        LayoutModeChanged?.Invoke(this, wide);
    }

    private Border BuildBar(bool back)
    {
        var titleStack = new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children = { TitleLabel, SubtitleLabel }
        };

        var trailingCluster = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            Children = { _compactPrivacyHost, _actionBar }
        };

        var barGrid = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star, Auto),
            ColumnSpacing = AppLayout.SpacingMedium
        };

        if (back)
            barGrid.Children.Add(CreateBackButton().Column(0));

        barGrid.Children.Add(titleStack.Column(1));
        barGrid.Children.Add(trailingCluster.Column(2));

        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassBarRadius },
            Margin = AppLayout.GlassBarMargin,
            Padding = AppLayout.GlassBarPadding,
            Content = barGrid
        }.Glass(strong: true, elevated: true);
    }

    private Button CreateBackButton()
    {
        var button = GlassTheme.IconButton("\u2190");
        button.AutomationId = "GlassBackButton";
        ToolTipProperties.SetText(button, "Back");
        SemanticProperties.SetDescription(button, "Back");
        button.Clicked += async (_, _) => await GoBackAsync(_logger);
        return button;
    }

    private static async Task GoBackAsync(ILogger logger)
    {
        try
        {
            var navigation = Shell.Current?.Navigation;
            if (navigation == null) return;

            if (navigation.ModalStack.Count > 0)
            {
                await navigation.PopModalAsync();
                return;
            }

            if (navigation.NavigationStack.Count > 1)
            {
                await navigation.PopAsync();
                return;
            }

            if (Shell.Current is { } shell)
                await shell.GoToAsync("//Library");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Glass back navigation failed");
        }
    }
}
