using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// Centered listening reader for synced subtitles (.lrc/.vtt/.srt) and unsynced plain scripts (.txt).
/// Groups related controls into joined capsules (Display Mode, Sync Offset, Typography) and explicitly
/// signals when sync/seek controls are unavailable on unsynced plain text scripts.
/// </summary>
public sealed class SubtitleViewerPage : ContentPage
{
    private readonly SubtitleViewerViewModel _viewModel;
    private readonly CollectionView _cueList;
    private readonly GlassSegmentedControl _modeSegment;
    private readonly Border _offsetCapsule;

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

                GlassTheme.MetaTag(new Label { FontSize = AppFontSizes.Overline }
                    .Bind(Label.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.DetectedEncoding)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.DetectedEncoding)}", converter: EmptyStringToFalseConverter.Instance),

                GlassTheme.MetaTag("Unsynced TXT")
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasPlainScript)}")
            }
        }
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasAnySubtitleOrScript)}");

        _modeSegment = new GlassSegmentedControl(
            28,
            ("Dual", "Dual", () => viewModel.SetDualModeCommand.Execute(null)),
            ("EN", "EN", () => viewModel.SetEnglishModeCommand.Execute(null)),
            ("JA", "JA", () => viewModel.SetJapaneseModeCommand.Execute(null)));

        // Joined timing offset capsule (explicitly disabled on plain text scripts).
        _offsetCapsule = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(3),
            Content = new HorizontalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    BuildCapsuleButton("\u22120.5s", nameof(SubtitleViewerViewModel.DecreaseOffsetCommand)),
                    BuildCapsuleButton("+0.0s", nameof(SubtitleViewerViewModel.ResetOffsetCommand))
                        .Bind(Button.TextProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.TimingOffsetLabel)}"),
                    BuildCapsuleButton("+0.5s", nameof(SubtitleViewerViewModel.IncreaseOffsetCommand))
                }
            }
        }.GlassRecessed();

        // Joined font size capsule.
        var fontCapsule = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(3),
            Content = new HorizontalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    BuildCapsuleButton("A\u2212", nameof(SubtitleViewerViewModel.DecreaseFontSizeCommand)),
                    BuildCapsuleButton("A+", nameof(SubtitleViewerViewModel.IncreaseFontSizeCommand))
                }
            }
        }.GlassRecessed();

        var controlsWrap = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                _modeSegment.Margin(new Thickness(0, 0, 8, 6)),
                _offsetCapsule.Margin(new Thickness(0, 0, 8, 6)),
                fontCapsule.Margin(new Thickness(0, 0, 8, 6)),

                GlassTheme.PillButton("Auto-scroll: ON", AppFontSizes.Caption, height: 32)
                    .Bind(Button.TextProperty, nameof(SubtitleViewerViewModel.AutoScrollButtonText))
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.ToggleAutoScrollCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasTimedSubtitles)}")
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 8, 6)),

                GlassTheme.PillButton("Switch file", AppFontSizes.Caption, height: 32)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.ChooseTrackCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleViewerViewModel.HasMultipleTrackOptions))
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 8, 6)),

                GlassTheme.PillButton("Translate EN", AppFontSizes.Caption, accent: true, height: 32)
                    .Bind(Button.CommandProperty, nameof(SubtitleViewerViewModel.TranslateCuesCommand))
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.CanTranslateToEnglish)}")
                    .Invoke(b => b.Padding = new Thickness(12, 0))
                    .Margin(new Thickness(0, 0, 0, 6))
            }
        };

        var plainScriptNote = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(10, 6),
            Content = new Label
            {
                Text = "Plain text script (.txt) has no timestamps \u2014 tap-to-seek and sync offset are unavailable. Scroll manually as you listen.",
                FontSize = AppFontSizes.Overline,
                LineBreakMode = LineBreakMode.WordWrap
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
        }
        .GlassRecessed()
        .Bind(VisualElement.IsVisibleProperty, $"{nameof(SubtitleViewerViewModel.Subtitles)}.{nameof(SubtitleService.HasPlainScript)}");

        var toolbarCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(14, 12),
            Margin = new Thickness(16, 4, 16, 8),
            MaximumWidthRequest = AppBreakpoints.ReaderMaxWidth,
            HorizontalOptions = LayoutOptions.Fill,
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { infoRow, controlsWrap, plainScriptNote }
            }
        }.Glass();

        _cueList = new CollectionView
        {
            Margin = new Thickness(16, 0),
            MaximumWidthRequest = AppBreakpoints.ReaderMaxWidth,
            HorizontalOptions = LayoutOptions.Fill,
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
            MaximumWidthRequest = AppBreakpoints.ReaderMaxWidth,
            HorizontalOptions = LayoutOptions.Fill,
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
            MaximumWidthRequest = 460,
            Margin = new Thickness(24),
            Padding = new Thickness(24, 28),
            Content = new VerticalStackLayout
            {
                Spacing = AppLayout.SpacingMedium,
                Children =
                {
                    new Label { Text = "No subtitles or script for this scene", FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                    new Label { Text = "Place matching .lrc, .vtt, .srt, or .txt files beside the audio track (or in JP/ and EN/ subfolders) to sync or read along. Automatic speech transcription is not built in.", FontSize = AppFontSizes.Body, HorizontalTextAlignment = TextAlignment.Center }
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

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService, aboveBottomNav: false) } };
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

        SyncToolbarCapsules();
    }

    private static Button BuildCapsuleButton(string label, string commandPath)
    {
        return new Button
        {
            Text = label,
            FontSize = AppFontSizes.Caption,
            FontAttributes = AppFonts.Bold,
            HeightRequest = 28,
            MinimumHeightRequest = 28,
            MinimumWidthRequest = 0,
            Padding = new Thickness(10, 0),
            CornerRadius = 14,
            BorderWidth = 0,
            BackgroundColor = Colors.Transparent
        }
        .Bind(Button.CommandProperty, commandPath)
        .AppThemeBinding(Button.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
    }

    private void SyncToolbarCapsules()
    {
        var subs = _viewModel.Subtitles;
        var hasTimed = subs.HasTimedSubtitles;

        _modeSegment.SetAllEnabled(hasTimed);
        _modeSegment.SetActive(hasTimed ? subs.DisplayMode switch
        {
            SubtitleDisplayMode.EnglishOnly => "EN",
            SubtitleDisplayMode.JapaneseOnly => "JA",
            _ => "Dual"
        } : null);

        _offsetCapsule.IsEnabled = hasTimed;
        _offsetCapsule.Opacity = hasTimed ? 1.0 : 0.45;
        if (_offsetCapsule.Content is HorizontalStackLayout stack)
        {
            foreach (var child in stack.Children)
            {
                if (child is VisualElement ve) ve.IsEnabled = hasTimed;
            }
        }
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

        var primary = new Label { LineHeight = 1.4 }
            .Bind(Label.TextProperty, nameof(SubtitleCueRow.PrimaryText))
            .Bind(Label.FontSizeProperty, nameof(SubtitleViewerViewModel.PrimaryFontSize), source: viewModel)
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        primary.Triggers.Add(new DataTrigger(typeof(Label))
        {
            Binding = new Binding(nameof(SubtitleCueRow.IsActive)),
            Value = true,
            Setters = { new Setter { Property = Label.FontAttributesProperty, Value = FontAttributes.Bold } }
        });

        var secondary = new Label { LineHeight = 1.35 }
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

        // Theme-aware active tint overlay behind the row (fixes light-mode ActiveBgDark contrast bug).
        var activeBg = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            InputTransparent = true,
            IsVisible = false
        }
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassTintLight, AppColors.GlassTintDark)
        .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleCueRow.IsActive));

        var contentGrid = new Grid
        {
            Padding = new Thickness(12, 9),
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
        };

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Margin = new Thickness(0, 3),
            Padding = 0,
            Content = new Grid { Children = { activeBg, contentGrid } }
        }.GlassSoft();

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(SubtitleViewerViewModel.SeekToCueCommand), source: viewModel));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, ".");
        card.GestureRecognizers.Add(tap);

        return card;
    }

    private void OnSubtitlesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SubtitleService.DisplayMode) or nameof(SubtitleService.HasTimedSubtitles) or nameof(SubtitleService.HasPlainScript))
            MainThread.BeginInvokeOnMainThread(SyncToolbarCapsules);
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
        _viewModel.Subtitles.PropertyChanged -= OnSubtitlesPropertyChanged;
        _viewModel.Subtitles.PropertyChanged += OnSubtitlesPropertyChanged;
        _viewModel.Attach();
        SyncToolbarCapsules();
    }

    protected override void OnDisappearing()
    {
        _viewModel.ScrollToCueRequested -= OnScrollToCueRequested;
        _viewModel.Subtitles.PropertyChanged -= OnSubtitlesPropertyChanged;
        _viewModel.Detach();
        base.OnDisappearing();
    }
}
