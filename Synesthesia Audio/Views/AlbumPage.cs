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
    private readonly VerticalStackLayout _variantHost;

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
                    .Margin(new Thickness(3)),

                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Series)}", stringFormat: "Series \u00B7 {0}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Series)}", converter: new EmptyStringToFalseConverter())
                    .Margin(new Thickness(3)),

                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold }
                    .Bind(Label.TextProperty, nameof(AlbumViewModel.PlayStatusText))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark))
                    .Invoke(b =>
                    {
                        b.Margin = new Thickness(3);
                        var tap = new TapGestureRecognizer();
                        tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(AlbumViewModel.CyclePlayStatusCommand)));
                        b.GestureRecognizers.Add(tap);
                        ToolTipProperties.SetText(b, "Tap to cycle Unplayed / In Progress / Completed");
                    })
            }
        };

        var playPrimaryButton = GlassTheme.PillButton("\u25B7  Play all scenes", AppFontSizes.BodyBold, accent: true, height: 42)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.PrimaryPlayButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.PlayPrimaryCommand))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);
        ToolTipProperties.SetText(playPrimaryButton, "Resume or start this work");
        SemanticProperties.SetDescription(playPrimaryButton, "Play or resume work");

        var fromStartButton = GlassTheme.PillButton("From start", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.PlayAllCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.HasResumePoint))
            .Invoke(b => SemanticProperties.SetDescription(b, "Play work from the first scene"));
        ToolTipProperties.SetText(fromStartButton, "Start from the first scene");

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

        var extrasButton = GlassTheme.PillButton("Extras", AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.ExtrasButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.OpenExtrasCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.HasExtras))
            .Invoke(b => SemanticProperties.SetDescription(b, "Open bundled images, scripts and PDF booklets"));
        ToolTipProperties.SetText(extrasButton, "View bundled artwork, scripts and PDF booklets");

        var actions = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                playPrimaryButton,
                new FlexLayout
                {
                    Wrap = FlexWrap.Wrap,
                    JustifyContent = FlexJustify.Center,
                    AlignItems = FlexAlignItems.Center,
                    Children =
                    {
                        new ActivityIndicator { HeightRequest = 20, WidthRequest = 20, IsVisible = false, Margin = new Thickness(4) }
                            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                            .Bind(ActivityIndicator.IsRunningProperty, nameof(AlbumViewModel.IsBusy))
                            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsBusy)),
                        fromStartButton.Margin(new Thickness(4)),
                        extrasButton.Margin(new Thickness(4)),
                        editButton.Margin(new Thickness(4)),
                        translateButton.Margin(new Thickness(4)),
                        revealCoverButton.Margin(new Thickness(4)),
                        cancelTranslateButton.Margin(new Thickness(4))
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

        _variantHost = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            IsVisible = false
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
                _variantHost,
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
        OnToggleExtras = ToggleExtrasSection,
        PlayCommand = BindingContext,
        AudioService = audioService
    };

    private sealed class RowTemplateSelector : DataTemplateSelector
    {
        public Action<AlbumRow>? OnToggle { get; init; }
        public Action<AlbumRow>? OnToggleExtras { get; init; }
        public object? PlayCommand { get; init; }
        public AudioService? AudioService { get; init; }

        private DataTemplate? _header;
        private DataTemplate? _track;
        private DataTemplate? _extrasHeader;
        private DataTemplate? _extraFile;

        protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
        {
            _header ??= new DataTemplate(() => AlbumRowViews.Header(OnToggle!));
            _track ??= new DataTemplate(() => AlbumRowViews.Track(PlayCommand, AudioService!));
            _extrasHeader ??= new DataTemplate(() => AlbumRowViews.ExtrasHeader(OnToggleExtras!, PlayCommand));
            _extraFile ??= new DataTemplate(() => AlbumRowViews.ExtraFile(PlayCommand));

            return (item as AlbumRow)?.Kind switch
            {
                AlbumRowKind.SectionHeader => _header,
                AlbumRowKind.ExtrasSectionHeader => _extrasHeader,
                AlbumRowKind.ExtraFile => _extraFile,
                _ => _track
            };
        }
    }

    private void RebuildRows(AlbumViewModel viewModel)
    {
        _rows.Clear();
        RebuildVariantPills(viewModel);

        if (viewModel.Album?.SubAlbums != null)
        {
            foreach (var subAlbum in viewModel.GetVisibleSubAlbums())
            {
                // The main folder (files directly in the work) gets a header too, so it can be collapsed like the rest.
                _rows.Add(AlbumRow.ForHeader(subAlbum));

                if (!subAlbum.IsExpanded) continue;

                var scene = 1;
                foreach (var track in subAlbum.Tracks)
                    _rows.Add(AlbumRow.ForTrack(track, scene++));
            }
        }

        if (viewModel.DiscoveredExtras.Count > 0)
        {
            _rows.Add(AlbumRow.ForExtrasHeader(viewModel.DiscoveredExtras.Count, viewModel.IsExtrasSectionExpanded));
            if (viewModel.IsExtrasSectionExpanded)
            {
                foreach (var extra in viewModel.DiscoveredExtras)
                    _rows.Add(AlbumRow.ForExtraItem(extra));
            }
        }
    }

    private void RebuildVariantPills(AlbumViewModel viewModel)
    {
        _variantHost.Children.Clear();
        var plan = viewModel.VariantPlan;
        _variantHost.IsVisible = plan.HasMultipleVariants;
        if (!plan.HasMultipleVariants) return;

        if (plan.HasFormatVariants)
            _variantHost.Children.Add(BuildVariantRow("FORMAT", plan.Formats, viewModel.SelectedFormat, viewModel.ShowAllFolders, viewModel.SelectFormat));

        if (plan.HasEditionVariants)
            _variantHost.Children.Add(BuildVariantRow("EDITION", plan.Editions, viewModel.SelectedEdition, viewModel.ShowAllFolders, viewModel.SelectEdition));

        var allBtn = GlassTheme.PillButton(
            viewModel.ShowAllFolders ? "Showing all folders" : "Show all folders",
            AppFontSizes.Caption,
            accent: viewModel.ShowAllFolders,
            height: 28);
        allBtn.HorizontalOptions = LayoutOptions.Start;
        allBtn.Clicked += (_, _) => viewModel.ToggleShowAllFolders();
        _variantHost.Children.Add(allBtn);
    }

    private static View BuildVariantRow(string label, IReadOnlyList<string> options, string? selected, bool showAll, Action<string> onSelect)
    {
        var pills = new HorizontalStackLayout { Spacing = AppLayout.SpacingSmall };
        pills.Children.Add(new Label
        {
            Text = label,
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 1.2,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 4, 0)
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark));

        foreach (var option in options)
        {
            var isActive = !showAll && string.Equals(option, selected, StringComparison.OrdinalIgnoreCase);
            var btn = GlassTheme.PillButton(option, AppFontSizes.Caption, accent: isActive, height: 28);
            btn.Clicked += (_, _) => onSelect(option);
            pills.Children.Add(btn);
        }

        return new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = pills };
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AlbumViewModel.Album) && sender is AlbumViewModel viewModel)
            RebuildRows(viewModel);
    }

    private void OnVariantSelectionChanged(object? sender, EventArgs e)
    {
        if (sender is AlbumViewModel viewModel)
            RebuildRows(viewModel);
    }

    private void OnExtrasChanged(object? sender, EventArgs e)
    {
        if (sender is AlbumViewModel viewModel)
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
            viewModel.Activate();
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.VariantSelectionChanged -= OnVariantSelectionChanged;
            viewModel.VariantSelectionChanged += OnVariantSelectionChanged;
            viewModel.ExtrasChanged -= OnExtrasChanged;
            viewModel.ExtrasChanged += OnExtrasChanged;
            RebuildRows(viewModel);
        }
    }

    protected override void OnDisappearing()
    {
        if (BindingContext is AlbumViewModel viewModel)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.VariantSelectionChanged -= OnVariantSelectionChanged;
            viewModel.ExtrasChanged -= OnExtrasChanged;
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
            while (removeAt < _rows.Count && _rows[removeAt].Kind == AlbumRowKind.Track)
                _rows.RemoveAt(removeAt);
        }
    }

    private void ToggleExtrasSection(AlbumRow row)
    {
        if (BindingContext is not AlbumViewModel viewModel) return;

        var headerIndex = _rows.IndexOf(row);
        var expand = !viewModel.IsExtrasSectionExpanded;
        viewModel.IsExtrasSectionExpanded = expand;

        if (headerIndex < 0)
        {
            RebuildRows(viewModel);
            return;
        }

        _rows[headerIndex] = AlbumRow.ForExtrasHeader(viewModel.DiscoveredExtras.Count, expand);

        if (expand)
        {
            var insertAt = headerIndex + 1;
            foreach (var extra in viewModel.DiscoveredExtras)
                _rows.Insert(insertAt++, AlbumRow.ForExtraItem(extra));
        }
        else
        {
            var removeAt = headerIndex + 1;
            while (removeAt < _rows.Count && _rows[removeAt].Kind == AlbumRowKind.ExtraFile)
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
                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.ProductBadgeText)}")
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.HasProductBadge)}"));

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
