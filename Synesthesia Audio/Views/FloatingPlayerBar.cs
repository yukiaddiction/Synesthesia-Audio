using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// Compact phone playback bar matching TransportDock's honest state contract:
/// 3-state subtitle badge, active work link with cover thumbnail, separated crimson Stop button, and automatic
/// vertical offset when sitting above GlassBottomNav on top-level tabs.
/// </summary>
public class FloatingPlayerBar : Border
{
    private readonly AudioService _audioService;
    private readonly SubtitleService? _subtitles;
    private readonly Button _ccButton;
    private readonly Button _loopButton;
    private bool _hooked;

    public FloatingPlayerBar(AudioService audioService, LibraryCacheService cacheService, bool aboveBottomNav = false)
    {
        _audioService = audioService;
        _subtitles = IPlatformApplication.Current?.Services?.GetService<SubtitleService>();

        AutomationId = "FloatingPlayerBar";
        VerticalOptions = LayoutOptions.End;
        Margin = aboveBottomNav ? AppLayout.FloatingPlayerMarginWithNav : AppLayout.FloatingPlayerMargin;
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius };
        Padding = new Thickness(12, 10);
        BindingContext = audioService;

        var transport = TransportControls.BuildButtons("Floating", AppLayout.SpacingSmall, playButtonSize: 38);

        var coverThumb = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 0,
            WidthRequest = 42,
            HeightRequest = 42,
            Padding = 0,
            BackgroundColor = AppColors.CoverPlaceholder,
            VerticalOptions = LayoutOptions.Center,
            Content = new Grid
            {
                Children =
                {
                    new Image { Aspect = Aspect.AspectFill }
                        .Bind(Image.SourceProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.CoverImagePath)}",
                            converter: CoverThumbnailConverter.Small),
                    CoverImageView.CreatePrivacyShield($"{nameof(AudioService.CurrentTrack)}.{nameof(Track.IsNsfw)}", compact: true)
                }
            }
        };

        var metadata = new VerticalStackLayout
        {
            Spacing = 1,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { FontSize = AppFontSizes.FloatingPlayerTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                    .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.Title)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                new HorizontalStackLayout
                {
                    Spacing = 6,
                    Children =
                    {
                        new Label { FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                            .Bind(Label.TextProperty, nameof(AudioService.QueuePositionText))
                            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.QueuePositionText), converter: EmptyStringToFalseConverter.Instance)
                            .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),

                        new Label { FontSize = AppFontSizes.DetailText }
                            .Bind(Label.TextProperty, nameof(AudioService.PlaybackProgressText))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

                        new ActivityIndicator { HeightRequest = 12, WidthRequest = 12 }
                            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                            .Bind(ActivityIndicator.IsRunningProperty, nameof(AudioService.IsBuffering))
                            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsBuffering))
                    }
                }
            }
        };

        _ccButton = GlassTheme.PillButton("CC \u2014", AppFontSizes.ButtonSmall, height: 30);
        _ccButton.Padding = new Thickness(8, 0);
        _ccButton.AutomationId = "FloatingSubtitlesButton";
        SemanticProperties.SetDescription(_ccButton, "Open synced subtitles and script");
        _ccButton.Clicked += async (_, _) =>
        {
            if (Shell.Current is not { } shell || shell.CurrentPage is SubtitleViewerPage) return;
            await NavigationGuard.RunAsync(() => shell.GoToAsync(nameof(SubtitleViewerPage)));
        };

        if (_subtitles != null)
        {
            _ccButton.Bind(Button.TextProperty, nameof(SubtitleService.SubtitleBadgeText), source: _subtitles);
            _ccButton.Bind(ToolTipProperties.TextProperty, nameof(SubtitleService.SubtitleButtonTooltip), source: _subtitles);
        }

        _loopButton = GlassTheme.PillButton(string.Empty, AppFontSizes.ButtonSmall, height: 30)
            .Bind(Button.TextProperty, nameof(AudioService.LoopModeText))
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleLoopCommand))
            .Invoke(b =>
            {
                b.Padding = new Thickness(8, 0);
                b.AutomationId = "LoopModeButton";
                SemanticProperties.SetDescription(b, "Toggle Loop Mode");
            });

        var stopButton = GlassTheme.DangerIconButton("\u2715", AppFontSizes.ButtonMedium, 30)
            .Bind(Button.CommandProperty, nameof(AudioService.StopCommand))
            .Invoke(b => b.AutomationId = "StopButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Stop Playback and clear queue"));

        var options = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                _ccButton,
                GlassTheme.IconButton("\uD83C\uDFAC", AppFontSizes.ButtonMedium, 30)
                    .Bind(Button.CommandProperty, nameof(AudioService.ToggleVideoVisibilityCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
                    .Invoke(b => b.AutomationId = "VideoToggleButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Toggle Video Overlay")),
                GlassTheme.IconButton("\u26F6", AppFontSizes.ButtonMedium, 30)
                    .Bind(Button.CommandProperty, nameof(AudioService.ToggleFullScreenCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
                    .Invoke(b => b.AutomationId = "FullScreenButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Toggle Full Screen")),
                _loopButton,
                stopButton
            }
        };

        var topRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star, Auto),
            ColumnSpacing = 10,
            Children =
            {
                coverThumb.Column(0),
                metadata.Column(1),
                transport.Column(2)
            }
        };

        var bottomRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 8,
            Children =
            {
                new WaveformSeekBar(audioService, "SeekSlider")
                    .Invoke(s => s.HeightRequest = 34)
                    .Column(0),
                options.Column(1)
            }
        };

        var mainContent = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto),
            RowSpacing = 2,
            Children =
            {
                topRow.Row(0),
                bottomRow.Row(1)
            }
        };

        if (_subtitles != null)
        {
            var liveCaption = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                Padding = new Thickness(10, 3),
                Margin = new Thickness(0, 0, 0, 4),
                IsVisible = false,
                Content = new Label
                {
                    FontSize = AppFontSizes.Caption,
                    FontAttributes = AppFonts.Bold,
                    HorizontalTextAlignment = TextAlignment.Center,
                    LineBreakMode = LineBreakMode.TailTruncation,
                    MaxLines = 1
                }
                .Bind(Label.TextProperty, nameof(SubtitleService.CurrentPrimaryCaption), source: _subtitles)
                .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
            }
            .GlassRecessed()
            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasLiveCaption), source: _subtitles);

            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Auto),
                Children = { liveCaption.Row(0), mainContent.Row(1) }
            };
        }
        else
        {
            Content = mainContent;
        }

        this.GlassPlayer();
        this.Bind(VisualElement.IsVisibleProperty, nameof(AudioService.CurrentTrack), converter: NotNullToTrueConverter.Instance);

        GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () =>
            {
                try
                {
                    var folderPath = audioService.CurrentAlbumFolderPath;
                    if (string.IsNullOrEmpty(folderPath)) return;
                    var work = cacheService?.GetWork(folderPath);
                    if (work != null)
                    {
                        if (work.IsNsfw)
                        {
                            var discreet = IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();
                            if (discreet?.IsR18LockedNow == true &&
                                !await discreet.EnsureR18UnlockedAsync("Authenticate to open this R-18 work"))
                                return;
                        }

                        if (Shell.Current?.CurrentPage is AlbumPage currentAlbum &&
                            currentAlbum.BindingContext is ViewModels.AlbumViewModel vm &&
                            string.Equals(vm.Album?.FolderPath, work.FolderPath, StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }

                        var shell = Shell.Current;
                        if (shell != null)
                        {
                            await NavigationGuard.RunAsync(() =>
                                shell.GoToAsync(nameof(AlbumPage), new Dictionary<string, object> { { "Album", work } }));
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"FloatingPlayerBar tap navigation failed: {ex.Message}");
                }
            })
        });

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        if (_hooked) return;
        if (_subtitles != null) _subtitles.PropertyChanged += OnSubtitlePropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;
        _hooked = true;
        RefreshDynamicPills();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        if (!_hooked) return;
        if (_subtitles != null) _subtitles.PropertyChanged -= OnSubtitlePropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _hooked = false;
    }

    private void OnSubtitlePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SubtitleService.HasTimedSubtitles) or nameof(SubtitleService.HasPlainScript))
            MainThread.BeginInvokeOnMainThread(RefreshDynamicPills);
    }

    private void OnAudioPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentLoopMode))
            MainThread.BeginInvokeOnMainThread(RefreshDynamicPills);
    }

    private void RefreshDynamicPills()
    {
        if (_subtitles != null)
        {
            _ccButton.GlassPill(accent: _subtitles.HasTimedSubtitles);
            _ccButton.Opacity = _subtitles.HasAnySubtitleOrScript ? 1.0 : 0.52;
        }

        _loopButton.GlassPill(accent: _audioService.CurrentLoopMode != LoopMode.None);
    }
}
