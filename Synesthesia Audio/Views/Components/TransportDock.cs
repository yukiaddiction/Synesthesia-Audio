using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Desktop persistent playback dock divided into 3 clear zones:
/// A) Clickable Active Work Link (with OS redaction state),
/// B) Transport & Waveform Timeline,
/// C) Companion & Output Controls (3-state honest CC/TXT button, video controls, loop, volume pair, separated Stop).
/// </summary>
public sealed class TransportDock : Border
{
    private readonly AudioService _audioService;
    private readonly SubtitleService? _subtitles;
    private readonly Button _ccButton;
    private readonly Button _loopButton;
    private bool _hooked;

    public TransportDock(AudioService audioService, LibraryCacheService? cacheService = null)
    {
        _audioService = audioService;
        _subtitles = IPlatformApplication.Current?.Services?.GetService<SubtitleService>();
        var discreet = IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();

        AutomationId = "TransportDock";
        VerticalOptions = LayoutOptions.End;
        Margin = new Thickness(16, 0, 16, 12);
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius };
        Padding = new Thickness(14, 10);
        BindingContext = audioService;

        var buffering = new ActivityIndicator
        {
            WidthRequest = 18,
            HeightRequest = 18,
            VerticalOptions = LayoutOptions.Center
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(ActivityIndicator.IsRunningProperty, nameof(AudioService.IsBuffering))
        .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsBuffering));

        var redactedTag = new Label
        {
            Text = "\u00B7 \uD83D\uDEE1 OS Redacted",
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            VerticalOptions = LayoutOptions.Center,
            IsVisible = false
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        if (discreet != null)
            redactedTag.Bind(VisualElement.IsVisibleProperty, nameof(DiscreetModeService.IsDiscreetModeEnabled), source: discreet);

        var queueRow = new HorizontalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label
                {
                    FontSize = AppFontSizes.Overline,
                    FontAttributes = AppFonts.Bold,
                    CharacterSpacing = 1.2,
                    LineBreakMode = LineBreakMode.TailTruncation,
                    MaxLines = 1
                }
                .Bind(Label.TextProperty, nameof(AudioService.QueuePositionText))
                .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.QueuePositionText), converter: EmptyStringToFalseConverter.Instance)
                .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),
                redactedTag
            }
        };

        var titleRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 4,
            Children =
            {
                new Label { FontSize = AppFontSizes.FloatingPlayerTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                    .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.Title)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                    .Column(0),
                new Label { Text = "\u2197", FontSize = AppFontSizes.Caption, VerticalOptions = LayoutOptions.Center, Opacity = 0.65 }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    .Column(1)
            }
        };

        var nowPlaying = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star, Auto),
            ColumnSpacing = AppLayout.SpacingLarge,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
                    StrokeThickness = 0,
                    WidthRequest = 50,
                    HeightRequest = 50,
                    Padding = 0,
                    BackgroundColor = AppColors.CoverPlaceholder,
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
                }.Column(0),

                new VerticalStackLayout
                {
                    Spacing = 1,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        queueRow,
                        titleRow,
                        new Label
                        {
                            FontSize = AppFontSizes.Overline,
                            FontAttributes = AppFonts.Bold,
                            CharacterSpacing = 0.6,
                            LineBreakMode = LineBreakMode.TailTruncation,
                            MaxLines = 1
                        }
                        .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", stringFormat: "CV \u00B7 {0}")
                        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", converter: EmptyStringToFalseConverter.Instance)
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark)
                    }
                }.Column(1),

                buffering.Column(2)
            }
        };

        if (cacheService != null)
        {
            ToolTipProperties.SetText(nowPlaying, "Open active work");
            SemanticProperties.SetHint(nowPlaying, "Opens the work currently playing");
            nowPlaying.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(async () =>
                {
                    try
                    {
                        var folderPath = audioService.CurrentAlbumFolderPath;
                        if (string.IsNullOrEmpty(folderPath)) return;
                        var work = cacheService.GetWork(folderPath);
                        if (work == null) return;
                        if (work.IsNsfw && discreet?.IsR18LockedNow == true &&
                            !await discreet.EnsureR18UnlockedAsync("Authenticate to open this R-18 work"))
                            return;

                        var shell = Shell.Current;
                        if (shell == null) return;
                        if (shell.CurrentPage is AlbumPage currentAlbum &&
                            currentAlbum.BindingContext is ViewModels.AlbumViewModel vm &&
                            string.Equals(vm.Album?.FolderPath, work.FolderPath, StringComparison.OrdinalIgnoreCase))
                            return;

                        await NavigationGuard.RunAsync(() =>
                            shell.GoToAsync(nameof(AlbumPage), new Dictionary<string, object> { { "Album", work } }));
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"TransportDock tap navigation failed: {ex.Message}");
                    }
                })
            });
        }

        var transportButtons = TransportControls.BuildButtons("Dock", AppLayout.SpacingLarge, playButtonSize: 38);
        var timeLabel = new Label
        {
            FontSize = AppFontSizes.DetailText,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(8, 0, 0, 0)
        }
        .Bind(Label.TextProperty, nameof(AudioService.PlaybackProgressText))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var transportRow = new HorizontalStackLayout
        {
            Spacing = 2,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Children = { transportButtons, timeLabel }
        };

        var seek = new WaveformSeekBar(audioService, "DockSeekSlider");

        _ccButton = GlassTheme.PillButton("CC \u2014", AppFontSizes.ButtonSmall, height: 32);
        _ccButton.Padding = new Thickness(10, 0);
        _ccButton.AutomationId = "DockSubtitlesButton";
        SemanticProperties.SetDescription(_ccButton, "Open synced subtitles and script");
        _ccButton.Clicked += async (_, _) =>
        {
            if (Shell.Current is not { } shell) return;
            if (shell.CurrentPage is SubtitleViewerPage) return;
            await NavigationGuard.RunAsync(() => shell.GoToAsync(nameof(SubtitleViewerPage)));
        };

        if (_subtitles != null)
        {
            _ccButton.Bind(Button.TextProperty, nameof(SubtitleService.SubtitleBadgeText), source: _subtitles);
            _ccButton.Bind(ToolTipProperties.TextProperty, nameof(SubtitleService.SubtitleButtonTooltip), source: _subtitles);
        }

        var videoToggle = GlassTheme.IconButton("\uD83C\uDFAC", AppFontSizes.ButtonMedium, 32)
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleVideoVisibilityCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
            .Invoke(b => b.AutomationId = "DockVideoToggleButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Toggle video overlay"));

        var fullScreen = GlassTheme.IconButton("\u26F6", AppFontSizes.ButtonMedium, 32)
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleFullScreenCommand))
            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
            .Invoke(b => b.AutomationId = "DockFullScreenButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Toggle full screen"));

        _loopButton = GlassTheme.PillButton(string.Empty, AppFontSizes.ButtonSmall, height: 32)
            .Bind(Button.TextProperty, nameof(AudioService.LoopModeText))
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleLoopCommand))
            .Invoke(b =>
            {
                b.Padding = new Thickness(10, 0);
                b.AutomationId = "DockLoopButton";
                SemanticProperties.SetDescription(b, "Toggle loop mode");
                ToolTipProperties.SetText(b, "Cycle repeat mode (Off / One / All)");
            });

        var mute = GlassTheme.IconButton(string.Empty, AppFontSizes.ButtonMedium, 32)
            .Bind(Button.TextProperty, nameof(AudioService.VolumeIcon))
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleMuteCommand))
            .Invoke(b => b.AutomationId = "DockMuteButton");
        ToolTipProperties.SetText(mute, "Mute");
        SemanticProperties.SetDescription(mute, "Mute");

        var volumeSlider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            WidthRequest = 86,
            HeightRequest = 26,
            VerticalOptions = LayoutOptions.Center,
            AutomationId = "DockVolumeSlider"
        }
        .AppThemeBinding(Slider.ThumbColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(Slider.ValueProperty, nameof(AudioService.Volume), BindingMode.TwoWay)
        .AppThemeBinding(Slider.MinimumTrackColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .AppThemeBinding(Slider.MaximumTrackColorProperty, AppColors.GlassStrokeEdgeLight, AppColors.GlassStrokeEdgeDark);
        ToolTipProperties.SetText(volumeSlider, "Volume");
        SemanticProperties.SetDescription(volumeSlider, "Volume");

        // Destructive styling + hairline separation makes Stop (clears queue) unmistakable from Pause.
        var stop = GlassTheme.DangerIconButton("\u2715", AppFontSizes.ButtonLarge, 32)
            .Bind(Button.CommandProperty, nameof(AudioService.StopCommand))
            .Invoke(b => b.AutomationId = "DockStopButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Stop playback and clear queue"));
        ToolTipProperties.SetText(stop, "Stop playback & clear queue");

        var companionZone = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                GlassTheme.HairlineVertical(26, new Thickness(2, 0, 6, 0)),
                _ccButton,
                videoToggle,
                fullScreen,
                _loopButton,
                GlassTheme.HairlineVertical(22),
                mute,
                volumeSlider,
                GlassTheme.HairlineVertical(22),
                stop
            }
        };

        var mainRow = new Grid
        {
            ColumnDefinitions = Columns.Define(new GridLength(0.9, GridUnitType.Star), new GridLength(1.1, GridUnitType.Star), Auto),
            ColumnSpacing = AppLayout.SpacingLarge,
            Children =
            {
                nowPlaying.Column(0),
                new Grid
                {
                    RowDefinitions = Rows.Define(Auto, Auto),
                    Children = { transportRow.Row(0), seek.Row(1) }
                }.Column(1),
                companionZone.Column(2)
            }
        };

        if (_subtitles != null)
        {
            var liveCaption = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                Padding = new Thickness(12, 4),
                Margin = new Thickness(0, 0, 0, 6),
                IsVisible = false,
                Content = new VerticalStackLayout
                {
                    Spacing = 1,
                    Children =
                    {
                        new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                            .Bind(Label.TextProperty, nameof(SubtitleService.CurrentPrimaryCaption), source: _subtitles)
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                        new Label { FontSize = AppFontSizes.Overline, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                            .Bind(Label.TextProperty, nameof(SubtitleService.CurrentSecondaryCaption), source: _subtitles)
                            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasSecondaryCaption), source: _subtitles)
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }
            }
            .GlassRecessed()
            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasLiveCaption), source: _subtitles);

            liveCaption.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(async () =>
                {
                    if (Shell.Current is not { } shell || shell.CurrentPage is SubtitleViewerPage) return;
                    await NavigationGuard.RunAsync(() => shell.GoToAsync(nameof(SubtitleViewerPage)));
                })
            });

            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Auto),
                Children = { liveCaption.Row(0), mainRow.Row(1) }
            };
        }
        else
        {
            Content = mainRow;
        }

        this.GlassPlayer();
        this.Bind(VisualElement.IsVisibleProperty, nameof(AudioService.CurrentTrack), converter: NotNullToTrueConverter.Instance);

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
