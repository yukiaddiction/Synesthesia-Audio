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

public sealed class PlaylistsPage : ContentPage
{
    private readonly PlaylistsViewModel _viewModel;

    public PlaylistsPage(PlaylistsViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = "Playlists";
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Playlists", "Mix scenes across works and storefronts");

        var newButton = GlassTheme.PillButton("+ New", AppFontSizes.Caption, accent: true, height: 32)
            .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.CreatePlaylistCommand));
        scaffold.Actions.Add(newButton);

        var playlistPicker = new CollectionView
        {
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Horizontal) { ItemSpacing = 8 },
            HeightRequest = 44,
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var label = new Label
                {
                    FontSize = AppFontSizes.Body,
                    FontAttributes = AppFonts.Bold,
                    VerticalOptions = LayoutOptions.Center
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

                var chip = new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
                    Padding = new Thickness(14, 6),
                    VerticalOptions = LayoutOptions.Center,
                    Content = new HorizontalStackLayout { Spacing = 8, Children = { label, count } }
                }.Glass();

                var tap = new TapGestureRecognizer();
                tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(PlaylistsViewModel.SelectPlaylistCommand), source: viewModel));
                tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
                chip.GestureRecognizers.Add(tap);
                return chip;
            })
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(PlaylistsViewModel.Playlists))
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasPlaylists));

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
                        Spacing = 2,
                        VerticalOptions = LayoutOptions.Center,
                        Children =
                        {
                            new Label { FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold }
                                .Bind(Label.TextProperty, nameof(PlaylistsViewModel.SelectedPlaylistTitle))
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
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
                            GlassTheme.PillButton("Delete", AppFontSizes.Caption, height: 32)
                                .Bind(Button.CommandProperty, nameof(PlaylistsViewModel.DeletePlaylistCommand))
                        }
                    }.Column(1)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasSelectedPlaylist))
        .Glass(strong: true, elevated: true);

        var itemsList = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            EmptyView = new Label
            {
                Text = "Add scenes to this playlist using the + button on any track.",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(24, 36)
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            Footer = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent },
            ItemTemplate = new DataTemplate(() => BuildTrackRow(viewModel))
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(PlaylistsViewModel.SelectedItems))
        .Bind(VisualElement.IsVisibleProperty, nameof(PlaylistsViewModel.HasSelectedPlaylist));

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

        var body = new Grid
        {
            Padding = new Thickness(16, 6, 16, 0),
            RowDefinitions = Rows.Define(Auto, Auto, Star),
            RowSpacing = AppLayout.SpacingMedium,
            Children =
            {
                playlistPicker.Row(0),
                playlistHeader.Row(1),
                new Grid { Children = { itemsList, emptyState } }.Row(2)
            }
        };

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        scaffold.LayoutModeChanged += (_, wide) =>
        {
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;
        };

        scaffold.SetBody(body);
        scaffold.AddOverlay(compactPlayerHost);
        scaffold.AddOverlay(dockHost);
        Content = scaffold;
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

        var title = new Label { FontSize = AppFontSizes.BodyBold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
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
            });
        var downBtn = GlassTheme.IconButton("\u2193", AppFontSizes.Caption, 28)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(PlaylistsViewModel.MoveItemDownCommand), source: viewModel));
                b.SetBinding(Button.CommandParameterProperty, ".");
            });
        var removeBtn = GlassTheme.IconButton("\u2715", AppFontSizes.Caption, 28)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(PlaylistsViewModel.RemoveItemCommand), source: viewModel));
                b.SetBinding(Button.CommandParameterProperty, ".");
            });

        var row = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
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

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InitializeAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.Cleanup();
        base.OnDisappearing();
    }
}
