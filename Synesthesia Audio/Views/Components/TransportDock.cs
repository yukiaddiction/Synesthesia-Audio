using CommunityToolkit.Maui.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views.Components;

/// <summary>Desktop player dock; the compact layout uses <see cref="Views.FloatingPlayerBar"/> instead.</summary>
public sealed class TransportDock : Border
{
    public TransportDock(AudioService audioService, LibraryCacheService? cacheService = null)
    {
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
                    WidthRequest = 52,
                    HeightRequest = 52,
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
                        new Label
                        {
                            FontSize = AppFontSizes.Overline,
                            FontAttributes = AppFonts.Bold,
                            CharacterSpacing = 1.4,
                            LineBreakMode = LineBreakMode.TailTruncation,
                            MaxLines = 1
                        }
                        .Bind(Label.TextProperty, nameof(AudioService.QueuePositionText))
                        .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.QueuePositionText), converter: EmptyStringToFalseConverter.Instance)
                        .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),

                        new Label { FontSize = AppFontSizes.FloatingPlayerTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                            .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.Title)}")
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                        new Label
                        {
                            FontSize = AppFontSizes.Overline,
                            FontAttributes = AppFonts.Bold,
                            CharacterSpacing = 0.8,
                            LineBreakMode = LineBreakMode.TailTruncation,
                            MaxLines = 1
                        }
                        .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", stringFormat: "CV \u00B7 {0}")
                        .Bind(VisualElement.IsVisibleProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", converter: EmptyStringToFalseConverter.Instance)
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark),

                        new Label { FontSize = AppFontSizes.DetailText }
                            .Bind(Label.TextProperty, nameof(AudioService.PlaybackProgressText))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }.Column(1),

                buffering.Column(2)
            }
        };

        if (cacheService != null)
        {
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
                        if (work.IsNsfw)
                        {
                            var discreet = IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();
                            if (discreet?.IsR18LockedNow == true &&
                                !await discreet.EnsureR18UnlockedAsync("Authenticate to open this R-18 work"))
                                return;
                        }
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

        var transport = TransportControls.BuildButtons("Dock", AppLayout.SpacingLarge, playButtonSize: 42);

        var seek = new WaveformSeekBar(audioService, "DockSeekSlider");

        var mute = GlassTheme.IconButton(string.Empty, AppFontSizes.ButtonMedium, 32)
            .Bind(Button.TextProperty, nameof(AudioService.VolumeIcon))
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleMuteCommand))
            .Invoke(b => b.AutomationId = "DockMuteButton");
        ToolTipProperties.SetText(mute, "Mute");
        SemanticProperties.SetDescription(mute, "Mute");
        SemanticProperties.SetHint(mute, "Toggles audio output on and off");

        var volumeSlider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            WidthRequest = 96,
            HeightRequest = 26,
            VerticalOptions = LayoutOptions.Center,
            AutomationId = "DockVolumeSlider"
        }
        // Theme-bound because the light accent is too pale on the dark panel.
        .AppThemeBinding(Slider.ThumbColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .Bind(Slider.ValueProperty, nameof(AudioService.Volume), BindingMode.TwoWay)
        .AppThemeBinding(Slider.MinimumTrackColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
        .AppThemeBinding(Slider.MaximumTrackColorProperty, AppColors.GlassStrokeEdgeLight, AppColors.GlassStrokeEdgeDark);
        ToolTipProperties.SetText(volumeSlider, "Volume");
        SemanticProperties.SetDescription(volumeSlider, "Volume");
        SemanticProperties.SetHint(volumeSlider, "Adjusts playback volume");

        var subtitles = IPlatformApplication.Current?.Services?.GetService<SubtitleService>();

        var ccButton = GlassTheme.IconButton("CC", AppFontSizes.ButtonSmall, 32)
            .Invoke(b =>
            {
                b.AutomationId = "DockSubtitlesButton";
                b.WidthRequest = 36;
                SemanticProperties.SetDescription(b, "Open synced subtitles and script");
                ToolTipProperties.SetText(b, "Subtitles & Script");
                b.Clicked += async (_, _) =>
                {
                    if (Shell.Current is not { } shell) return;
                    if (shell.CurrentPage is SubtitleViewerPage) return;
                    await NavigationGuard.RunAsync(() => shell.GoToAsync(nameof(SubtitleViewerPage)));
                };
            });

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

        var loop = GlassTheme.IconButton(string.Empty, AppFontSizes.ButtonSmall, 32)
            .Bind(Button.TextProperty, nameof(AudioService.LoopModeText))
            .Bind(Button.CommandProperty, nameof(AudioService.ToggleLoopCommand))
            .Invoke(b => b.AutomationId = "DockLoopButton")
            .Invoke(b => b.WidthRequest = 84)
            .Invoke(b => SemanticProperties.SetDescription(b, "Toggle loop mode"));
        ToolTipProperties.SetText(loop, "Loop mode");

        var stop = GlassTheme.IconButton("\u2715", AppFontSizes.ButtonLarge, 32)
            .Bind(Button.CommandProperty, nameof(AudioService.StopCommand))
            .Invoke(b => b.AutomationId = "DockStopButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Stop playback"));
        ToolTipProperties.SetText(stop, "Stop");

        var volume = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            Children = { ccButton, videoToggle, fullScreen, mute, volumeSlider, loop, stop }
        };

        var mainRow = new Grid
        {
            // Proportional columns so the center transport/waveform never clip at the 1000px wide breakpoint.
            ColumnDefinitions = Columns.Define(new GridLength(0.9, GridUnitType.Star), new GridLength(1.1, GridUnitType.Star), Auto),
            ColumnSpacing = AppLayout.SpacingLarge,
            Children =
            {
                nowPlaying.Column(0),

                new Grid
                {
                    RowDefinitions = Rows.Define(Auto, Auto),
                    Children =
                    {
                        transport.Row(0),
                        seek.Row(1)
                    }
                }.Column(1),

                volume.Column(2)
            }
        };

        if (subtitles != null)
        {
            var liveCaption = new VerticalStackLayout
            {
                Spacing = 1,
                Margin = new Thickness(4, 0, 4, 6),
                IsVisible = false,
                Children =
                {
                    new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                        .Bind(Label.TextProperty, nameof(SubtitleService.CurrentPrimaryCaption), source: subtitles)
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                    new Label { FontSize = AppFontSizes.Overline, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
                        .Bind(Label.TextProperty, nameof(SubtitleService.CurrentSecondaryCaption), source: subtitles)
                        .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasSecondaryCaption), source: subtitles)
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }
            }
            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasLiveCaption), source: subtitles);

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
        this.Bind(VisualElement.IsVisibleProperty, nameof(AudioService.CurrentTrack), converter: new NotNullToTrueConverter());
    }
}
