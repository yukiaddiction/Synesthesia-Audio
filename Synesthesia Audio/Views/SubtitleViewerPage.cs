using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

public sealed class SubtitleViewerPage : ContentPage
{
    private readonly SubtitleViewerViewModel _viewModel;
    private readonly CollectionView _cueList;

    public SubtitleViewerPage(SubtitleViewerViewModel viewModel, AudioService audioService, LibraryCacheService cacheService)
    {
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = "Subtitles & Script";
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Subtitles & Script", back: true);
        scaffold.TitleLabel.Bind(Label.TextProperty, nameof(SubtitleViewerViewModel.PageTitle));

        var infoRow = new HorizontalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center }
                    .Bind(Label.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.SelectedTrackLabel)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                GlassTheme.Chip(new Label { FontSize = AppFontSizes.Overline }
                    .Bind(Label.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.DetectedEncoding)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.DetectedEncoding)}", converter: EmptyStringToFalseConverter.Instance)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasAnySubtitleOrScript)}");

        var controlsWrap = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                BuildModePill("Dual", $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.IsDualMode)}", nameof(SubtitleViewerViewModel.SetDualModeCommand)),
                BuildModePill("EN", $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.IsEnglishOnlyMode)}", nameof(SubtitleViewerViewModel.SetEnglishModeCommand)),
                BuildModePill("JA", $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.IsJapaneseOnlyMode)}", nameof(SubtitleViewerViewModel.SetJapaneseModeCommand)),

                GlassTheme.PillButton("-0.5s", AppFontSizes.Caption, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.DecreaseOffsetCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("+0.0s", AppFontSizes.Caption, height: 28)
                    .Bind(Button.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.TimingOffsetLabel)}")
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.ResetOffsetCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("+0.5s", AppFontSizes.Caption, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.IncreaseOffsetCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("A-", AppFontSizes.Caption, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.DecreaseFontSizeCommand))
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("A+", AppFontSizes.Caption, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.IncreaseFontSizeCommand))
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("Auto-scroll: ON", AppFontSizes.Caption, height: 28)
                    .Bind(Button.TextProperty, nameof(SubtitleViewerViewModel.AutoScrollButtonText))
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.ToggleAutoScrollCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("Switch file", AppFontSizes.Caption, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.ChooseTrackCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleViewerViewModel.HasMultipleTrackOptions))
                    .Margin(new Thickness(3)),

                GlassTheme.PillButton("Translate EN", AppFontSizes.Caption, accent: true, height: 28)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.TranslateCuesCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.CanTranslateToEnglish)}")
                    .Margin(new Thickness(3))
            }
        };

        var toolbarCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(12, 10),
            Margin = new Thickness(16, 4, 16, 8),
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children = { infoRow, controlsWrap }
            }
        }.Glass();

        _cueList = new CollectionView
        {
            Margin = new Thickness(16, 0),
            SelectionMode = SelectionMode.None,
            Footer = new BoxView { HeightRequest = AppLayout.PlayerReserve, Color = Colors.Transparent },
            ItemTemplate = new DataTemplate(() => BuildCueRowTemplate(viewModel))
        }
        .Bind(CollectionView.ItemsSourceProperty, nameof(SubtitleViewerViewModel.CueRows))
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}");

        var plainScriptCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Margin = new Thickness(16, 0, 16, AppLayout.PlayerReserve),
            Padding = new Thickness(18),
            Content = new ScrollView
            {
                Content = new Label { LineHeight = 1.5 }
                    .Bind(Label.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.PlainScriptText)}")
                    .Bind(Label.FontSizeProperty, nameof(SubtitleViewerViewModel.PrimaryFontSize))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasPlainScript)}")
        .Glass(strong: true, elevated: true);

        var emptyState = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 440,
            Margin = new Thickness(24),
            Padding = new Thickness(24, 28),
            Content = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingMedium,
                Children =
                {
                    new Label { Text = "No subtitles or script for this scene", FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                    new Label { Text = "Place matching .lrc, .vtt, .srt, or .txt files beside the audio track (or in JP/ and EN/ subfolders) and Synesthesia Audio will sync them automatically.", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleViewerViewModel.ShowEmptyState))
        .Glass(strong: true, elevated: true);

        var loading = new ActivityIndicator
        {
            WidthRequest = 32,
            HeightRequest = 32,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.IsLoading)}")
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.IsLoading)}");

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Children =
            {
                toolbarCard.Row(0),
                new Grid { Children = { _cueList, plainScriptCard, emptyState, loading } }.Row(1)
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

    private static Button BuildModePill(string label, string activeBinding, string commandName)
    {
        var btn = GlassTheme.PillButton(label, AppFontSizes.Caption, height: 28)
            .Bind(Button.CommandProperty, commandName)
            .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
            .Margin(new Thickness(3));

        btn.Triggers.Add(new DataTrigger(typeof(Button))
        {
            Binding = new Binding(activeBinding),
            Value = true,
            Setters = { new Setter { Property = VisualElement.OpacityProperty, Value = 1.0 } }
        });
        btn.Triggers.Add(new DataTrigger(typeof(Button))
        {
            Binding = new Binding(activeBinding),
            Value = false,
            Setters = { new Setter { Property = VisualElement.OpacityProperty, Value = 0.55 } }
        });

        return btn;
    }

    private static View BuildCueRowTemplate(SubtitleViewerViewModel viewModel)
    {
        var timestamp = new Label
        {
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 3, 0, 0)
        }
        .Bind(Label.TextProperty, nameof(SubtitleCueRow.TimestampText))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        var primary = new Label { LineHeight = 1.35 }
            .Bind(Label.TextProperty, nameof(SubtitleCueRow.PrimaryText))
            .Bind(Label.FontSizeProperty, nameof(SubtitleViewerViewModel.PrimaryFontSize), source: viewModel)
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        primary.Triggers.Add(new DataTrigger(typeof(Label))
        {
            Binding = new Binding(nameof(SubtitleCueRow.IsActive)),
            Value = true,
            Setters = { new Setter { Property = Label.FontAttributesProperty, Value = FontAttributes.Bold } }
        });

        var secondary = new Label { LineHeight = 1.3 }
            .Bind(Label.TextProperty, nameof(SubtitleCueRow.SecondaryText))
            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleCueRow.HasSecondary))
            .Bind(Label.FontSizeProperty, nameof(SubtitleViewerViewModel.SecondaryFontSize), source: viewModel)
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var accentBar = new BoxView
        {
            WidthRequest = 3,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Fill,
            IsVisible = false
        }
        .AppThemeBinding(BoxView.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleCueRow.IsActive));

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 0,
            Margin = new Thickness(0, 3),
            Padding = new Thickness(12, 9),
            BackgroundColor = Colors.Transparent,
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Auto, Auto, Star),
                ColumnSpacing = 10,
                Children =
                {
                    accentBar.Column(0),
                    timestamp.Column(1),
                    new VerticalStackLayout
                    {
                        Spacing = 3,
                        Children = { primary, secondary }
                    }.Column(2)
                }
            }
        };

        card.Triggers.Add(new DataTrigger(typeof(Border))
        {
            Binding = new Binding(nameof(SubtitleCueRow.IsActive)),
            Value = true,
            Setters = { new Setter { Property = VisualElement.BackgroundColorProperty, Value = AppColors.ActiveBgDark } }
        });

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(SubtitleViewerViewModel.SeekToCueCommand), source: viewModel));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
        card.GestureRecognizers.Add(tap);

        return card;
    }

    private void OnScrollToCueRequested(object? sender, SubtitleCueRow row)
    {
        try
        {
            _cueList.ScrollTo(row, position: ScrollToPosition.Center, animate: true);
        }
        catch
        {
            // CollectionView may not have laid out yet on first appearance.
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ScrollToCueRequested -= OnScrollToCueRequested;
        _viewModel.ScrollToCueRequested += OnScrollToCueRequested;
        _viewModel.Attach();
    }

    protected override void OnDisappearing()
    {
        _viewModel.ScrollToCueRequested -= OnScrollToCueRequested;
        _viewModel.Detach();
        base.OnDisappearing();
    }
}
