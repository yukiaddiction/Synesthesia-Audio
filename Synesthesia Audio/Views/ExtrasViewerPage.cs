using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Core;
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
    private readonly AudioService _audioService;

    private readonly Button _imagesTabBtn;
    private readonly Button _textsTabBtn;
    private readonly Button _pdfsTabBtn;

    private readonly BoxView _imagesFooter;
    private readonly Grid _textsTab;
    private readonly Grid _pdfsTab;

    private readonly HorizontalStackLayout _textPillHost;
    private readonly ScrollView _textPillScroller;
    private readonly HorizontalStackLayout _pdfPillHost;
    private readonly ScrollView _pdfPillScroller;

    private readonly PdfViewportHandle _inlinePdfViewport;
    private readonly PdfViewportHandle _fullscreenPdfViewport;
    private readonly List<Slider> _pdfSliders = new();
    private bool _suppressSliderUpdates;
    private bool _isDraggingSlider;

    public ExtrasViewerPage(ExtrasViewerViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _viewModel = viewModel;
        _audioService = audioService;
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

        _imagesTabBtn = BuildTabButton(nameof(ExtrasViewerViewModel.ImagesTabText), 0);
        _textsTabBtn = BuildTabButton(nameof(ExtrasViewerViewModel.TextsTabText), 1);
        _pdfsTabBtn = BuildTabButton(nameof(ExtrasViewerViewModel.PdfsTabText), 2);

        var tabBar = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(3),
            Margin = new Thickness(12, 2, 12, 6),
            HorizontalOptions = LayoutOptions.Start,
            Content = new HorizontalStackLayout
            {
                Spacing = 2,
                Children = { _imagesTabBtn, _textsTabBtn, _pdfsTabBtn }
            }
        }.GlassRecessed();

        _imagesFooter = new BoxView { HeightRequest = 16, Color = Colors.Transparent };
        var imagesTab = BuildImagesTab(viewModel, _imagesFooter);
        _textsTab = BuildTextsTab(viewModel, out _textPillHost, out _textPillScroller);
        _pdfsTab = BuildPdfsTab(viewModel, out _pdfPillHost, out _pdfPillScroller, out _inlinePdfViewport);
        var lightbox = BuildLightbox(viewModel);
        var pdfFullscreen = BuildPdfFullscreenOverlay(viewModel, out _fullscreenPdfViewport);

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
                new Grid { Children = { imagesTab, _textsTab, _pdfsTab, loading } }.Row(1)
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
        scaffold.AddTopOverlay(lightbox);
        scaffold.AddTopOverlay(pdfFullscreen);
        Content = scaffold;

        UpdateTabButtonStyles();
        UpdateBottomReserve();
    }

    private Button BuildTabButton(string textBinding, int tabIndex)
    {
        var btn = GlassTheme.PillButton(string.Empty, AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, textBinding);
        btn.Clicked += (_, _) => _viewModel.SelectTabCommand.Execute(tabIndex);
        return btn;
    }

    private void UpdateTabButtonStyles()
    {
        ApplyTabStyle(_imagesTabBtn, _viewModel.ActiveTab == 0);
        ApplyTabStyle(_textsTabBtn, _viewModel.ActiveTab == 1);
        ApplyTabStyle(_pdfsTabBtn, _viewModel.ActiveTab == 2);
    }

    private static void ApplyTabStyle(Button button, bool active)
    {
        button.GlassPill(accent: active);
        button.Opacity = active ? 1.0 : 0.78;
    }

    private void UpdateBottomReserve()
    {
        var hasPlayer = _audioService.CurrentTrack != null;
        var bottom = hasPlayer ? AppLayout.PlayerReserve : 12;
        _imagesFooter.HeightRequest = hasPlayer ? AppLayout.PlayerReserve : 16;
        _textsTab.Padding = new Thickness(12, 0, 12, bottom);
        _pdfsTab.Padding = new Thickness(12, 0, 12, bottom);
    }

    private View BuildImagesTab(ExtrasViewerViewModel viewModel, BoxView footer)
    {
        return new CollectionView
        {
            Margin = new Thickness(12, 0),
            ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical) { HorizontalItemSpacing = 8, VerticalItemSpacing = 8 },
            SelectionMode = SelectionMode.None,
            EmptyView = new Label { Text = "No bundled images found in this work.", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 32) }
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            Footer = footer,
            ItemTemplate = new DataTemplate(() =>
            {
                var image = new Image { Aspect = Aspect.AspectFill, HeightRequest = 140, InputTransparent = true }
                    .Bind(Image.SourceProperty, nameof(ExtraFileItem.LocalPath));

                var shield = new Grid
                {
                    IsVisible = false,
                    InputTransparent = true,
                    Children =
                    {
                        new Label { Text = "\uD83D\uDEE1 DISCREET", FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true }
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
                    Padding = new Thickness(8, 6),
                    InputTransparent = true
                }
                .Bind(Label.TextProperty, nameof(ExtraFileItem.FileName))
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

                var card = new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                    Padding = 0,
                    Content = new Grid
                    {
                        InputTransparent = true,
                        RowDefinitions = Rows.Define(140, Auto),
                        Children =
                        {
                            new Grid { BackgroundColor = AppColors.CoverPlaceholder, InputTransparent = true, Children = { image, shield } }.Row(0),
                            caption.Row(1)
                        }
                    }
                }.Glass();

                var tap = new TapGestureRecognizer();
                tap.Tapped += (sender, _) =>
                {
                    if ((sender as BindableObject)?.BindingContext is ExtraFileItem item)
                        viewModel.OpenImageCommand.Execute(item);
                };
                card.GestureRecognizers.Add(tap);
                return card;
            })
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(ExtrasViewerViewModel.Images))
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsImagesTabActive));
    }

    private Grid BuildTextsTab(ExtrasViewerViewModel viewModel, out HorizontalStackLayout pillHost, out ScrollView pillScroller)
    {
        pillHost = new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center
        };

        pillScroller = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            HeightRequest = 38,
            Content = pillHost
        };

        var chooseTextBtn = GlassTheme.PillButton(string.Empty, AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.TextFileCounterText))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ChooseTextFileCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasMultipleTexts))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Choose script file from list");
                SemanticProperties.SetDescription(b, "Choose script file from list");
            });

        var pickerBar = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 6,
            Children =
            {
                chooseTextBtn.Column(0),
                pillScroller.Column(1)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActiveText));

        var toolbar = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = Columns.Define(Star, Auto),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveTextTitle))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                            .Column(0),
                        GlassTheme.Chip(new Label { FontSize = AppFontSizes.Overline }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActiveTextEncoding))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                            .Column(1)
                    }
                },
                new FlexLayout
                {
                    Wrap = FlexWrap.Wrap,
                    Direction = FlexDirection.Row,
                    AlignItems = FlexAlignItems.Center,
                    Children =
                    {
                        GlassTheme.PillButton("A-", AppFontSizes.Caption, height: 28)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.DecreaseFontSizeCommand))
                            .Margin(new Thickness(0, 0, 6, 0)),
                        GlassTheme.PillButton("A+", AppFontSizes.Caption, height: 28)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.IncreaseFontSizeCommand))
                            .Margin(new Thickness(0, 0, 6, 0)),
                        GlassTheme.PillButton("Translate EN", AppFontSizes.Caption, accent: true, height: 28)
                            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.TranslateToggleText))
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ToggleTranslateTextCommand))
                            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.IsTranslatingText), converter: InvertedBoolConverter.Instance)
                    }
                }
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
            Padding = new Thickness(12, 0, 12, 12),
            RowDefinitions = Rows.Define(Auto, Auto, Star),
            RowSpacing = 6,
            Children =
            {
                pickerBar.Row(0),
                toolbar.Row(1),
                new Grid { Children = { readerCard, empty } }.Row(2)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsTextsTabActive));
    }

    private Grid BuildPdfsTab(
        ExtrasViewerViewModel viewModel,
        out HorizontalStackLayout pillHost,
        out ScrollView pillScroller,
        out PdfViewportHandle viewport)
    {
        pillHost = new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center
        };

        pillScroller = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            HeightRequest = 38,
            Content = pillHost
        };

        var choosePdfBtn = GlassTheme.PillButton(string.Empty, AppFontSizes.Caption, height: 32)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfFileCounterText))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ChoosePdfFileCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasMultiplePdfs))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Choose PDF file from list");
                SemanticProperties.SetDescription(b, "Choose PDF file from list");
            });

        var pickerBar = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 6,
            Children =
            {
                choosePdfBtn.Column(0),
                pillScroller.Column(1)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf));

        var zoomOutBtn = GlassTheme.PillButton("\u2212", AppFontSizes.BodyBold, height: 30)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ZoomOutPdfCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.CanZoomOutPdf))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Zoom out");
                SemanticProperties.SetDescription(b, "Zoom out");
            });

        var zoomLabelBtn = GlassTheme.PillButton("100%", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfZoomLabel))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ResetPdfZoomCommand))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Reset zoom to fit");
                SemanticProperties.SetDescription(b, "Reset zoom to 100 percent");
            });

        var zoomInBtn = GlassTheme.PillButton("+", AppFontSizes.BodyBold, height: 30)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ZoomInPdfCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.CanZoomInPdf))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Zoom in");
                SemanticProperties.SetDescription(b, "Zoom in");
            });

        var directionBtn = GlassTheme.PillButton("LTR", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfDirectionLabel))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.TogglePdfDirectionCommand))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                ToolTipProperties.SetText(b, "Toggle swipe reading direction (LTR / RTL)");
                SemanticProperties.SetDescription(b, "Toggle left to right or right to left swipe direction");
            });

        var fullscreenBtn = GlassTheme.IconButton("\u26F6", AppFontSizes.BodyBold, 30)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.TogglePdfFullscreenCommand))
            .Invoke(b =>
            {
                ToolTipProperties.SetText(b, "Fullscreen reader");
                SemanticProperties.SetDescription(b, "Open fullscreen PDF reader");
            });

        var externalBtn = GlassTheme.IconButton("\u2197", AppFontSizes.BodyBold, 30)
            .GlassPill(accent: true)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.OpenActivePdfExternallyCommand))
            .Invoke(b =>
            {
                ToolTipProperties.SetText(b, "Open PDF externally");
                SemanticProperties.SetDescription(b, "Open PDF in external app");
            });

        var zoomCapsule = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(3),
            Content = new HorizontalStackLayout
            {
                Spacing = 2,
                VerticalOptions = LayoutOptions.Center,
                Children = { zoomOutBtn, zoomLabelBtn, zoomInBtn }
            }
        }.GlassRecessed();

        var actionBar = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 6,
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 8,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { zoomCapsule, directionBtn }
                }.Column(0),
                new HorizontalStackLayout
                {
                    Spacing = 6,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { fullscreenBtn, externalBtn }
                }.Column(1)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf));

        viewport = CreatePdfViewport(isFullscreen: false);

        var pageSurface = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(4),
            Content = viewport.Root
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

        var navDock = BuildPdfNavDock()
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasActivePdf));

        return new Grid
        {
            Padding = new Thickness(12, 0, 12, 12),
            RowDefinitions = Rows.Define(Auto, Auto, Star, Auto),
            RowSpacing = 6,
            Children =
            {
                pickerBar.Row(0),
                actionBar.Row(1),
                new Grid { Children = { pageSurface, empty } }.Row(2),
                navDock.Row(3)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfsTabActive));
    }

    private PdfViewportHandle CreatePdfViewport(bool isFullscreen)
    {
        var image = new Image
        {
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(Image.SourceProperty, nameof(ExtrasViewerViewModel.ActivePdfPageSource));

        var gestureHost = new Grid
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Children = { image }
        };

        var scrollView = new ScrollView
        {
            Orientation = ScrollOrientation.Both,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Default,
            VerticalScrollBarVisibility = ScrollBarVisibility.Default,
            Content = gestureHost
        };

        var handle = new PdfViewportHandle(scrollView, image);

        scrollView.SizeChanged += (_, _) => UpdateSinglePdfViewport(handle);

        var pinch = new PinchGestureRecognizer();
        double pinchStartZoom = 1.0;
        double pinchPendingZoom = 1.0;
        pinch.PinchUpdated += (_, e) =>
        {
            switch (e.Status)
            {
                case GestureStatus.Started:
                    pinchStartZoom = _viewModel.PdfZoom;
                    pinchPendingZoom = pinchStartZoom;
                    break;
                case GestureStatus.Running:
                    pinchPendingZoom = PdfReaderState.ClampZoom(pinchStartZoom * e.Scale);
                    image.Scale = pinchPendingZoom / Math.Max(0.01, pinchStartZoom);
                    break;
                case GestureStatus.Completed:
                case GestureStatus.Canceled:
                    image.Scale = 1.0;
                    _ = _viewModel.SetPdfZoomAsync(pinchPendingZoom);
                    break;
            }
        };
        gestureHost.GestureRecognizers.Add(pinch);

        var doubleTap = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        doubleTap.Tapped += (_, _) => _viewModel.ToggleDoubleTapPdfZoomCommand.Execute(null);
        gestureHost.GestureRecognizers.Add(doubleTap);

        if (isFullscreen)
        {
            var singleTap = new TapGestureRecognizer { NumberOfTapsRequired = 1 };
            singleTap.Tapped += (_, _) => _viewModel.TogglePdfFullscreenChromeCommand.Execute(null);
            gestureHost.GestureRecognizers.Add(singleTap);
        }

        var swipeLeft = new SwipeGestureRecognizer { Direction = SwipeDirection.Left };
        swipeLeft.Swiped += (_, _) => _ = _viewModel.HandlePdfSwipeAsync(swipedLeft: true);
        gestureHost.GestureRecognizers.Add(swipeLeft);

        var swipeRight = new SwipeGestureRecognizer { Direction = SwipeDirection.Right };
        swipeRight.Swiped += (_, _) => _ = _viewModel.HandlePdfSwipeAsync(swipedLeft: false);
        gestureHost.GestureRecognizers.Add(swipeRight);

        var shield = new Grid
        {
            IsVisible = false,
            Children =
            {
                new Label
                {
                    Text = "\uD83D\uDEE1 Discreet Mode \u2014 tap Reveal artwork in the bar to view this booklet",
                    FontSize = AppFontSizes.Body,
                    HorizontalTextAlignment = TextAlignment.Center,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center,
                    Margin = new Thickness(24)
                }
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
            }
        }
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.SurfaceLight, AppColors.SurfaceAltDark)
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsContentMasked));

        var spinner = new ActivityIndicator
        {
            WidthRequest = 28,
            HeightRequest = 28,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, nameof(ExtrasViewerViewModel.IsRenderingPdf))
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsRenderingPdf));

        var panModeBanner = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(12, 5),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12, 10, 12, 0),
            InputTransparent = true,
            IsVisible = false,
            Content = new Label
            {
                FontSize = AppFontSizes.Overline,
                FontAttributes = AppFonts.Bold,
                TextColor = AppColors.TextPrimaryDark
            }
            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.PdfPanModeHint))
        }
        .GlassDeep()
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfZoomed));

        handle.Root = new Grid
        {
            Children = { scrollView, panModeBanner, shield, spinner }
        };

        return handle;
    }

    private Border BuildPdfNavDock()
    {
        var slider = new Slider
        {
            Minimum = 1,
            Maximum = 2,
            Value = 1,
            Margin = new Thickness(4, 0, 4, 2)
        }
        .AppThemeBinding(Slider.MinimumTrackColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .AppThemeBinding(Slider.ThumbColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(Slider.MaximumProperty, nameof(ExtrasViewerViewModel.PdfPageSliderMax))
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasMultiplePdfPages));

        slider.DragStarted += (_, _) => _isDraggingSlider = true;
        slider.DragCompleted += (_, _) =>
        {
            _isDraggingSlider = false;
            var target = (int)Math.Round(slider.Value);
            _ = _viewModel.GoToPdfPageAsync(target);
        };
        slider.ValueChanged += (_, e) =>
        {
            if (_suppressSliderUpdates || _isDraggingSlider) return;
            var target = (int)Math.Round(e.NewValue);
            if (target != _viewModel.PdfPageNumber)
                _ = _viewModel.GoToPdfPageAsync(target);
        };
        _pdfSliders.Add(slider);

        var prevBtn = GlassTheme.PillButton("\u2190 Prev", AppFontSizes.Caption, height: 36)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.PreviousPdfPageCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.CanGoPreviousPdfPage))
            .Invoke(b => b.Padding = new Thickness(14, 0));

        var pageJumpBtn = GlassTheme.PillButton(string.Empty, AppFontSizes.BodyBold, height: 36)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfPageLabel))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.PromptJumpToPdfPageCommand))
            .Invoke(b =>
            {
                b.HorizontalOptions = LayoutOptions.Center;
                b.Padding = new Thickness(14, 0);
                ToolTipProperties.SetText(b, "Tap to jump to a specific page");
                SemanticProperties.SetDescription(b, "Current page indicator, tap to jump to a page");
            });

        var nextBtn = GlassTheme.PillButton("Next \u2192", AppFontSizes.Caption, height: 36)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.NextPdfPageCommand))
            .Bind(VisualElement.IsEnabledProperty, nameof(ExtrasViewerViewModel.CanGoNextPdfPage))
            .Invoke(b => b.Padding = new Thickness(14, 0));

        var buttonsRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star, Auto),
            ColumnSpacing = 8,
            Children =
            {
                prevBtn.Column(0),
                pageJumpBtn.Column(1),
                nextBtn.Column(2)
            }
        };

        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(10, 6),
            Content = new VerticalStackLayout
            {
                Spacing = 2,
                Children = { slider, buttonsRow }
            }
        }.Glass();
    }

    private Grid BuildPdfFullscreenOverlay(ExtrasViewerViewModel viewModel, out PdfViewportHandle viewport)
    {
        viewport = CreatePdfViewport(isFullscreen: true);

        var fileSwitchBtn = GlassTheme.PillButton(string.Empty, AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfFileCounterText))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ChoosePdfFileCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.HasMultiplePdfs))
            .Invoke(b => b.Padding = new Thickness(10, 0));

        var zoomBtn = GlassTheme.PillButton("100%", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfZoomLabel))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ToggleDoubleTapPdfZoomCommand))
            .Invoke(b => b.Padding = new Thickness(10, 0));

        var dirBtn = GlassTheme.PillButton("LTR", AppFontSizes.Caption, height: 30)
            .Bind(Button.TextProperty, nameof(ExtrasViewerViewModel.PdfDirectionLabel))
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.TogglePdfDirectionCommand))
            .Invoke(b => b.Padding = new Thickness(10, 0));

        var extBtn = GlassTheme.IconButton("\u2197", AppFontSizes.BodyBold, 30)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.OpenActivePdfExternallyCommand))
            .Invoke(b => ToolTipProperties.SetText(b, "Open externally"));

        var closeBtn = GlassTheme.PillButton("Close", AppFontSizes.Caption, accent: true, height: 30)
            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.ClosePdfFullscreenCommand))
            .Invoke(b => b.Padding = new Thickness(12, 0));

        var topBar = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassBarRadius },
            Margin = new Thickness(12, 12, 12, 0),
            Padding = new Thickness(12, 8),
            VerticalOptions = LayoutOptions.Start,
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = Columns.Define(Star, Auto),
                        ColumnSpacing = 8,
                        Children =
                        {
                            new Label
                            {
                                FontSize = AppFontSizes.BodyBold,
                                FontAttributes = AppFonts.Bold,
                                TextColor = Colors.White,
                                LineBreakMode = LineBreakMode.TailTruncation,
                                VerticalOptions = LayoutOptions.Center
                            }
                            .Bind(Label.TextProperty, nameof(ExtrasViewerViewModel.ActivePdfTitle))
                            .Column(0),
                            closeBtn.Column(1)
                        }
                    },
                    new HorizontalStackLayout
                    {
                        Spacing = 6,
                        Children = { fileSwitchBtn, zoomBtn, dirBtn, extBtn }
                    }
                }
            }
        }
        .GlassDeep()
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfFullscreenChromeVisible));

        var bottomBar = BuildPdfNavDock()
            .Invoke(b =>
            {
                b.VerticalOptions = LayoutOptions.End;
                b.Margin = new Thickness(12, 0, 12, 16);
            })
            .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfFullscreenChromeVisible));

        return new Grid
        {
            BackgroundColor = Color.FromArgb("#F20B1C2B"),
            Children =
            {
                viewport.Root,
                topBar,
                bottomBar
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(ExtrasViewerViewModel.IsPdfFullscreen));
    }

    private static View BuildLightbox(ExtrasViewerViewModel viewModel)
    {
        var image = new Image { Aspect = Aspect.AspectFit }
            .Bind(Image.SourceProperty, nameof(ExtrasViewerViewModel.ActiveImageSource));

        var topBar = new Grid
        {
            Padding = new Thickness(16, 12),
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 8,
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
                    Spacing = 6,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        GlassTheme.IconButton("\u2197", AppFontSizes.BodyBold, 32)
                            .Bind(Button.CommandProperty, nameof(ExtrasViewerViewModel.OpenActiveImageExternallyCommand))
                            .Invoke(b =>
                            {
                                ToolTipProperties.SetText(b, "Open externally");
                                SemanticProperties.SetDescription(b, "Open image externally");
                            }),
                        GlassTheme.PillButton("Close", AppFontSizes.Caption, accent: true, height: 32)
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

    private void RebuildAllFilePickers()
    {
        RebuildFilePills(
            _textPillHost,
            _textPillScroller,
            _viewModel.Texts,
            _viewModel.ActiveTextItem,
            item => _viewModel.OpenTextCommand.Execute(item));

        RebuildFilePills(
            _pdfPillHost,
            _pdfPillScroller,
            _viewModel.Pdfs,
            _viewModel.ActivePdfItem,
            item => _viewModel.OpenPdfCommand.Execute(item));
    }

    private static void RebuildFilePills(
        HorizontalStackLayout host,
        ScrollView scroller,
        IReadOnlyList<ExtraFileItem> items,
        ExtraFileItem? active,
        Action<ExtraFileItem> onSelect)
    {
        host.Children.Clear();
        Button? activeButton = null;

        foreach (var item in items)
        {
            var isActive = active != null &&
                string.Equals(item.FilePath, active.FilePath, StringComparison.OrdinalIgnoreCase);

            var btn = GlassTheme.PillButton(item.FileName, AppFontSizes.Caption, accent: isActive, height: 32);
            btn.Padding = new Thickness(12, 0);
            btn.LineBreakMode = LineBreakMode.TailTruncation;
            btn.MaximumWidthRequest = 240;

            var captured = item;
            btn.Clicked += (_, _) => onSelect(captured);
            host.Children.Add(btn);

            if (isActive)
                activeButton = btn;
        }

        if (activeButton != null)
            _ = scroller.ScrollToAsync(activeButton, ScrollToPosition.MakeVisible, animated: false);
    }

    private void UpdatePdfViewports()
    {
        UpdateSinglePdfViewport(_inlinePdfViewport);
        UpdateSinglePdfViewport(_fullscreenPdfViewport);
    }

    private void UpdateSinglePdfViewport(PdfViewportHandle handle)
    {
        var vw = handle.ScrollView.Width;
        var vh = handle.ScrollView.Height;
        if (vw <= 0 || vh <= 0) return;

        var size = PdfReaderState.ComputeDisplaySize(vw, vh, _viewModel.PdfPageAspectRatio, _viewModel.PdfZoom);
        if (size.Width <= 0 || size.Height <= 0) return;

        handle.Image.WidthRequest = size.Width;
        handle.Image.HeightRequest = size.Height;

        if (_viewModel.PdfZoom <= PdfReaderState.MinZoom + 0.01)
            _ = handle.ScrollView.ScrollToAsync(0, 0, animated: false);
    }

    private void SyncSlidersFromViewModel()
    {
        if (_isDraggingSlider) return;
        _suppressSliderUpdates = true;
        try
        {
            var target = Math.Max(1, _viewModel.PdfPageNumber);
            foreach (var slider in _pdfSliders)
            {
                if (Math.Abs(slider.Value - target) > 0.01)
                    slider.Value = Math.Min(slider.Maximum, target);
            }
        }
        finally
        {
            _suppressSliderUpdates = false;
        }
    }

    private void OnViewModelFilePickersChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(RebuildAllFilePickers);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExtrasViewerViewModel.ActiveTab))
        {
            UpdateTabButtonStyles();
        }
        else if (e.PropertyName is nameof(ExtrasViewerViewModel.PdfZoom)
                 or nameof(ExtrasViewerViewModel.PdfPageAspectRatio)
                 or nameof(ExtrasViewerViewModel.IsPdfFullscreen))
        {
            UpdatePdfViewports();
        }
        else if (e.PropertyName is nameof(ExtrasViewerViewModel.PdfPageNumber)
                 or nameof(ExtrasViewerViewModel.PdfPageCount))
        {
            SyncSlidersFromViewModel();
        }
    }

    private void OnAudioPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(UpdateBottomReserve);
    }

    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.IsPdfFullscreen)
        {
            _viewModel.ClosePdfFullscreenCommand.Execute(null);
            return true;
        }

        if (_viewModel.IsLightboxVisible)
        {
            _viewModel.CloseLightboxCommand.Execute(null);
            return true;
        }

        return base.OnBackButtonPressed();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        _viewModel.FilePickersChanged -= OnViewModelFilePickersChanged;
        _viewModel.FilePickersChanged += OnViewModelFilePickersChanged;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;

        UpdateBottomReserve();
        await _viewModel.InitializeAsync();
        UpdateTabButtonStyles();
        RebuildAllFilePickers();
        SyncSlidersFromViewModel();
        UpdatePdfViewports();
    }

    protected override void OnDisappearing()
    {
        _viewModel.FilePickersChanged -= OnViewModelFilePickersChanged;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _viewModel.Cleanup();
        base.OnDisappearing();
    }

    private sealed class PdfViewportHandle
    {
        public PdfViewportHandle(ScrollView scrollView, Image image)
        {
            ScrollView = scrollView;
            Image = image;
        }

        public ScrollView ScrollView { get; }
        public Image Image { get; }
        public Grid Root { get; set; } = null!;
    }
}
