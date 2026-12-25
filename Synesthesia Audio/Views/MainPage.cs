using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

public class MainPage : ContentPage
{
    private readonly CollectionView _collectionView;
    private readonly MainViewModel _viewModel;
    private readonly AudioService _audioService;
    private readonly Label _subtitleLabel;
    private readonly GlassSegmentedControl _ageSegment;
    private readonly AlbumPreviewPane _previewPane;
    private readonly GlassScaffold _scaffold;
    private bool _notificationPermissionChecked;
    private bool _initialized;

    private readonly ILogger<MainPage> _logger;

    public MainPage(MainViewModel viewModel, AudioService audioService, ILogger<MainPage> logger)
    {
        _logger = logger;
        _viewModel = viewModel;
        _audioService = audioService;

        BindingContext = viewModel;
        var continueStrip = BuildContinueListeningStrip(viewModel);

        _collectionView = new CollectionView
        {
            EmptyView = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingLarge,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Center,
                Padding = new Thickness(24),
                Children =
                {
                    new Label
                    {
                        Text = "No works match these filters",
                        FontSize = AppFontSizes.GroupTitle,
                        FontAttributes = AppFonts.Bold,
                        HorizontalTextAlignment = TextAlignment.Center
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                    new Label
                    {
                        Text = "Try switching the Age Scope or clearing Source, Status, or Search filters.",
                        FontSize = AppFontSizes.Body,
                        HorizontalTextAlignment = TextAlignment.Center
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }
            },
            ItemSizingStrategy = ItemSizingStrategy.MeasureFirstItem,
            ItemsLayout = new GridItemsLayout(2, ItemsLayoutOrientation.Vertical),
            ItemTemplate = new DataTemplate(() => new AlbumCardView(viewModel, () => _scaffold?.IsWide ?? false, audioService))
        };

        this.Bind(ContentPage.TitleProperty, nameof(MainViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        _scaffold = new GlassScaffold("Voice Works", showBottomNav: true);
        _subtitleLabel = _scaffold.SubtitleLabel;
        _scaffold.TitleLabel.Bind(Label.TextProperty, nameof(MainViewModel.Title));

        // Shelf-specific action only; global Discreet & R-18 Lock live in the persistent Shell/Sidebar.
        var rescanButton = GlassTheme.PillButton("\u27F3 Rescan", AppFontSizes.Caption, height: 34)
            .Bind(Button.CommandProperty, nameof(MainViewModel.ScanLibraryCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
            .Bind(VisualElement.IsEnabledProperty, nameof(MainViewModel.IsScanning), converter: InvertedBoolConverter.Instance)
            .Invoke(b =>
            {
                b.Padding = new Thickness(12, 0);
                b.AutomationId = "RescanButton";
                ToolTipProperties.SetText(b, "Rescan shelf");
                SemanticProperties.SetDescription(b, "Rescan shelf");
            });
        _scaffold.Actions.Add(rescanButton);

        // Inline scan progress banner docked below the app bar (never overlaps the player dock).
        var scanBanner = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Margin = new Thickness(16, 2, 16, 6),
            Padding = new Thickness(14, 10),
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Star, Auto),
                ColumnSpacing = AppLayout.SpacingLarge,
                Children =
                {
                    new VerticalStackLayout
                    {
                        Spacing = AppLayout.SpacingSmall,
                        VerticalOptions = LayoutOptions.Center,
                        Children =
                        {
                            new Label { FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.TailTruncation }
                                .Bind(Label.TextProperty, nameof(MainViewModel.ScanProgressText))
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                            new ProgressBar { HeightRequest = AppLayout.ProgressBarHeight }
                                .Bind(ProgressBar.ProgressProperty, nameof(MainViewModel.ScanProgress))
                                .AppThemeBinding(ProgressBar.ProgressColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                        }
                    }.Column(0),
                    GlassTheme.PillButton("Cancel", AppFontSizes.Caption, height: 30)
                        .Bind(Button.CommandProperty, nameof(MainViewModel.CancelScanCommand))
                        .Invoke(b => SemanticProperties.SetDescription(b, "Cancel library scan"))
                        .Invoke(b => b.VerticalOptions = LayoutOptions.Center)
                        .Column(1)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.IsScanStatusVisible))
        .Glass(strong: true, elevated: true);

        // Unified Shelf Filter Deck: Age Scope + Search + Source + Status + Sort + Clear grouped together.
        _ageSegment = new GlassSegmentedControl(
            28,
            (MainViewModel.FilterAllAge, "All Age", () => _ = SelectShelfFilterAsync(MainViewModel.FilterAllAge)),
            (MainViewModel.FilterAll, "All", () => _ = SelectShelfFilterAsync(MainViewModel.FilterAll)),
            (MainViewModel.FilterR18, "R-18", () => _ = SelectShelfFilterAsync(MainViewModel.FilterR18)));

        var searchBar = new SearchBar
        {
            Placeholder = "Search works, cast, circles, RJ\u2026",
            BackgroundColor = Colors.Transparent,
            HeightRequest = 38
        }
        .Bind(SearchBar.TextProperty, nameof(MainViewModel.SearchText))
        .AppThemeBinding(SearchBar.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
        .AppThemeBinding(SearchBar.PlaceholderColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        SemanticProperties.SetDescription(searchBar, "Search the shelf");
        SemanticProperties.SetHint(searchBar, "Filters works by title, cast, circle, RJ code or genre");
        SearchHost = searchBar;

        var searchWell = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(4, 0),
            MinimumWidthRequest = 180,
            HorizontalOptions = LayoutOptions.Fill,
            Content = searchBar
        }.GlassRecessed();

        var facetRow = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                GlassTheme.PillButton("Source: All", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.SourceFilterLabel))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ShowSourceFilterOptionsCommand))
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 6, 4)),

                GlassTheme.PillButton("Status: All", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.StatusFilterLabel))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ShowStatusFilterOptionsCommand))
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 6, 4)),

                GlassTheme.PillButton("Sort: Title A-Z", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.SortButtonLabel))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ShowSortOptionsCommand))
                    .Invoke(b =>
                    {
                        b.Padding = new Thickness(12, 0);
                        b.AutomationId = "SortButton";
                    })
                    .Margin(new Thickness(0, 0, 6, 4)),

                GlassTheme.PillButton("Clear", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.ClearFiltersButtonText))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ClearSecondaryFiltersCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasActiveSecondaryFilters))
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 0, 4))
            }
        };

        var deckTopRow = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            JustifyContent = FlexJustify.SpaceBetween,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                _ageSegment.Margin(new Thickness(0, 0, 8, 6)),
                searchWell.Invoke(s => FlexLayout.SetGrow(s, 1f)).Margin(new Thickness(0, 0, 0, 6))
            }
        };

        var filterDeck = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassBarRadius },
            Margin = new Thickness(16, 2, 16, 8),
            Padding = new Thickness(12, 10, 12, 6),
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    deckTopRow,
                    GlassTheme.HairlineHorizontal(new Thickness(0, 2, 0, 6)),
                    facetRow
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
        .Glass();

        var emptyState = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 420,
            Margin = new Thickness(24),
            Padding = new Thickness(28, 32),
            Content = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingMedium,
                Children =
                {
                    new Label
                    {
                        Text = "\uD83C\uDFA7",
                        FontSize = AppFontSizes.CoverPlaceholderIcon,
                        HorizontalTextAlignment = TextAlignment.Center
                    }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),

                    new Label
                    {
                        Text = "Your listening room is empty",
                        FontSize = AppFontSizes.SectionTitle,
                        FontAttributes = AppFonts.Bold,
                        HorizontalTextAlignment = TextAlignment.Center
                    }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                    new Label
                    {
                        Text = "Point the app at a local or WebDAV folder of voice works and the shelf fills itself. Covers, cast, circles and scenes come from DLsite, Booth, sidecars, or the folders themselves.",
                        FontSize = AppFontSizes.Body,
                        HorizontalTextAlignment = TextAlignment.Center,
                        Margin = new Thickness(0, 2, 0, 14)
                    }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

                    GlassTheme.PillButton("Set up your shelf", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                        .Bind(Button.CommandProperty, nameof(MainViewModel.GoToSettingsCommand))
                        .Invoke(b => b.HorizontalOptions = LayoutOptions.Center)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected), converter: InvertedBoolConverter.Instance)
        .Glass(strong: true, elevated: true);

        _previewPane = new AlbumPreviewPane { IsVisible = false };

        var contentGrid = new Grid
        {
            Padding = new Thickness(12, 0, 12, 0),
            ColumnDefinitions = Columns.Define(Star, new GridLength(0)),
            ColumnSpacing = 0,
            Children =
            {
                _collectionView
                    .Bind(CollectionView.ItemsSourceProperty, nameof(MainViewModel.Albums))
                    .Bind(CollectionView.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
                    .Column(0),

                emptyState.Column(0),
                _previewPane.Column(1)
            }
        };

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto, Auto, Star),
            Children =
            {
                scanBanner.Row(0),
                filterDeck.Row(1),
                continueStrip.Row(2),
                contentGrid.Row(3)
            }
        };

        var cacheService = IPlatformApplication.Current!.Services!.GetRequiredService<LibraryCacheService>();
        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService, aboveBottomNav: true) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        _scaffold.LayoutModeChanged += (_, wide) =>
        {
            contentGrid.ColumnDefinitions[1].Width = wide
                ? new GridLength(AppBreakpoints.PreviewPaneWidth)
                : new GridLength(0);
            contentGrid.ColumnSpacing = wide ? AppLayout.SpacingSection : 0;

            _previewPane.IsVisible = wide;
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;

            UpdateBottomReserves();
            if (wide) SelectFirstIfNone();
        };

        _scaffold.SetBody(body);
        _scaffold.AddOverlay(compactPlayerHost);
        _scaffold.AddOverlay(dockHost);

        Content = _scaffold;

        SyncAgeSegment();
        UpdateSubtitle();
        UpdateBottomReserves();
    }

    private async Task SelectShelfFilterAsync(string filter)
    {
        await _viewModel.TrySelectFilterAsync(filter);
        SyncAgeSegment();
    }

    private void SyncAgeSegment()
    {
        var locked = _viewModel.DiscreetMode.IsR18LockedNow;
        _ageSegment.UpdateLabel(MainViewModel.FilterAll, locked ? "All \uD83D\uDD12" : "All");
        _ageSegment.UpdateLabel(MainViewModel.FilterR18, locked ? "R-18 \uD83D\uDD12" : "R-18");
        _ageSegment.SetActive(_viewModel.SelectedFilter);
    }

    private void UpdateBottomReserves()
    {
        var hasPlayer = _audioService.CurrentTrack != null;
        double bottom = _scaffold.IsWide
            ? (hasPlayer ? AppLayout.PlayerReserveDesktop : 16)
            : (hasPlayer ? AppLayout.PlayerReserveCompactWithNav : AppLayout.BottomNavReserve);

        _collectionView.Margin = new Thickness(0, 0, 0, bottom);
        _previewPane.Margin = new Thickness(0, 0, 0, bottom);
    }

    private static View BuildContinueListeningStrip(MainViewModel viewModel)
    {
        var itemsStack = new HorizontalStackLayout
        {
            Spacing = 12,
            Padding = new Thickness(0, 0, 4, 0)
        };
        BindableLayout.SetItemTemplate(itemsStack, new DataTemplate(() =>
        {
            var cover = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                StrokeThickness = 0,
                WidthRequest = 62,
                HeightRequest = 62,
                Padding = 0,
                BackgroundColor = AppColors.CoverPlaceholder,
                Content = new Grid
                {
                    Children =
                    {
                        new Image { Aspect = Aspect.AspectFill }
                            .Bind(Image.SourceProperty, nameof(ContinueListeningItem.CoverImagePath), converter: CoverThumbnailConverter.Small),
                        CoverImageView.CreatePrivacyShield(nameof(ContinueListeningItem.IsNsfw), compact: true)
                    }
                }
            };

            var title = new Label { FontSize = AppFontSizes.BodyBold, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                .Bind(Label.TextProperty, nameof(ContinueListeningItem.Title))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

            var subtitle = new Label { FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                .Bind(Label.TextProperty, nameof(ContinueListeningItem.SubtitleText))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

            var bar = new ProgressBar { HeightRequest = 4 }
                .Bind(ProgressBar.ProgressProperty, nameof(ContinueListeningItem.ProgressRatio))
                .AppThemeBinding(ProgressBar.ProgressColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

            var playCue = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = 14 },
                StrokeThickness = 0,
                WidthRequest = 28,
                HeightRequest = 28,
                VerticalOptions = LayoutOptions.Center,
                Content = new Label
                {
                    Text = "\u25B6",
                    FontSize = 11,
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                }.AppThemeBinding(Label.TextColorProperty, Colors.White, AppColors.TextPrimaryLight)
            }.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

            var card = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
                WidthRequest = 276,
                Padding = new Thickness(10),
                Content = new Grid
                {
                    ColumnDefinitions = Columns.Define(Auto, Star, Auto),
                    ColumnSpacing = 10,
                    Children =
                    {
                        cover.Column(0),
                        new VerticalStackLayout
                        {
                            Spacing = 4,
                            VerticalOptions = LayoutOptions.Center,
                            Children = { title, subtitle, bar }
                        }.Column(1),
                        playCue.Column(2)
                    }
                }
            }.Glass();

            var tap = new TapGestureRecognizer();
            tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(MainViewModel.ResumeWorkCommand), source: viewModel));
            tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
            card.GestureRecognizers.Add(tap);
            return card;
        }));
        itemsStack.SetBinding(BindableLayout.ItemsSourceProperty, nameof(MainViewModel.ContinueListening));

        var scroller = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            HeightRequest = 86,
            Content = itemsStack
        };

        return new VerticalStackLayout
        {
            Spacing = 6,
            Margin = new Thickness(16, 0, 16, 8),
            Children =
            {
                GlassTheme.SectionLabel("CONTINUE LISTENING"),
                scroller
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasContinueListening));
    }

    public SearchBar? SearchHost { get; }

    private void SelectFirstIfNone()
    {
        if (_viewModel.SelectedWork == null && _viewModel.Albums.Count > 0)
            _viewModel.SelectedWork = _viewModel.Albums[0];
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Albums) or nameof(MainViewModel.SelectedFilter) or nameof(MainViewModel.SortOption))
        {
            UpdateSubtitle();
            SyncAgeSegment();
            if (_scaffold.IsWide)
                SelectFirstIfNone();
        }
    }

    private void OnDiscreetPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DiscreetModeService.IsR18LockedNow) or nameof(DiscreetModeService.IsR18LockEnabled) or nameof(DiscreetModeService.IsR18Unlocked))
            MainThread.BeginInvokeOnMainThread(SyncAgeSegment);
    }

    private void OnAudioPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(UpdateBottomReserves);
    }

    private void UpdateSubtitle()
    {
        var filter = _viewModel.SelectedFilter switch
        {
            MainViewModel.FilterR18 => "R-18 shelf",
            MainViewModel.FilterAllAge => "All Age shelf",
            _ => "Whole shelf"
        };

        var count = _viewModel.Albums?.Count ?? 0;
        var sort = _viewModel.SortOption;
        _subtitleLabel.Text = count > 0
            ? $"{filter} \u00B7 {count} works \u00B7 {sort}"
            : $"{filter} \u00B7 {sort}";
        _subtitleLabel.IsVisible = true;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        UiEvents.FocusSearchRequested += OnFocusSearchRequested;

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.DiscreetMode.PropertyChanged -= OnDiscreetPropertyChanged;
        _viewModel.DiscreetMode.PropertyChanged += OnDiscreetPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;

        SyncAgeSegment();
        UpdateBottomReserves();

        try
        {
            if (!_notificationPermissionChecked)
            {
                _notificationPermissionChecked = true;
                var status = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
                if (status != PermissionStatus.Granted)
                    await Permissions.RequestAsync<Permissions.PostNotifications>();
            }
        }
        catch (Exception ex) { _logger.LogWarning(ex, "Notification permission request failed"); }

        try
        {
            if (BindingContext is MainViewModel vm && !_initialized)
            {
                _initialized = true;
                await vm.InitializeAsync();
            }

            UpdateSubtitle();
            SyncAgeSegment();

            if (IPlatformApplication.Current?.Services?.GetService<StartupNavigation>() is { } startupNavigation)
            {
                var navigationService = IPlatformApplication.Current?.Services?.GetService<INavigationService>();
                if (navigationService != null)
                    await startupNavigation.TryNavigateAsync(cacheService: IPlatformApplication.Current!.Services!.GetRequiredService<LibraryCacheService>(), navigationService);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MainPage initialization failed");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        UiEvents.FocusSearchRequested -= OnFocusSearchRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.DiscreetMode.PropertyChanged -= OnDiscreetPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
    }

    private void OnFocusSearchRequested()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (SearchHost is { IsVisible: true } search)
                search.Focus();
        });
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;

        var available = width;
        if (AppBreakpoints.IsWide(width))
            available -= AppBreakpoints.SidebarWidth + AppBreakpoints.PreviewPaneWidth + 48;

        var span = available > 900 ? 4 : available > 640 ? 3 : 2;

        if (_collectionView.ItemsLayout is GridItemsLayout grid)
        {
            if (grid.Span == span) return;
            grid.Span = span;
            return;
        }

        _collectionView.ItemsLayout = new GridItemsLayout(span, ItemsLayoutOrientation.Vertical);
    }
}
