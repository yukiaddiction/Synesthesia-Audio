using CommunityToolkit.Maui.Markup;
using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Converters;
using System.Collections.Generic;

using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views;

public class FloatingPlayerBar : Border
{
    public FloatingPlayerBar(AudioService audioService, LibraryCacheService cacheService)
    {
        AutomationId = "FloatingPlayerBar";
        VerticalOptions = LayoutOptions.End;
        Margin = AppLayout.FloatingPlayerMargin;
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius };
        Padding = AppLayout.FloatingPlayerPadding;
        BindingContext = audioService;

        var transport = TransportControls.BuildButtons("Floating", AppLayout.SpacingMedium, playButtonSize: 40);

        var metadata = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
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
                .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.QueuePositionText), converter: new EmptyStringToFalseConverter())
                .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),

                new Label { FontSize = AppFontSizes.FloatingPlayerTitle, FontAttributes = AppFonts.Bold, LineBreakMode = LineBreakMode.TailTruncation }
                    .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.Title)}")
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                new Label { FontSize = AppFontSizes.Overline, FontAttributes = AppFonts.Bold, CharacterSpacing = 0.8, LineBreakMode = LineBreakMode.TailTruncation }
                    .Bind(Label.TextProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", stringFormat: "CV \u00B7 {0}")
                    .Bind(VisualElement.IsVisibleProperty, $"{nameof(AudioService.CurrentTrack)}.{nameof(Track.VoiceActors)}", converter: new EmptyStringToFalseConverter())
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark),

                new Label { FontSize = AppFontSizes.DetailText }
                    .Bind(Label.TextProperty, nameof(AudioService.PlaybackProgressText))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

                new HorizontalStackLayout
                {
                    Spacing = 6,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new ActivityIndicator { HeightRequest = 14, WidthRequest = 14 }
                            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                            .Bind(ActivityIndicator.IsRunningProperty, nameof(AudioService.IsBuffering))
                            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsBuffering)),

                        new Label { Text = "Buffering...", FontSize = AppFontSizes.Caption }
                            .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsBuffering))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }
            }
        };

        var subtitles = IPlatformApplication.Current?.Services?.GetService<SubtitleService>();

        var ccButton = GlassTheme.IconButton("CC", AppFontSizes.ButtonSmall, 32)
            .Invoke(b =>
            {
                b.WidthRequest = 34;
                b.AutomationId = "FloatingSubtitlesButton";
                SemanticProperties.SetDescription(b, "Open synced subtitles and script");
                b.Clicked += async (_, _) =>
                {
                    if (Shell.Current is not { } shell || shell.CurrentPage is SubtitleViewerPage) return;
                    await NavigationGuard.RunAsync(() => shell.GoToAsync(nameof(SubtitleViewerPage)));
                };
            });

        var options = new HorizontalStackLayout
        {
            Spacing = AppLayout.SpacingSmall,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                ccButton,
                GlassTheme.IconButton("\uD83C\uDFAC", AppFontSizes.ButtonMedium, 32)
                    .Bind(Button.CommandProperty, nameof(AudioService.ToggleVideoVisibilityCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
                    .Invoke(b => b.AutomationId = "VideoToggleButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Toggle Video Overlay")),

                GlassTheme.IconButton("\u26F6", AppFontSizes.ButtonMedium, 32)
                    .Bind(Button.CommandProperty, nameof(AudioService.ToggleFullScreenCommand))
                    .Bind(VisualElement.IsVisibleProperty, nameof(AudioService.IsVideoTrack))
                    .Invoke(b => b.AutomationId = "FullScreenButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Toggle Full Screen")),

                GlassTheme.IconButton(string.Empty, AppFontSizes.ButtonSmall, 32)
                    .Bind(Button.TextProperty, nameof(AudioService.LoopModeText))
                    .Bind(Button.CommandProperty, nameof(AudioService.ToggleLoopCommand))
                    .Invoke(b => b.WidthRequest = 84)
                    .Invoke(b => b.AutomationId = "LoopModeButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Toggle Loop Mode")),

                GlassTheme.IconButton("\u2715", AppFontSizes.ButtonLarge, 32)
                    .Bind(Button.CommandProperty, nameof(AudioService.StopCommand))
                    .Invoke(b => b.AutomationId = "StopButton")
                    .Invoke(b => SemanticProperties.SetDescription(b, "Stop Playback"))
            }
        };

        var mainContent = new Grid
        {
            RowDefinitions = Rows.Define(Star, Auto),
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = Columns.Define(Auto, Star, Auto),
                    ColumnSpacing = AppLayout.SpacingSection,
                    Children =
                    {
                        transport.Column(0),
                        metadata.Column(1),
                        options.Column(2)
                    }
                }.Row(0),

                new WaveformSeekBar(audioService, "SeekSlider")
                    .Invoke(s => s.Margin = new Thickness(-4, 2, -4, 0))
                    .Row(1)
            }
        };

        if (subtitles != null)
        {
            var liveCaption = new Label
            {
                FontSize = AppFontSizes.Caption,
                FontAttributes = AppFonts.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.TailTruncation,
                MaxLines = 1,
                Margin = new Thickness(4, 0, 4, 4),
                IsVisible = false
            }
            .Bind(Label.TextProperty, nameof(SubtitleService.CurrentPrimaryCaption), source: subtitles)
            .Bind(VisualElement.IsVisibleProperty, nameof(SubtitleService.HasLiveCaption), source: subtitles)
            .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Star),
                Children = { liveCaption.Row(0), mainContent.Row(1) }
            };
        }
        else
        {
            Content = mainContent;
        }

        this.GlassPlayer();
        this.Bind(VisualElement.IsVisibleProperty, nameof(AudioService.CurrentTrack), converter: new NotNullToTrueConverter());

        GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () =>
            {
                try
                {
                    var folderPath = audioService.CurrentAlbumFolderPath;
                    if (string.IsNullOrEmpty(folderPath)) return;
                    var cache = cacheService;
                    var work = cache?.GetWork(folderPath);
                    if (work != null)
                    {
                        if (work.IsNsfw)
                        {
                            var discreet = IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();
                            if (discreet?.IsR18LockedNow == true &&
                                !await discreet.EnsureR18UnlockedAsync("Authenticate to open this R-18 work"))
                                return;
                        }

                        // Avoid stacking a duplicate AlbumPage if already viewing this work.
                        if (Shell.Current?.CurrentPage is AlbumPage currentAlbum &&
                            currentAlbum.BindingContext is ViewModels.AlbumViewModel vm &&
                            string.Equals(vm.Album?.FolderPath, work.FolderPath, StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }

                        // Guarded so repeated taps don't stack copies of the album page.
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
    }
}
