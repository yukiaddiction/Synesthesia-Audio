using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Markup;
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

/// <summary>
/// Responsive Work Detail screen:
/// - Desktop (>=1000px): Pinned left Jacket & Controls column (AlbumMetaWidth) + independent virtualized Scenes column.
/// - Phone (<1000px): Single virtualized scroll keeping Jacket in CollectionView.Header (avoids Android nested scroll bugs).
/// Clearly separates flat read-only credits from interactive controls (Listening Status, Playback, Work Tools, Variants).
/// </summary>
public class AlbumPage : ContentPage
{
    private readonly AudioService _audioService;
    private readonly ObservableCollection<AlbumRow> _rows = new();
    private readonly VerticalStackLayout _variantHost;
    private readonly VerticalStackLayout _metaColumnContent;
    private readonly VerticalStackLayout _compactHeaderHost;
    private readonly ScrollView _leftMetaScroll;
    private readonly Grid _splitGrid;
    private readonly BoxView _listFooter;
    private readonly GlassScaffold _scaffold;

    public AlbumPage(AlbumViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _audioService = audioService;
        BindingContext = viewModel;
        Shell.SetNavBarIsVisible(this, false);

        var loading = new ActivityIndicator
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            HeightRequest = 40,
            WidthRequest = 40
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, nameof(AlbumViewModel.Album), converter: NotNullToFalseConverter.Instance)
        .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.Album), converter: NotNullToFalseConverter.Instance);

        var hero = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            StrokeThickness = 0,
            HeightRequest = 240,
            Padding = 0,
            Content = BuildHeroCover()
        };

        // Flat read-only badges for product ID and release date (distinct from interactive pills).
        var idRow = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.ProductBadgeText)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.HasProductBadge)}")
                    .Margin(new Thickness(0, 0, 6, 4)),

                GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.ReleaseDate)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.ReleaseDate)}", converter: EmptyStringToFalseConverter.Instance)
                    .Margin(new Thickness(0, 0, 6, 4)),

                GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline }
                    .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.AgeRating)}", converter: AgeRatingLabelConverter.Instance)
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    .Margin(new Thickness(0, 0, 0, 4))
            }
        };

        // Passive read-only credits grouped inside one recessed well.
        var genreFlow = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Margin = new Thickness(0, 6, 0, 0)
        }
        .Bind(BindableLayout.ItemsSourceProperty, nameof(AlbumViewModel.GenreTags))
        .ItemTemplate(new DataTemplate(() =>
            GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline }
                .Bind(Label.TextProperty, ".")
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
            .Margin(new Thickness(0, 0, 5, 5))));

        var creditsWell = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(12, 10),
            Content = new VerticalStackLayout
            {
                Spacing = 5,
                Children =
                {
                    StaticCreditRow("CAST", $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.VA)}"),
                    StaticCreditRow("CIRCLE", $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Circle)}"),
                    StaticCreditRow("SERIES", $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Series)}"),
                    genreFlow
                }
            }
        }.GlassRecessed();

        // Interactive Listening Status control — clearly separated from static credits with a pill button + cycle glyph.
        var statusRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 8,
            Children =
            {
                new Label
                {
                    Text = "Listening status",
                    FontSize = AppFontSizes.Caption,
                    FontAttributes = AppFonts.Bold,
                    VerticalOptions = LayoutOptions.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark).Column(0),

                GlassTheme.PillButton("Unplayed", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(AlbumViewModel.PlayStatusText), stringFormat: "\u25CF  {0}  \u21BB")
                    .Bind(Button.CommandProperty, nameof(AlbumViewModel.CyclePlayStatusCommand))
                    .Invoke(b =>
                    {
                        b.Padding = new Thickness(12, 0);
                        ToolTipProperties.SetText(b, "Tap to cycle Unplayed / In progress / Completed");
                        SemanticProperties.SetDescription(b, "Cycle listening status");
                    })
                    .Column(1)
            }
        };

        // Group A: Primary Playback Actions
        var playPrimaryButton = GlassTheme.PillButton("\u25B7  Play all scenes", AppFontSizes.BodyBold, accent: true, height: 42)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.PrimaryPlayButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.PlayPrimaryCommand))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);
        ToolTipProperties.SetText(playPrimaryButton, "Resume or start this work");
        SemanticProperties.SetDescription(playPrimaryButton, "Play or resume work");

        var fromStartButton = GlassTheme.PillButton("\u21BA  Start from Scene 01", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.PlayAllCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.HasResumePoint))
            .Invoke(b =>
            {
                b.HorizontalOptions = LayoutOptions.Fill;
                SemanticProperties.SetDescription(b, "Play work from the first scene");
            });

        // Group B: Work Tools (separated from Playback; honest cooldown & local-romanization scope note)
        var editButton = GlassTheme.PillButton("\u270E Edit info", AppFontSizes.Caption, height: 34)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.OpenEditDialogCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(AlbumViewModel.IsBusy), converter: InvertedBoolConverter.Instance)
            .Invoke(b =>
            {
                b.HorizontalOptions = LayoutOptions.Fill;
                ToolTipProperties.SetText(b, "Edit this work's cached metadata");
                SemanticProperties.SetDescription(b, "Edit album metadata");
            });

        var translateButton = GlassTheme.PillButton("Translate", AppFontSizes.Caption, height: 34)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.TranslateButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.TranslateCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(AlbumViewModel.CanTranslate))
            .Invoke(b =>
            {
                b.HorizontalOptions = LayoutOptions.Fill;
                ToolTipProperties.SetText(b, "Translate titles and scenes to English (VA & circle names stay local)");
                SemanticProperties.SetDescription(b, "Translate album metadata to English");
            });

        var cancelTranslateButton = GlassTheme.PillButton("Cancel translation", AppFontSizes.Caption, height: 32)
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.CancelTranslateCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsBusy))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);

        var extrasButton = GlassTheme.PillButton("Extras", AppFontSizes.Caption, height: 34)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.ExtrasButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.OpenExtrasCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.HasExtras))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);

        var toolsRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = AppLayout.SpacingLarge,
            Children = { editButton.Column(0), translateButton.Column(1) }
        };

        var translationNote = new Label
        {
            FontSize = AppFontSizes.Overline,
            LineBreakMode = LineBreakMode.WordWrap
        }
        .Bind(Label.TextProperty, nameof(AlbumViewModel.TranslationScopeNote))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var metaSheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(16),
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    hero,
                    idRow,
                    new VerticalStackLayout
                    {
                        Spacing = 3,
                        Children =
                        {
                            new Label { FontSize = AppFontSizes.SectionTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.WordWrap }
                                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Title)}")
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                            new Label { FontSize = AppFontSizes.Body, LineBreakMode = LineBreakMode.WordWrap }
                                .Bind(Label.TextProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.TranslatedTitle)}")
                                .Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.TranslatedTitle)}", converter: EmptyStringToFalseConverter.Instance)
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                        }
                    },
                    creditsWell,
                    statusRow,
                    GlassTheme.HairlineHorizontal(new Thickness(0, 2)),
                    new VerticalStackLayout
                    {
                        Spacing = 8,
                        Children = { playPrimaryButton, fromStartButton, extrasButton }
                    },
                    GlassTheme.HairlineHorizontal(new Thickness(0, 2)),
                    new VerticalStackLayout
                    {
                        Spacing = 8,
                        Children =
                        {
                            GlassTheme.SectionLabel("WORK TOOLS").Invoke(l => l.Margin = new Thickness(0)),
                            toolsRow,
                            cancelTranslateButton,
                            translationNote
                        }
                    }
                }
            }
        }.Glass(strong: true, elevated: true);

        _metaColumnContent = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingLarge,
            Children = { metaSheet }
        };

        // Scenes header card with Variant Switcher directly attached to the scene list it filters.
        _variantHost = new VerticalStackLayout
        {
            Spacing = 6,
            IsVisible = false
        };

        var scenesHeaderCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassBarRadius },
            Padding = new Thickness(14, 12),
            Margin = new Thickness(0, 0, 0, 8),
            Content = new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = Columns.Define(Star, Auto),
                        Children =
                        {
                            GlassTheme.SectionLabel("SCENES").Invoke(l => l.Margin = new Thickness(0)).Column(0),
                            GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold }
                                .Bind(Label.TextProperty, nameof(AlbumViewModel.SceneCountText))
                                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                            .Column(1)
                        }
                    },
                    _variantHost
                }
            }
        }.Glass();

        _compactHeaderHost = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingSection,
            Padding = new Thickness(0, 4, 0, 0),
            Children =
            {
                _metaColumnContent,
                scenesHeaderCard
            }
        };

        _listFooter = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent };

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
            Header = _compactHeaderHost,
            Footer = _listFooter
        };

        _leftMetaScroll = new ScrollView
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Never,
            IsVisible = false
        };

        _splitGrid = new Grid
        {
            Padding = new Thickness(16, 4, 16, 0),
            ColumnDefinitions = Columns.Define(new GridLength(0), Star),
            ColumnSpacing = 0,
            Children =
            {
                _leftMetaScroll.Column(0),
                trackList.Column(1)
            }
        };

        _scaffold = new GlassScaffold("Work", back: true);
        _scaffold.TitleLabel.SetBinding(Label.TextProperty, new Binding($"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Title)}")
        {
            FallbackValue = "Work",
            TargetNullValue = "Work"
        });
        _scaffold.SubtitleLabel.SetBinding(Label.TextProperty, new Binding($"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Circle)}"));
        _scaffold.SubtitleLabel.Bind(VisualElement.IsVisibleProperty, $"{nameof(AlbumViewModel.Album)}.{nameof(WorkMetadata.Circle)}", converter: EmptyStringToFalseConverter.Instance);

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService, aboveBottomNav: false) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        _scaffold.LayoutModeChanged += (_, wide) =>
        {
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;
            ApplyResponsiveLayout(wide);
            UpdateBottomReserves();
        };

        _scaffold.SetBody(new Grid { Children = { _splitGrid, loading } });
        _scaffold.AddOverlay(compactPlayerHost);
        _scaffold.AddOverlay(dockHost);

        Content = _scaffold;
        UpdateBottomReserves();
    }

    private void ApplyResponsiveLayout(bool wide)
    {
        if (wide)
        {
            if (_compactHeaderHost.Children.Contains(_metaColumnContent))
                _compactHeaderHost.Children.Remove(_metaColumnContent);
            _leftMetaScroll.Content = _metaColumnContent;
            _leftMetaScroll.IsVisible = true;
            _splitGrid.ColumnDefinitions[0].Width = new GridLength(AppBreakpoints.AlbumMetaWidth);
            _splitGrid.ColumnSpacing = AppLayout.SpacingSection;
        }
        else
        {
            _leftMetaScroll.IsVisible = false;
            _leftMetaScroll.Content = null;
            if (!_compactHeaderHost.Children.Contains(_metaColumnContent))
                _compactHeaderHost.Children.Insert(0, _metaColumnContent);
            _splitGrid.ColumnDefinitions[0].Width = new GridLength(0);
            _splitGrid.ColumnSpacing = 0;
        }
    }

    private void UpdateBottomReserves()
    {
        var hasPlayer = _audioService.CurrentTrack != null;
        var reserve = _scaffold.IsWide
            ? (hasPlayer ? AppLayout.PlayerReserveDesktop : 20)
            : (hasPlayer ? AppLayout.PlayerReserve : 20);

        _listFooter.HeightRequest = reserve;
        _leftMetaScroll.Padding = new Thickness(0, 0, 0, reserve);
    }

    private static Grid StaticCreditRow(string role, string valuePath)
    {
        var row = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 10,
            Children =
            {
                new Label
                {
                    Text = role,
                    FontSize = AppFontSizes.Overline,
                    FontAttributes = AppFonts.Bold,
                    CharacterSpacing = 1.2,
                    WidthRequest = 54,
                    VerticalOptions = LayoutOptions.Start
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark).Column(0),

                new Label
                {
                    FontSize = AppFontSizes.DetailText,
                    LineBreakMode = LineBreakMode.WordWrap
                }
                .Bind(Label.TextProperty, valuePath)
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                .Column(1)
            }
        };

        row.Bind(VisualElement.IsVisibleProperty, valuePath, converter: EmptyStringToFalseConverter.Instance);
        return row;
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

        var flow = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center
        };

        if (plan.HasFormatVariants)
            flow.Children.Add(BuildVariantCapsule("FORMAT", plan.Formats, viewModel.SelectedFormat, viewModel.ShowAllFolders, viewModel.SelectFormat));

        if (plan.HasEditionVariants)
            flow.Children.Add(BuildVariantCapsule("EDITION", plan.Editions, viewModel.SelectedEdition, viewModel.ShowAllFolders, viewModel.SelectEdition));

        var allBtn = GlassTheme.PillButton(
            viewModel.ShowAllFolders ? "\u2713 All folders" : "Show all folders",
            AppFontSizes.Caption,
            accent: viewModel.ShowAllFolders,
            height: 30);
        allBtn.Padding = new Thickness(12, 0);
        allBtn.Margin = new Thickness(0, 0, 0, 4);
        allBtn.Clicked += (_, _) => viewModel.ToggleShowAllFolders();
        flow.Children.Add(allBtn);

        _variantHost.Children.Add(flow);
    }

    private static View BuildVariantCapsule(string label, IReadOnlyList<string> options, string? selected, bool showAll, Action<string> onSelect)
    {
        var items = options.Select(opt => (opt, opt, (Action)(() => onSelect(opt)))).ToArray();
        var seg = new GlassSegmentedControl(26, items);
        seg.SetActive(showAll ? null : selected);

        return new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 10, 4),
            Children =
            {
                new Label
                {
                    Text = label,
                    FontSize = AppFontSizes.Overline,
                    FontAttributes = AppFonts.Bold,
                    CharacterSpacing = 1.2,
                    VerticalOptions = LayoutOptions.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
                seg
            }
        };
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

    private void OnAudioPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(UpdateBottomReserves);
    }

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

        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;
        UpdateBottomReserves();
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

        _audioService.PropertyChanged -= OnAudioPropertyChanged;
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

        cover.Children.Add(new Border
        {
            StrokeThickness = 0,
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 90,
            InputTransparent = true,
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
            Padding = new Thickness(8, 3),
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(10),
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
            Padding = new Thickness(8, 3),
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(10),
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

        // Temporary artwork reveal sits directly on the cover surface it unmasks.
        var revealCoverPill = GlassTheme.PillButton("Reveal cover", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(AlbumViewModel.RevealCoverButtonText))
            .Bind(Button.CommandProperty, nameof(AlbumViewModel.ToggleRevealCoverCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumViewModel.IsCoverMaskedByPolicy))
            .Invoke(b =>
            {
                b.Padding = new Thickness(12, 0);
                b.HorizontalOptions = LayoutOptions.End;
                b.VerticalOptions = LayoutOptions.End;
                b.Margin = new Thickness(10);
                SemanticProperties.SetDescription(b, "Temporarily reveal or hide cover artwork");
            });

        cover.Children.Add(revealCoverPill);

        return cover;
    }
}
