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

public sealed class ExtrasViewerPage : ContentPage
{
    private readonly ExtrasViewerViewModel _viewModel;

    public ExtrasViewerPage(ExtrasViewerViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = "Bundled Extras";
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Bundled Extras", back: true);
        scaffold.TitleLabel.Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.Title));

        var revealBtn = GlassTheme.PillButton("Reveal artwork", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.RevealButtonText))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ToggleRevealCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsContentMasked));
        scaffold.Actions.Add(revealBtn);

        var tabBar = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            Margin = new Thickness(16, 4, 16, 8),
            Children =
            {
                BuildTabButton(nameof(ExtrasViewerViewModel.ImagesTabText), 0, nameof(ExtrasViewerViewModel.IsImagesTabActive)),
                BuildTabButton(nameof(ExtrasViewerViewModel.TextsTabText), 1, nameof(ExtrasViewerViewModel.IsTextsTabActive)),
                BuildTabButton(nameof(ExtrasViewerViewModel.PdfsTabText), 2, nameof(ExtrasViewerViewModel.IsPdfsTabActive))
            }
        };

        var imagesTab = BuildImagesTab(viewModel);
        var textsTab = BuildTextsTab(viewModel);
        var pdfsTab = BuildPdfsTab(viewModel);
        var lightbox = BuildLightbox(viewModel);

        var loading = new ActivityIndicator
        {
            WidthRequest = 32,
            HeightRequest = 32,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, nameof(ExtrasViewerViewModel.IsBusy))
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsBusy));

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Children =
            {
                tabBar.Row(0),
                new Grid { Children = { imagesTab, textsTab, pdfsTab, loading } }.Row(1)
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
        scaffold.AddOverlay(lightbox);
        Content = scaffold;
    }

    private Button BuildTabButton(string textBinding, int tabIndex, string activeBinding)
    {
        var btn = GlassTheme.PillButton(string.Empty, AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, textBinding)
            .Invoke(b => b.Clicked += (_, _) => _viewModel.SelectTabCommand.Execute(tabIndex));

        btn.Triggers.Add(new DataTrigger(typeof(Button))
        {
            Binding = new Binding(activeBinding),
            Value = true,
            Setters =
            {
                new Setter { Property = VisualElement.OpacityProperty, Value = 1.0 }
            }
        });
        btn.Triggers.Add(new DataTrigger(typeof(Button))
        {
            Binding = new Binding(activeBinding),
            Value = false,
            Setters =
            {
                new Setter { Property = VisualElement.OpacityProperty, Value = 0.65 }
            }
        });
        return btn;
    }

    private static View BuildImagesTab(ExtrasViewerViewModel viewModel)
    {
        return new CollectionView
        {
            Margin = new Thickness(12, 0),
            ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical) { HorizontalItemSpacing = 8, VerticalItemSpacing = 8 },
            SelectionMode = SelectionMode.None,
            EmptyView = new Label { Text = "No bundled images found in this work.", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 32) }
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            Footer = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent },
            ItemTemplate = new DataTemplate(() =>
            {
                var image = new Image { Aspect = Aspect.AspectFill, HeightRequest = 140 }
                    .Bind(Image.SourceProperty, nameof(ExtraFileItem.LocalPath));

                var shield = new Grid
                {
                    IsVisible = false,
                    InputTransparent = true,
                    Children =
                    {
                        new Label { Text = "\uD83D\uDEE1 DISCREET", FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }
                .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.SurfaceLight, AppColors.SurfaceAltDark)
                .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsContentMasked), source: viewModel);

                var caption = new Label
                {
                    FontSize = AppFontSizes.Caption,
                    LineBreakMode = LineBreakMode.TailTruncation,
                    MaxLines = 1,
                    Padding = new Thickness(8, 6)
                }
                .Bind(Label.TextProperty, nameof(ExtraFileItem.FileName))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

                var card = new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                    Padding = 0,
                    Content = new Grid
                    {
                        RowDefinitions = Rows.Define(140, Auto),
                        Children =
                        {
                            new Grid { BackgroundColor = AppColors.CoverPlaceholder, Children = { image, shield } }.Row(0),
                            caption.Row(1)
                        }
                    }
                }.Glass();

                var tap = new TapGestureRecognizer();
                tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(ExtrasViewerViewModel.OpenImageCommand), source: viewModel));
                tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
                card.GestureRecognizers.Add(tap);
                return card;
            })
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(ExtrasViewerViewModel.Images))
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsImagesTabActive));
    }

    private static View BuildTextsTab(ExtrasViewerViewModel viewModel)
    {
        var pickerStrip = new CollectionView
        {
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Horizontal) { ItemSpacing = 8 },
            HeightRequest = 40,
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var chip = new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
                    Padding = new Thickness(12, 6),
                    Content = new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, VerticalOptions = LayoutOptions.Center }
                        .Bind(Label.TextProperty, nameof(ExtraFileItem.FileName))
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                }.Glass();

                var tap = new TapGestureRecognizer();
                tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(ExtrasViewerViewModel.OpenTextCommand), source: viewModel));
                tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
                chip.GestureRecognizers.Add(tap);
                return chip;
            })
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(ExtrasViewerViewModel.Texts));

        var toolbar = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 8,
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 8,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveTextTitle))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                        GlassTheme.Chip(new Label { FontSize = AppFontSizes.Overline }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveTextEncoding))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    }
                }.Column(0),

                new HorizontalStackLayout
                {
                    Spacing = 6,
                    Children =
                    {
                        GlassTheme.PillButton("A-", AppFontSizes.Caption, height: 28)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.DecreaseFontSizeCommand)),
                        GlassTheme.PillButton("A+", AppFontSizes.Caption, height: 28)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.IncreaseFontSizeCommand)),
                        GlassTheme.PillButton("Translate EN", AppFontSizes.Caption, accent: true, height: 28)
                            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.TranslateToggleText))
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ToggleTranslateTextCommand))
                            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.IsTranslatingText), converter: InvertedBoolConverter.Instance)
                    }
                }.Column(1)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActiveText));

        var readerCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(16),
            Content = new ScrollView
            {
                Content = new Label { LineHeight = 1.45 }
                    .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveTextContent))
                    .Bind(Label.FontSizeProperty, nameof(ExtrasViewerViewModel.TextFontSize))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActiveText))
        .Glass(strong: true, elevated: true);

        var empty = new Label
        {
            Text = "No text scripts or liner notes found in this work.",
            FontSize = AppFontSizes.Body,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActiveText), converter: InvertedBoolConverter.Instance)
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        return new Grid
        {
            Padding = new Thickness(16, 0, 16, AppLayout.PlayerReserve),
            RowDefinitions = Rows.Define(Auto, Auto, Star),
            RowSpacing = 8,
            Children =
            {
                pickerStrip.Row(0),
                toolbar.Row(1),
                new Grid { Children = { readerCard, empty } }.Row(2)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsTextsTabActive));
    }

    private static View BuildPdfsTab(ExtrasViewerViewModel viewModel)
    {
        var pickerStrip = new CollectionView
        {
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Horizontal) { ItemSpacing = 8 },
            HeightRequest = 40,
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var chip = new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
                    Padding = new Thickness(12, 6),
                    Content = new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, VerticalOptions = LayoutOptions.Center }
                        .Bind(Label.TextProperty, nameof(ExtraFileItem.FileName))
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                }.Glass();

                var tap = new TapGestureRecognizer();
                tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(ExtrasViewerViewModel.OpenPdfCommand), source: viewModel));
                tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
                chip.GestureRecognizers.Add(tap);
                return chip;
            })
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(ExtrasViewerViewModel.Pdfs));

        var controls = new HorizontalStackLayout
        {
            Spacing = 8,
            HorizontalOptions = LayoutOptions.Center,
            Children =
            {
                GlassTheme.PillButton("\u2190 Prev", AppFontSizes.Caption, height: 30)
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.PreviousPdfPageCommand)),
                new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, VerticalOptions = LayoutOptions.Center }
                    .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.PdfPageLabel))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                GlassTheme.PillButton("Next \u2192", AppFontSizes.Caption, height: 30)
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.NextPdfPageCommand)),
                GlassTheme.PillButton("1.0x", AppFontSizes.Caption, height: 30)
                    .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfZoomLabel))
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.CyclePdfZoomCommand)),
                GlassTheme.PillButton("Open externally", AppFontSizes.Caption, accent: true, height: 30)
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.OpenActivePdfExternallyCommand))
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf));

        var pdfImage = new Image { Aspect = Aspect.AspectFit }
            .Bind(Image.SourceProperty, nameof(ExtrasViewerViewModel.ActivePdfPageSource));

        var shield = new Grid
        {
            IsVisible = false,
            Children =
            {
                new Label { Text = "\uD83D\uDEE1 Discreet Mode — tap Reveal artwork in the bar to view this booklet", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(24) }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
            }
        }
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.SurfaceLight, AppColors.SurfaceAltDark)
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsContentMasked));

        var pageSurface = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(8),
            Content = new Grid
            {
                Children =
                {
                    new ScrollView { Orientation = ScrollOrientation.Both, Content = pdfImage },
                    shield,
                    new ActivityIndicator { WidthRequest = 28, HeightRequest = 28, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
                        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                        .Bind(ActivityIndicator.IsRunningProperty, nameof(ExtrasViewerViewModel.IsRenderingPdf))
                        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsRenderingPdf))
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf))
        .Glass(strong: true, elevated: true);

        var empty = new Label
        {
            Text = "No PDF booklets found in this work.",
            FontSize = AppFontSizes.Body,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf), converter: InvertedBoolConverter.Instance)
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        return new Grid
        {
            Padding = new Thickness(16, 0, 16, AppLayout.PlayerReserve),
            RowDefinitions = Rows.Define(Auto, Auto, Star),
            RowSpacing = 8,
            Children =
            {
                pickerStrip.Row(0),
                controls.Row(1),
                new Grid { Children = { pageSurface, empty } }.Row(2)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfsTabActive));
    }

    private static View BuildLightbox(ExtrasViewerViewModel viewModel)
    {
        var image = new Image { Aspect = Aspect.AspectFit }
            .Bind(Image.SourceProperty, nameof(ExtrasViewerViewModel.ActiveImageSource));

        var topBar = new Grid
        {
            Padding = new Thickness(16, 12),
            ColumnDefinitions = Columns.Define(Star, Auto),
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 2,
                    Children =
                    {
                        new Label { FontSize = AppFontSizes.BodyBold, TextColor = Colors.White, LineBreakMode = LineBreakMode.TailTruncation }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveImageTitle)),
                        new Label { FontSize = AppFontSizes.Caption, TextColor = AppColors.CoverBadgeText }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveImageCounter))
                    }
                }.Column(0),

                new HorizontalStackLayout
                {
                    Spacing = 8,
                    Children =
                    {
                        GlassTheme.PillButton("Open externally", AppFontSizes.Caption, height: 30)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.OpenActiveImageExternallyCommand)),
                        GlassTheme.PillButton("Close", AppFontSizes.Caption, accent: true, height: 30)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.CloseLightboxCommand))
                    }
                }.Column(1)
            }
        };

        var navBar = new HorizontalStackLayout
        {
            Spacing = 14,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 20),
            Children =
            {
                GlassTheme.PillButton("\u2190 Previous", AppFontSizes.Body, height: 36)
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.PreviousImageCommand)),
                GlassTheme.PillButton("Next \u2192", AppFontSizes.Body, height: 36)
                    .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.NextImageCommand))
            }
        };

        return new Grid
        {
            BackgroundColor = Color.FromArgb("#E60B1C2B"),
            RowDefinitions = Rows.Define(Auto, Star, Auto),
            Children =
            {
                topBar.Row(0),
                image.Row(1),
                navBar.Row(2)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsLightboxVisible));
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
