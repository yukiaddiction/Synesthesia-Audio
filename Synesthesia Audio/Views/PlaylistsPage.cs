using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// Cross-work Playlists screen:
/// - Desktop (>=1000px): Split Master-Detail (left playlist list rail + right detail header & queue).
/// - Phone (<1000px): Compact horizontal playlist switcher above the selected playlist queue.
/// Surfaces R-18 badges upfront and uses crimson DangerPill strictly for destructive removal actions.
/// </summary>
public sealed class PlaylistsPage : ContentPage
{
    private readonly PlaylistsViewModel _viewModel;
    private readonly AudioService _audioService;
    private readonly GlassScaffold _scaffold;
    private readonly CollectionView _masterList;
    private readonly CollectionView _itemsList;
    private readonly BoxView _itemsFooter;

    public PlaylistsPage(PlaylistsViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _viewModel = viewModel;
        _audioService = audioService;
        BindingContext = viewModel;
        Title = "Playlists";
        Shell.SetNavBarIsVisible(this, false);

        _scaffold = new GlassScaffold("Playlists", "Mix scenes across works and storefronts", showBottomNav: true);

        var newButton = GlassTheme.PillButton("+ New", AppFontSizes.Caption, accent: true, height: 34)
            .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.CreatePlaylistCommand))
            .Invoke(b => b.Padding = new Thickness(14, 0));
        _scaffold.Actions.Add(newButton);

        // Desktop vertical master rail + Phone horizontal selector share the same CollectionView via ItemsLayout swap.
        _masterList = new CollectionView
        {
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Horizontal) { ItemSpacing = 8 },
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() => BuildPlaylistCard(viewModel))
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(PlaylistsViewModel.Playlists))
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasPlaylists));

        var railHint = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(10, 8),
            IsVisible = false,
            Content = new Label
            {
                Text = "Add scenes using + on any track in a work. Reorder with \u2191/\u2193. Deleting a playlist never removes your audio files.",
                FontSize = AppFontSizes.Overline,
                LineBreakMode = LineBreakMode.WordWrap
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
        }.GlassRecessed();

        var railSectionLabel = GlassTheme.SectionLabel("YOUR PLAYLISTS")
            .Invoke(l =>
            {
                l.Margin = new Thickness(4, 2, 0, 4);
                l.IsVisible = false;
            });

        var masterPane = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(10),
            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Star, Auto),
                RowSpacing = 8,
                Children =
                {
                    railSectionLabel.Row(0),
                    _masterList.Row(1),
                    railHint.Row(2)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasPlaylists))
        .Glass(strong: true, elevated: true);

        var r18HeaderBadge = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            StrokeThickness = 0,
            Padding = new Thickness(8, 2),
            BackgroundColor = AppColors.RjBadge,
            VerticalOptions = LayoutOptions.Center,
            Content = new Label
            {
                Text = "Contains R-18",
                FontSize = AppFontSizes.Overline,
                FontAttributes = AppFonts.Bold,
                TextColor = Colors.White
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.SelectedPlaylistContainsNsfw));

        var playlistHeader = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(16, 12),
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Star, Auto),
                ColumnSpacing = AppLayout.SpacingLarge,
                Children =
                {
                    new VerticalStackLayout
                    {
                        Spacing = 3,
                        VerticalOptions = LayoutOptions.Center,
                        Children =
                        {
                            new HorizontalStackLayout
                            {
                                Spacing = 8,
                                Children =
                                {
                                    new Label { FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation }
                                        .Bind(Label.TextProperty, nameof(PlaylistsViewModel.SelectedPlaylistTitle))
                                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                                    r18HeaderBadge
                                }
                            },
                            new Label { FontSize = AppFontSizes.Caption }
                                .Bind(Label.TextProperty, nameof(PlaylistsViewModel.SelectedPlaylistSummary))
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                        }
                    }.Column(0),

                    new HorizontalStackLayout
                    {
                        Spacing = AppLayout.SpacingSmall,
                        VerticalOptions = LayoutOptions.Center,
                        Children =
                        {
                            GlassTheme.PillButton("\u25B7 Play", AppFontSizes.Caption, accent: true, height: 32)
                                .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.PlayPlaylistCommand)),
                            GlassTheme.PillButton("Rename", AppFontSizes.Caption, height: 32)
                                .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.RenamePlaylistCommand)),
                            GlassTheme.DangerPill("Delete", AppFontSizes.Caption, height: 32)
                                .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.DeletePlaylistCommand))
                        }
                    }.Column(1)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasSelectedPlaylist))
        .Glass(strong: true, elevated: true);

        _itemsFooter = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent };

        _itemsList = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            EmptyView = new Label
            {
                Text = "Add scenes to this playlist using the + button on any track.",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(24, 36)
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            Footer = _itemsFooter,
            ItemTemplate = new DataTemplate(() => BuildTrackRow(viewModel))
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(PlaylistsViewModel.SelectedItems))
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasSelectedPlaylist));

        var detailColumn = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            RowSpacing = AppLayout.SpacingLarge,
            Children =
            {
                playlistHeader.Row(0),
                _itemsList.Row(1)
            }
        };

        var emptyState = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 420,
            Margin = new Thickness(24),
            Padding = new Thickness(28, 30),
            Content = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingMedium,
                Children =
                {
                    new Label { Text = "No playlists yet", FontSize = AppFontSizes.SectionTitle, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                    new Label { Text = "Create a playlist to combine favorite scenes across DLsite, Booth, VTuber voice packs and local folders.", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
                    GlassTheme.PillButton("Create your first playlist", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                        .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.CreatePlaylistCommand))
                        .Invoke(b => b.HorizontalOptions = LayoutOptions.Center)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasPlaylists), converter: InvertedBoolConverter.Instance)
        .Glass(strong: true, elevated: true);

        var splitHost = new Grid
        {
            Padding = new Thickness(16, 4, 16, 0),
            RowDefinitions = Rows.Define(Auto, Star),
            ColumnDefinitions = Columns.Define(Star),
            RowSpacing = AppLayout.SpacingLarge,
            ColumnSpacing = AppLayout.SpacingSection,
            Children =
            {
                masterPane,
                detailColumn
            }
        };

        Grid.SetRow(masterPane, 0);
        Grid.SetRow(detailColumn, 1);

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService, aboveBottomNav: true) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        _scaffold.LayoutModeChanged += (_, wide) =>
        {
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;

            if (wide)
            {
                splitHost.RowDefinitions = Rows.Define(Star);
                splitHost.ColumnDefinitions = Columns.Define(AppBreakpoints.PlaylistRailWidth, Star);
                Grid.SetRow(masterPane, 0);
                Grid.SetColumn(masterPane, 0);
                Grid.SetRow(detailColumn, 0);
                Grid.SetColumn(detailColumn, 1);

                _masterList.ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical) { ItemSpacing = 6 };
                _masterList.HeightRequest = -1;
                masterPane.HeightRequest = -1;
                railSectionLabel.IsVisible = true;
                railHint.IsVisible = true;
            }
            else
            {
                splitHost.RowDefinitions = Rows.Define(Auto, Star);
                splitHost.ColumnDefinitions = Columns.Define(Star);
                Grid.SetRow(masterPane, 0);
                Grid.SetColumn(masterPane, 0);
                Grid.SetRow(detailColumn, 1);
                Grid.SetColumn(detailColumn, 0);

                _masterList.ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Horizontal) { ItemSpacing = 8 };
                _masterList.HeightRequest = 52;
                masterPane.HeightRequest = -1;
                railSectionLabel.IsVisible = false;
                railHint.IsVisible = false;
            }

            UpdateBottomReserves(masterPane);
        };

        _scaffold.SetBody(new Grid { Children = { splitHost, emptyState } });
        _scaffold.AddOverlay(compactPlayerHost);
        _scaffold.AddOverlay(dockHost);
        Content = _scaffold;

        _masterPane = masterPane;
        UpdateBottomReserves(masterPane);
    }

    private readonly Border _masterPane;

    private void UpdateBottomReserves(Border masterPane)
    {
        var hasPlayer = _audioService.CurrentTrack != null;
        double reserve = _scaffold.IsWide
            ? (hasPlayer ? AppLayout.PlayerReserveDesktop : 16)
            : (hasPlayer ? AppLayout.PlayerReserveCompactWithNav : AppLayout.BottomNavReserve);

        _itemsFooter.HeightRequest = reserve;
        masterPane.Margin = _scaffold.IsWide ? new Thickness(0, 0, 0, reserve) : Thickness.Zero;
    }

    private static View BuildPlaylistCard(PlaylistsViewModel viewModel)
    {
        var title = new Label
        {
            FontSize = AppFontSizes.BodyBold,
            FontAttributes = AppFonts.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        }
        .Bind(Label.TextProperty, nameof(UserPlaylist.Name))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var count = new Label
        {
            FontSize = AppFontSizes.Caption,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(Label.TextProperty, nameof(UserPlaylist.SummaryText))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var r18Badge = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 5 },
            StrokeThickness = 0,
            Padding = new Thickness(6, 1),
            BackgroundColor = AppColors.RjBadge,
            VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = "R-18", FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold, TextColor = Colors.White }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(UserPlaylist.ContainsNsfw));

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(12, 8),
            Content = new VerticalStackLayout
            {
                Spacing = 2,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    title,
                    new HorizontalStackLayout { Spacing = 6, Children = { count, r18Badge } }
                }
            }
        }.GlassSoft();

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(PlaylistsViewModel.SelectPlaylistCommand), source: viewModel));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
        card.GestureRecognizers.Add(tap);
        return card;
    }

    private static View BuildTrackRow(PlaylistsViewModel viewModel)
    {
        var thumb = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 0,
            WidthRequest = 44,
            HeightRequest = 44,
            Padding = 0,
            BackgroundColor = AppColors.CoverPlaceholder,
            Content = new Grid
            {
                Children =
                {
                    new Image { Aspect = Aspect.AspectFill }
                        .Bind(Image.SourceProperty, nameof(PlaylistTrackItem.CoverImagePath), converter: CoverThumbnailConverter.Small),
                    CoverImageView.CreatePrivacyShield(nameof(PlaylistTrackItem.IsNsfw), compact: true)
                }
            }
        };

        var title = new Label { FontSize = AppFontSizes.BodyBold, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
            .Bind(Label.TextProperty, nameof(PlaylistTrackItem.DisplayTitle))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var workTitle = new Label { FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
            .Bind(Label.TextProperty, nameof(PlaylistTrackItem.WorkTitle))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var upBtn = GlassTheme.IconButton("\u2191", AppFontSizes.Caption, 28)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(PlaylistsViewModel.MoveItemUpCommand), source: viewModel));
                b.SetBinding(Button.CommandParameterProperty, ".");
                ToolTipProperties.SetText(b, "Move scene up");
            });
        var downBtn = GlassTheme.IconButton("\u2193", AppFontSizes.Caption, 28)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(PlaylistsViewModel.MoveItemDownCommand), source: viewModel));
                b.SetBinding(Button.CommandParameterProperty, ".");
                ToolTipProperties.SetText(b, "Move scene down");
            });
        var removeBtn = GlassTheme.DangerIconButton("\u2715", AppFontSizes.Caption, 28)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(PlaylistsViewModel.RemoveItemCommand), source: viewModel));
                b.SetBinding(Button.CommandParameterProperty, ".");
                ToolTipProperties.SetText(b, "Remove scene from playlist");
            });

        var row = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
            Margin = new Thickness(0, 3),
            Padding = new Thickness(10, 8),
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Auto, Star, Auto),
                ColumnSpacing = 12,
                Children =
                {
                    thumb.Column(0),
                    new VerticalStackLayout
                    {
                        Spacing = 2,
                        VerticalOptions = LayoutOptions.Center,
                        Children = { title, workTitle }
                    }.Column(1),
                    new HorizontalStackLayout
                    {
                        Spacing = 4,
                        VerticalOptions = LayoutOptions.Center,
                        Children = { upBtn, downBtn, removeBtn }
                    }.Column(2)
                }
            }
        }.Glass();

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(PlaylistsViewModel.PlayItemCommand), source: viewModel));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
        row.GestureRecognizers.Add(tap);
        return row;
    }

    private void OnAudioPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(() => UpdateBottomReserves(_masterPane));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;
        UpdateBottomReserves(_masterPane);
        await _viewModel.InitializeAsync();
    }

    protected override void OnDisappearing()
    {
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _viewModel.Cleanup();
        base.OnDisappearing();
    }
}
