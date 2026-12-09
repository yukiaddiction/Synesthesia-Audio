using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Markup;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using CommunityToolkit.Maui.Views;
using CommunityToolkit.Maui.Core.Primitives;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views;

public class AlbumPage : ContentPage
{
    private readonly LibraryCacheService _cacheService;
    private readonly ObservableCollection<AlbumRow> _rows = new();

    public AlbumPage(AlbumViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _cacheService = cacheService;
        BindingContext = viewModel;
        Shell.SetNavBarIsVisible(this, false);

        var loading = new ActivityIndicator
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            HeightRequest = 40,
            WidthRequest = 40
        }
        // Primary, not SuccessLight: that was 2.8:1 on white, under the 3:1 contrast floor for UI components.
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, nameof(AlbumViewModel.Album), converter: new NotNullToFalseConverter())
        .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.Album), converter: new NotNullToFalseConverter());

        var hero = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            StrokeThickness = 0,
            HeightRequest = AppLayout.GlassHeroHeight,
            Padding = 0,
            Content = BuildHeroCover()
        };

        var chips = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            JustifyContent = FlexJustify.Center,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Circle)}", stringFormat: "Circle \u00B7 {0}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Circle)}", converter: new EmptyStringToFalseConverter())
                    .Margin(new Thickness(3)),

                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.VA)}", stringFormat: "CV \u00B7 {0}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.VA)}", converter: new EmptyStringToFalseConverter())
                    .Margin(new Thickness(3)),

                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.AgeRating)}", converter: new AgeRatingLabelConverter())
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark))
                    .Margin(new Thickness(3))
            }
        };

        var playAllButton = GlassTheme.PillButton("\u25B7  Play all scenes", AppFontSizes.BodyBold, accent: true, height: 42)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.PlayAllCommand))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);
        ToolTipProperties.SetText(playAllButton, "Start this work at its first scene");
        SemanticProperties.SetDescription(playAllButton, "Play all scenes");

        var editButton = GlassTheme.PillButton("Edit info", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.OpenEditDialogCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(AlbumViewModel.IsBusy), converter: InvertedBoolConverter.Instance)
            .Invoke(b => SemanticProperties.SetDescription(b, "Edit album metadata"));
        ToolTipProperties.SetText(editButton, "Edit this work's metadata");

        var translateButton = GlassTheme.PillButton("Translate", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.TranslateCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(AlbumViewModel.IsBusy), converter: InvertedBoolConverter.Instance)
            .Invoke(b => SemanticProperties.SetDescription(b, "Translate album metadata to English"));
        ToolTipProperties.SetText(translateButton, "Translate metadata to English");

        var cancelTranslateButton = GlassTheme.PillButton("Cancel", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.CancelTranslateCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsBusy))
            .Invoke(b => SemanticProperties.SetDescription(b, "Cancel translation"));

        var revealCoverButton = GlassTheme.PillButton("Reveal cover", AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.RevealCoverButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.ToggleRevealCoverCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsCoverMaskedByPolicy))
            .Invoke(b => SemanticProperties.SetDescription(b, "Temporarily reveal or hide cover artwork"));

        var actions = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                playAllButton,
                new HorizontalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraLarge,
                    HorizontalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new ActivityIndicator { HeightRequest = 20, WidthRequest = 20, IsVisible = false }
                            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                            .Bind(ActivityIndicator.IsRunningProperty, nameof(AlbumViewModel.IsBusy))
                            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsBusy)),
                        editButton,
                        translateButton,
                        revealCoverButton,
                        cancelTranslateButton
                    }
                }
            }
        };

        var metaSheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            Margin = AppLayout.GlassSheetOverlap,
            Padding = new Thickness(18),
            Content = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingSection,
                Children =
                {
                    new VerticalStackLayout
                    {
                        Spacing = AppLayout.SpacingSmall,
                        Children =
                        {
                            new Label { FontSize = AppFontSizes.PageTitle, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center }
                                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Title)}")
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                            new Label { FontSize = AppFontSizes.Subtitle, HorizontalTextAlignment = TextAlignment.Center }
                                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.TranslatedTitle)}")
                                .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.TranslatedTitle)}", converter: new EmptyStringToFalseConverter())
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                        }
                    },

                    chips,
                    actions,

                    new FlexLayout
                    {
                        Wrap = FlexWrap.Wrap,
                        JustifyContent = FlexJustify.Center,
                        AlignItems = FlexAlignItems.Center,
                        AlignContent = FlexAlignContent.Center,
                        Direction = FlexDirection.Row
                    }
                    .Bind(BindableLayout.ItemsSourceProperty, nameof(AlbumViewModel.GenreTags))
                    .ItemTemplate(new DataTemplate(() =>
                    {
                        return GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption }
                            .Bind(Label.TextProperty, ".")
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark))
                            .Margin(new Thickness(3));
                    }))
                }
            }
        }.Glass(strong: true, elevated: true);

        var scenesHeader = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            Margin = new Thickness(2, 4, 2, 0),
            Children =
            {
                GlassTheme.SectionLabel("SCENES").Column(0),
                new Label
                {
                    FontSize = AppFontSizes.Caption,
                    HorizontalTextAlignment = TextAlignment.End,
                    VerticalTextAlignment = TextAlignment.Center
                }
                .Bind(Label.TextProperty, nameof(AlbumViewModel.SceneCountText))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark)
                .Column(1)
            }
        };

        // Cover and metadata live in the list header so the page is one virtualised scroll; in a row above the
        // list they could take the whole phone screen and leave the scenes no height.
        var header = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Padding = new Thickness(0, 6, 0, 0),
            Children =
            {
                hero,
                metaSheet,
                scenesHeader
            }
        };

        // Folder headers are flat rows rather than CollectionView groups, which rendered only one group on Android.
        var trackList = new CollectionView
        {
            ItemsSource = _rows,
            SelectionMode = SelectionMode.None,
            ItemTemplate = BuildRowSelector(audioService),
            EmptyView = new Label
            {
                Text = "No scenes found in this work.",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 24)
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            Header = header,
            Footer = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent },
            Margin = new Thickness(16, 0)
        };

        var body = trackList;

        var scaffold = new GlassScaffold("Work", back: true);
        // The bar carries the work's own name, so a long scene list still says what is open when scrolled.
        scaffold.TitleLabel.SetBinding(Label.TextProperty, new Binding(
            $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Title)}")
        {
            FallbackValue = "Work",
            TargetNullValue = "Work"
        });
        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        scaffold.LayoutModeChanged += (_, wide) =>
        {
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;
        };

        scaffold.SetBody(new Grid { Children = { body, loading } });
        scaffold.AddOverlay(compactPlayerHost);
        scaffold.AddOverlay(dockHost);

        Content = scaffold;

    }

    private DataTemplate BuildRowSelector(AudioService audioService) => new RowTemplateSelector
    {
        OnToggle = ToggleSection,
        PlayCommand = BindingContext,
        AudioService = audioService
    };

    private sealed class RowTemplateSelector : DataTemplateSelector
    {
        public Action<AlbumRow>? OnToggle { get; init; }
        public object? PlayCommand { get; init; }
        public AudioService? AudioService { get; init; }

        private DataTemplate? _header;
        private DataTemplate? _track;

        protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
        {
            _header ??= new DataTemplate(() => AlbumRowViews.Header(OnToggle!));
            _track ??= new DataTemplate(() => AlbumRowViews.Track(PlayCommand, AudioService!));

            return (item as AlbumRow)?.IsHeader == true ? _header : _track;
        }
    }

    private void RebuildRows(AlbumViewModel viewModel)
    {
        _rows.Clear();

        if (viewModel.Album?.SubAlbums == null) return;

        foreach (var subAlbum in viewModel.Album.SubAlbums)
        {
            // The main folder (files directly in the work) gets a header too, so it can be collapsed like the rest.
            _rows.Add(AlbumRow.ForHeader(subAlbum));

            if (!subAlbum.IsExpanded) continue;

            var scene = 1;
            foreach (var track in subAlbum.Tracks)
                _rows.Add(AlbumRow.ForTrack(track, scene++));
        }    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AlbumViewModel.Album) && sender is AlbumViewModel viewModel)
            RebuildRows(viewModel);
    }

    /// <summary>
    /// Builds the rows immediately as well as on change: the album usually arrives through the query property
    /// before the page appears, so waiting for a change alone leaves the list empty.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is AlbumViewModel viewModel)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            RebuildRows(viewModel);
        }
    }

    protected override void OnDisappearing()
    {
        if (BindingContext is AlbumViewModel viewModel)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.Cleanup();
        }

        base.OnDisappearing();
    }

    private void ToggleSection(AlbumRow row)
    {
        if (row.SubAlbum == null) return;

        var headerIndex = _rows.IndexOf(row);
        if (headerIndex < 0)
        {
            if (BindingContext is AlbumViewModel viewModel)
            {
                row.SubAlbum.IsExpanded = !row.SubAlbum.IsExpanded;
                RebuildRows(viewModel);
            }
            return;
        }

        // Mutate only this folder's rows in place so CollectionView preserves scroll position.
        var expand = !row.SubAlbum.IsExpanded;
        row.SubAlbum.IsExpanded = expand;
        _rows[headerIndex] = AlbumRow.ForHeader(row.SubAlbum);

        if (expand)
        {
            var insertAt = headerIndex + 1;
            var scene = 1;
            foreach (var track in row.SubAlbum.Tracks)
                _rows.Insert(insertAt++, AlbumRow.ForTrack(track, scene++));
        }
        else
        {
            var removeAt = headerIndex + 1;
            while (removeAt < _rows.Count && !_rows[removeAt].IsHeader)
                _rows.RemoveAt(removeAt);
        }
    }
    private static Grid BuildHeroCover()
    {
        var pathBinding = $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.CoverImagePath)}";

        var cover = CoverImageView.Create(
            pathBinding,
            Synesthesia_Audio.Core.CoverThumbnails.CardEdge,
            placeholderContent: new Label
            {
                Text = "\uD83C\uDFB5",
                FontSize = AppFontSizes.CoverPlaceholderIcon,
                TextColor = Colors.White,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            });

        cover.Children.Add(CoverImageView.CreatePrivacyShield(
            $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.IsNsfw)}",
            revealedBindingPath: nameof(AlbumViewModel.IsCoverRevealed)));

        // Darkens the bottom so the overlapping metadata sheet reads as depth, not as a seam.
        cover.Children.Add(new Border
        {
            StrokeThickness = 0,
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 130,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops =
                {
                    new GradientStop(AppColors.CoverScrimClear, 0f),
                    new GradientStop(AppColors.CoverScrimDeep, 1f)
                }
            }
        });

        cover.Children.Add(new Border
        {
            BackgroundColor = AppColors.RjBadge,
            Padding = new Thickness(8, 4),
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12),
            Content = new Label { TextColor = Colors.White, FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold }
                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.ProductId)}")
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.IsDlsiteWork)}"));

        cover.Children.Add(new Border
        {
            BackgroundColor = AppColors.RjBadge,
            Padding = new Thickness(8, 4),
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12),
            Content = new Label
            {
                Text = "R-18",
                TextColor = Colors.White,
                FontSize = AppFontSizes.Overline,
                FontAttributes = AppFonts.Bold,
                CharacterSpacing = 1.2
            }
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.IsNsfw)}"));

        cover.Children.Add(new Border
        {
            BackgroundColor = AppColors.CoverBadgeFill,
            Padding = new Thickness(8, 4),
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12),
            Content = new Label
            {
                Text = "ALL AGE",
                TextColor = AppColors.CoverBadgeText,
                FontSize = AppFontSizes.Overline,
                FontAttributes = AppFonts.Bold,
                CharacterSpacing = 1.2
            }
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.IsSfw)}"));

        return cover;
    }

}
