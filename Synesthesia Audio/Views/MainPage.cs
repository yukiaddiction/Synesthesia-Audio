using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Models;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views;

public class MainPage : ContentPage
{
    private readonly CollectionView _collectionView;
    private readonly MainViewModel _viewModel;
    private readonly Label _subtitleLabel;
    private GlassScaffold? _scaffold;
    private bool _notificationPermissionChecked;
    private bool _initialized;

    private readonly ILogger<MainPage> _logger;

    public MainPage(MainViewModel viewModel, Services.AudioService audioService, ILogger<MainPage> logger)
    {
        _logger = logger;
        _viewModel = viewModel;

        // Required: without it every binding resolves against null and OnAppearing never initialises the
        // view model, so the library silently stays empty.
        BindingContext = viewModel;
        var continueStrip = BuildContinueListeningStrip(viewModel);

        _collectionView = new CollectionView
        {
            // A blank area reads as a broken screen rather than a search with no matches.
            EmptyView = new Label
            {
                Text = "No works to show on this shelf",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Center
            }
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

            // Every AlbumCardView has a fixed uniform height, so MeasureFirstItem prevents stale recycled heights on Android.
            ItemSizingStrategy = ItemSizingStrategy.MeasureFirstItem,
            ItemsLayout = new GridItemsLayout(2, ItemsLayoutOrientation.Vertical),
            ItemTemplate = new DataTemplate(() => new AlbumCardView(viewModel, () => _scaffold?.IsWide ?? false, audioService))
        };

        this.Bind(ContentPage.TitleProperty, nameof(MainViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Voice Works");
        _scaffold = scaffold;
        _subtitleLabel = scaffold.SubtitleLabel;
        scaffold.TitleLabel.Bind(Label.TextProperty, nameof(MainViewModel.Title));

        var lockR18Button = GlassTheme.IconButton("\uD83D\uDD12", AppFontSizes.ButtonLarge)
            .Bind(Button.CommandProperty, nameof(MainViewModel.LockR18Command))
            .Bind(VisualElement.IsVisibleProperty, $"{nameof(MainViewModel.DiscreetMode)}.{nameof(DiscreetModeService.IsR18Unlocked)}")
            .Invoke(b => b.AutomationId = "LockR18Button");
        ToolTipProperties.SetText(lockR18Button, "Lock R-18 shelf");
        SemanticProperties.SetDescription(lockR18Button, "Lock R-18 shelf");

        var discreetButton = GlassTheme.IconButton(string.Empty, AppFontSizes.ButtonLarge)
            .Bind(Button.TextProperty, $"{nameof(MainViewModel.DiscreetMode)}.{nameof(DiscreetModeService.QuickToggleIcon)}")
            .Bind(ToolTipProperties.TextProperty, $"{nameof(MainViewModel.DiscreetMode)}.{nameof(DiscreetModeService.QuickToggleTooltip)}")
            .Bind(Button.CommandProperty, nameof(MainViewModel.ToggleDiscreetModeCommand))
            .Invoke(b => b.AutomationId = "DiscreetModeButton");
        SemanticProperties.SetDescription(discreetButton, "Toggle discreet mode");

        var sortButton = GlassTheme.IconButton("\u21C5", AppFontSizes.ButtonLarge)
            .Bind(Button.CommandProperty, nameof(MainViewModel.ShowSortOptionsCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
            .Invoke(b => b.AutomationId = "SortButton");
        ToolTipProperties.SetText(sortButton, "Sort shelf");
        SemanticProperties.SetDescription(sortButton, "Sort shelf");
        SemanticProperties.SetHint(sortButton, "Opens the sort options");

        var rescanButton = GlassTheme.IconButton("\u27F3", AppFontSizes.ButtonLarge)
            .Bind(Button.CommandProperty, nameof(MainViewModel.ScanLibraryCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
            .Invoke(b => b.AutomationId = "RescanButton");
        ToolTipProperties.SetText(rescanButton, "Rescan shelf");
        SemanticProperties.SetDescription(rescanButton, "Rescan shelf");
        SemanticProperties.SetHint(rescanButton, "Scans the selected folder again");

        scaffold.Actions.Add(lockR18Button);
        scaffold.Actions.Add(discreetButton);
        scaffold.Actions.Add(sortButton);
        scaffold.Actions.Add(rescanButton);

        var searchBar = new SearchBar
        {
            Placeholder = "Search works, cast, circles\u2026",
            BackgroundColor = Colors.Transparent
        }
        .Bind(SearchBar.TextProperty, nameof(MainViewModel.SearchText))
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
        .AppThemeBinding(SearchBar.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
        .AppThemeBinding(SearchBar.PlaceholderColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        // Screen readers don't reliably announce the placeholder, so the field's purpose is stated explicitly.
        SemanticProperties.SetDescription(searchBar, "Search the shelf");
        SemanticProperties.SetHint(searchBar, "Filters works by title, cast, circle or genre as you type");
        var searchPill = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Margin = new Thickness(16, 0, 16, 8),
            Padding = new Thickness(4, 0),
            Content = searchBar
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
        .Glass();

        SearchHost = searchBar;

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
                        Text = "Point the app at a folder of voice works and the shelf fills itself. Covers, cast, circles and scenes come from DLsite, or from the folders themselves.",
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
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected), converter: new InvertedBoolConverter())
        .Glass(strong: true, elevated: true);

        var scanToast = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            VerticalOptions = LayoutOptions.End,
            HorizontalOptions = LayoutOptions.Fill,
            Margin = new Thickness(16, 0, 16, AppLayout.PlayerReserve),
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
                            new Label { FontSize = AppFontSizes.Caption, HorizontalTextAlignment = TextAlignment.Start }
                                .Bind(Label.TextProperty, nameof(MainViewModel.ScanProgressText))
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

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

        var previewPane = new AlbumPreviewPane { IsVisible = false };
        PreviewPane = previewPane;

        // The preview column is zero-width while compact so the album grid gets the full width.
        var contentGrid = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, new GridLength(0)),
            ColumnSpacing = AppLayout.SpacingSection,
            Children =
            {
                _collectionView
                    .Bind(CollectionView.ItemsSourceProperty, nameof(MainViewModel.Albums))
                    .Bind(CollectionView.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected))
                    .Bind(View.MarginProperty,
                        path: nameof(audioService.CurrentTrack),
                        source: audioService,
                        convert: (Track? track) => track != null
                            ? new Thickness(0, 0, 0, AppLayout.PlayerReserve)
                            : new Thickness(0, 0, 0, 16))
                    .Column(0),

                emptyState.Column(0),
                previewPane
                    .Bind(View.MarginProperty,
                        path: nameof(audioService.CurrentTrack),
                        source: audioService,
                        convert: (Track? track) => track != null
                            ? new Thickness(0, 0, 0, AppLayout.PlayerReserve)
                            : new Thickness(0, 0, 0, 16))
                    .Column(1)
            }
        };

        var filterBar = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            Margin = new Thickness(16, 0, 16, 8),
            Children =
            {
                GlassTheme.PillButton("Source: All", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.SourceFilterLabel))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ShowSourceFilterOptionsCommand)),

                GlassTheme.PillButton("Status: All", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(MainViewModel.StatusFilterLabel))
                    .Bind(Button.CommandProperty, nameof(MainViewModel.ShowStatusFilterOptionsCommand))
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasFolderSelected));

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto, Auto, Star),
            Children =
            {
                searchPill.Row(0),
                filterBar.Row(1),
                continueStrip.Row(2),
                contentGrid.Row(3)
            }
        };

        var cacheService = IPlatformApplication.Current!.Services!.GetRequiredService<LibraryCacheService>();
        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        contentGrid.ColumnSpacing = 0;

        scaffold.LayoutModeChanged += (_, wide) =>
        {
            contentGrid.ColumnDefinitions[1].Width = wide
                ? new GridLength(AppBreakpoints.PreviewPaneWidth)
                : new GridLength(0);
            contentGrid.ColumnSpacing = wide ? AppLayout.SpacingSection : 0;

            previewPane.IsVisible = wide;
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;

            if (wide)
                SelectFirstIfNone();
        };

        scaffold.SetBody(body);
        scaffold.AddOverlay(scanToast);
        scaffold.AddOverlay(compactPlayerHost);
        scaffold.AddOverlay(dockHost);

        Content = scaffold;

        UpdateSubtitle();
    }

    private static View BuildContinueListeningStrip(MainViewModel viewModel)
    {
        // Horizontal ScrollView + BindableLayout (capped at 10 items) avoids nested CollectionView overhead
        // and Android GridLayoutManager header span desyncs.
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
                WidthRequest = 68,
                HeightRequest = 68,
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

            var title = new Label { FontSize = AppFontSizes.BodyBold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                .Bind(Label.TextProperty, nameof(ContinueListeningItem.Title))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

            var subtitle = new Label { FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                .Bind(Label.TextProperty, nameof(ContinueListeningItem.SubtitleText))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

            var bar = new ProgressBar { HeightRequest = 4 }
                .Bind(ProgressBar.ProgressProperty, nameof(ContinueListeningItem.ProgressRatio))
                .AppThemeBinding(ProgressBar.ProgressColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

            var card = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
                WidthRequest = 264,
                Padding = new Thickness(10),
                Content = new Grid
                {
                    ColumnDefinitions = Columns.Define(Auto, Star),
                    ColumnSpacing = 10,
                    Children =
                    {
                        cover.Column(0),
                        new VerticalStackLayout
                        {
                            Spacing = 4,
                            VerticalOptions = LayoutOptions.Center,
                            Children = { title, subtitle, bar }
                        }.Column(1)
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
            HeightRequest = 96,
            Content = itemsStack
        };

        return new VerticalStackLayout
        {
            Spacing = 6,
            Margin = new Thickness(12, 0, 12, 8),
            Children =
            {
                GlassTheme.SectionLabel("CONTINUE LISTENING"),
                scroller
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasContinueListening));
    }

    /// <summary>Exposed so the Ctrl+F shortcut can focus it.</summary>
    public SearchBar? SearchHost { get; }

    private AlbumPreviewPane PreviewPane { get; }

    private void SelectFirstIfNone()
    {
        if (_viewModel.SelectedWork == null && _viewModel.Albums.Count > 0)
            _viewModel.SelectedWork = _viewModel.Albums[0];
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Albums is replaced wholesale on refresh, so watch the property rather than a collection instance.
        if (e.PropertyName is nameof(MainViewModel.Albums) or nameof(MainViewModel.SelectedFilter) or nameof(MainViewModel.SortOption))
        {
            UpdateSubtitle();
            if (_scaffold?.IsWide == true)
                SelectFirstIfNone();
        }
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

        // Subscribed per appearance, not in the constructor: the view model is a singleton and would otherwise
        // keep a re-created window's old UI tree alive.
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        // Once per page instance, so returning to the library doesn't re-prompt for permission or re-initialise.
        try
        {
            if (!_notificationPermissionChecked)
            {
                _notificationPermissionChecked = true;
                var status = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
                if (status != PermissionStatus.Granted)
                {
                    await Permissions.RequestAsync<Permissions.PostNotifications>();
                }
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

            // A launch intent's album request can only be honoured once the library is loaded.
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

        // In wide mode the grid only gets what's left after the sidebar, the preview pane and 48px of gutters.
        var available = width;
        if (AppBreakpoints.IsWide(width))
            available -= AppBreakpoints.SidebarWidth + AppBreakpoints.PreviewPaneWidth + 48;

        var span = available > 900 ? 4 : available > 640 ? 3 : 2;

        // Runs on every resize frame; replacing the layout would rebuild the grid and lose the scroll position.
        if (_collectionView.ItemsLayout is GridItemsLayout grid)
        {
            if (grid.Span == span) return;
            grid.Span = span;
            return;
        }

        _collectionView.ItemsLayout = new GridItemsLayout(span, ItemsLayoutOrientation.Vertical);
    }
}
