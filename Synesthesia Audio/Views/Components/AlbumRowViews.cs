using CommunityToolkit.Maui.Markup;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>Plain row factories the album page's DataTemplateSelector hands to its virtualised list.</summary>
public static class AlbumRowViews
{
    public static View Header(Action<AlbumRow> onToggle)
    {
        var title = new Label
        {
            FontSize = AppFontSizes.PathLabel,
            FontAttributes = AppFonts.Bold,
            VerticalOptions = LayoutOptions.Center
        }
            .Column(0)
            .Bind(Label.TextProperty, nameof(AlbumRow.Title))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var count = new Label { FontSize = AppFontSizes.Caption, VerticalOptions = LayoutOptions.Center }
            .Column(1)
            .Bind(Label.TextProperty, nameof(AlbumRow.TrackCount))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var arrow = new Label
        {
            FontSize = AppFontSizes.PathLabel,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(8, 0, 0, 0)
        }
            .Column(2)
            .Bind(Label.TextProperty, nameof(AlbumRow.Arrow))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var header = new Grid
        {
            Padding = AppLayout.PathHeaderPadding,
            ColumnDefinitions = Columns.Define(Star, Auto, Auto),
            ColumnSpacing = 8,
            Children = { title, count, arrow }
        }
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (sender, _) =>
        {
            if ((sender as BindableObject)?.BindingContext is AlbumRow row)
                onToggle(row);
        };
        header.GestureRecognizers.Add(tap);

        header.SetBinding(SemanticProperties.DescriptionProperty, new Binding(nameof(AlbumRow.Title)));
        SemanticProperties.SetHint(header, "Double tap to open or close this folder");

        return header;
    }

    public static View Track(object? playCommand, AudioService audioService)
    {
        var trackTap = new TapGestureRecognizer();
        trackTap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(AlbumViewModel.PlayTrackCommand), source: playCommand));
        trackTap.SetBinding(TapGestureRecognizer.CommandParameterProperty, nameof(AlbumRow.Track));

        var isPlayingBinding = new MultiBinding
        {
            Bindings =
            {
                new Binding($"{nameof(AudioService.CurrentTrack)}.{nameof(Models.Track.FilePath)}", source: audioService),
                new Binding($"{nameof(AlbumRow.Track)}.{nameof(Models.Track.FilePath)}")
            },
            Converter = FolderPathMatchConverter.Instance
        };

        var playingIndicator = new BoxView
        {
            WidthRequest = 3,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Fill,
            IsVisible = false,
            InputTransparent = true
        }.AppThemeBinding(BoxView.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);
        playingIndicator.SetBinding(VisualElement.IsVisibleProperty, isPlayingBinding);

        var number = new Label
        {
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 0.6,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        }
        .Bind(Label.TextProperty, nameof(AlbumRow.SceneNumber))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var numberBadge = new Border
        {
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            StrokeThickness = 0,
            WidthRequest = 34,
            HeightRequest = 34,
            VerticalOptions = LayoutOptions.Center,
            Content = number
        }.GlassSoft();

        var titleLabel = new Label { FontSize = AppFontSizes.ButtonLarge, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1 }
            .Bind(Label.TextProperty, nameof(AlbumRow.Title))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var translatedLabel = new Label { FontSize = AppFontSizes.Caption }
            .Bind(Label.TextProperty, nameof(AlbumRow.TranslatedTitle))
            .Bind(VisualElement.IsVisibleProperty, nameof(AlbumRow.HasTranslation))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var nowBadge = new Label
        {
            Text = "NOW",
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            VerticalOptions = LayoutOptions.Center,
            IsVisible = false
        }.AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);
        nowBadge.SetBinding(VisualElement.IsVisibleProperty, new MultiBinding
        {
            Bindings =
            {
                new Binding($"{nameof(AudioService.CurrentTrack)}.{nameof(Models.Track.FilePath)}", source: audioService),
                new Binding($"{nameof(AlbumRow.Track)}.{nameof(Models.Track.FilePath)}")
            },
            Converter = FolderPathMatchConverter.Instance
        });

        var addButton = GlassTheme.IconButton("+", AppFontSizes.ButtonMedium, 30)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(AlbumViewModel.AddTrackToPlaylistCommand), source: playCommand));
                b.SetBinding(Button.CommandParameterProperty, new Binding(nameof(AlbumRow.Track)));
                ToolTipProperties.SetText(b, "Add scene to playlist");
                SemanticProperties.SetDescription(b, "Add scene to playlist");
            });

        var playGlyph = new Label { Text = "\u25B7", FontSize = AppFontSizes.ButtonLarge, VerticalOptions = LayoutOptions.Center }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        var row = new Grid
        {
            Padding = new Thickness(10, 9),
            ColumnDefinitions = Columns.Define(Auto, Star, Auto, Auto, Auto),
            ColumnSpacing = 10,
            Children =
            {
                numberBadge.Column(0),
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { titleLabel, translatedLabel }
                }.Column(1),
                nowBadge.Column(2),
                addButton.Column(3),
                playGlyph.Column(4)
            }
        };

        Grid.SetColumnSpan(playingIndicator, 5);
        row.Children.Add(playingIndicator);

        row.BindingContextChanged += (_, _) => row.Opacity = 1;
        row.SetBinding(SemanticProperties.DescriptionProperty, new Binding(nameof(AlbumRow.Title)));
        SemanticProperties.SetHint(row, "Double tap to play this scene");

        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += (_, _) => row.Opacity = 0.82;
        pointer.PointerExited += (_, _) => row.Opacity = 1;
        row.GestureRecognizers.Add(pointer);
        row.GestureRecognizers.Add(trackTap);

        return row;
    }

    public static View ExtrasHeader(Action<AlbumRow> onToggle, object? viewModel)
    {
        var title = new Label
        {
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 1.4,
            VerticalOptions = LayoutOptions.Center
        }
            .Column(0)
            .Bind(Label.TextProperty, nameof(AlbumRow.Title))
            .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        var count = new Label { FontSize = AppFontSizes.Caption, VerticalOptions = LayoutOptions.Center }
            .Column(1)
            .Bind(Label.TextProperty, nameof(AlbumRow.TrackCount))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var viewAll = GlassTheme.PillButton("View all", AppFontSizes.Overline, height: 24)
            .Column(2)
            .Invoke(b =>
            {
                b.SetBinding(Button.CommandProperty, new Binding(nameof(AlbumViewModel.OpenExtrasCommand), source: viewModel));
                ToolTipProperties.SetText(b, "Open all additional materials in viewer");
                SemanticProperties.SetDescription(b, "Open all additional materials");
            });

        var arrow = new Label
        {
            FontSize = AppFontSizes.PathLabel,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(4, 0, 0, 0)
        }
            .Column(3)
            .Bind(Label.TextProperty, nameof(AlbumRow.Arrow))
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var header = new Grid
        {
            Margin = new Thickness(0, 14, 0, 0),
            Padding = AppLayout.PathHeaderPadding,
            ColumnDefinitions = Columns.Define(Star, Auto, Auto, Auto),
            ColumnSpacing = 8,
            Children = { title, count, viewAll, arrow }
        }
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (sender, _) =>
        {
            if ((sender as BindableObject)?.BindingContext is AlbumRow row)
                onToggle(row);
        };
        header.GestureRecognizers.Add(tap);

        header.SetBinding(SemanticProperties.DescriptionProperty, new Binding(nameof(AlbumRow.Title)));
        SemanticProperties.SetHint(header, "Double tap to expand or collapse additional materials");

        return header;
    }

    public static View ExtraFile(object? viewModel)
    {
        var openTap = new TapGestureRecognizer();
        openTap.SetBinding(TapGestureRecognizer.CommandProperty, new Binding(nameof(AlbumViewModel.OpenExtraItemCommand), source: viewModel));
        openTap.SetBinding(TapGestureRecognizer.CommandParameterProperty, nameof(AlbumRow.ExtraItem));

        var badgeLabel = new Label
        {
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 0.4,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        }
        .Bind(Label.TextProperty, nameof(AlbumRow.BadgeText))
        .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        var badge = new Border
        {
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 0,
            MinimumWidthRequest = 42,
            HeightRequest = 28,
            Padding = new Thickness(6, 2),
            VerticalOptions = LayoutOptions.Center,
            Content = badgeLabel
        }.GlassSoft();

        var titleLabel = new Label
        {
            FontSize = AppFontSizes.Body,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        }
        .Bind(Label.TextProperty, nameof(AlbumRow.Title))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var detailLabel = new Label
        {
            FontSize = AppFontSizes.Caption,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        }
        .Bind(Label.TextProperty, nameof(AlbumRow.DetailText))
        .Bind(VisualElement.IsVisibleProperty, nameof(AlbumRow.HasDetailText))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var chevron = new Label
        {
            Text = "\u203A",
            FontSize = AppFontSizes.ButtonLarge,
            VerticalOptions = LayoutOptions.Center
        }
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        var row = new Grid
        {
            Padding = new Thickness(10, 9),
            ColumnDefinitions = Columns.Define(Auto, Star, Auto),
            ColumnSpacing = 10,
            Children =
            {
                badge.Column(0),
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { titleLabel, detailLabel }
                }.Column(1),
                chevron.Column(2)
            }
        };

        row.BindingContextChanged += (_, _) => row.Opacity = 1;
        row.SetBinding(SemanticProperties.DescriptionProperty, new Binding(nameof(AlbumRow.Title)));
        SemanticProperties.SetHint(row, "Double tap to open this additional material");

        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += (_, _) => row.Opacity = 0.82;
        pointer.PointerExited += (_, _) => row.Opacity = 1;
        row.GestureRecognizers.Add(pointer);
        row.GestureRecognizers.Add(openTap);

        return row;
    }
}
