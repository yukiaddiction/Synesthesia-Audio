using CommunityToolkit.Maui.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Desktop contextual inspector tethered to the card highlighted on the shelf:
/// displays cover artwork, flat read-only credits inside a recessed spec well, and clear primary/secondary actions.
/// </summary>
public sealed class AlbumPreviewPane : Border
{
    private const double CoverHeight = 192;

    public AlbumPreviewPane()
    {
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius };
        Padding = 0;

        var topAccent = new BoxView { HeightRequest = 3, HorizontalOptions = LayoutOptions.Fill }
            .AppThemeBinding(BoxView.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        var emptyState = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingLarge,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Padding = new Thickness(16, 60),
            Children =
            {
                new Label
                {
                    Text = "\uD83C\uDFA7",
                    FontSize = AppFontSizes.CoverPlaceholderIcon,
                    HorizontalTextAlignment = TextAlignment.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark),

                new Label
                {
                    Text = "Pick a work from the shelf",
                    FontSize = AppFontSizes.BodyBold,
                    FontAttributes = AppFonts.Bold,
                    HorizontalTextAlignment = TextAlignment.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),

                new Label
                {
                    Text = "Its jacket, credits and quick actions appear here.",
                    FontSize = AppFontSizes.Caption,
                    HorizontalTextAlignment = TextAlignment.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasSelectedWork), converter: InvertedBoolConverter.Instance);

        var cover = new Grid
        {
            Children =
            {
                CoverImageView.Create(
                    $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.CoverImagePath)}",
                    Synesthesia_Audio.Core.CoverThumbnails.CardEdge,
                    CoverHeight,
                    placeholderContent: new Label
                    {
                        Text = "\uD83C\uDFB5",
                        FontSize = AppFontSizes.CoverPlaceholderIcon,
                        HorizontalOptions = LayoutOptions.Center,
                        VerticalOptions = LayoutOptions.Center
                    }),

                CoverImageView.CreatePrivacyShield($"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.IsNsfw)}"),

                new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = 6 },
                    StrokeThickness = 0,
                    Padding = new Thickness(8, 3),
                    HorizontalOptions = LayoutOptions.Start,
                    VerticalOptions = LayoutOptions.Start,
                    Margin = new Thickness(10),
                    BackgroundColor = AppColors.RjBadge,
                    Content = new Label
                    {
                        Text = "R-18",
                        FontSize = AppFontSizes.Overline,
                        FontAttributes = AppFonts.Bold,
                        CharacterSpacing = 1.2,
                        TextColor = Colors.White
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.IsNsfw)}")
            }
        };

        var coverFrame = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
            StrokeThickness = 0,
            HeightRequest = CoverHeight,
            Padding = 0,
            Content = cover
        };

        var title = new Label
        {
            FontSize = AppFontSizes.GroupTitle,
            FontAttributes = AppFonts.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        }
        .Bind(Label.TextProperty, $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.Title)}")
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        var translatedTitle = new Label { FontSize = AppFontSizes.DetailText, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 2 }
            .Bind(Label.TextProperty, $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.TranslatedTitle)}")
            .Bind(VisualElement.IsVisibleProperty, $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.TranslatedTitle)}", converter: EmptyStringToFalseConverter.Instance)
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        // Passive read-only spec well (flat recessed background, zero interactive affordance).
        var specWell = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = new Thickness(12, 10),
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    CreditRow("CAST", $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.VA)}"),
                    CreditRow("CIRCLE", $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.Circle)}"),
                    CreditRow("SOURCE", $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.ProductBadgeText)}"),
                    CreditRow("STATUS", nameof(MainViewModel.SelectedWorkStatusText), accentValue: true),
                    CreditRow("GENRE", $"{nameof(MainViewModel.SelectedWork)}.{nameof(WorkMetadata.Genre)}")
                }
            }
        }.GlassRecessed();

        var openButton = GlassTheme.PillButton("Open Work & Scenes \u2192", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightCompact)
            .Bind(Button.CommandProperty, nameof(MainViewModel.OpenAlbumCommand))
            .Bind(Button.CommandParameterProperty, nameof(MainViewModel.SelectedWork))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);

        var playQuickButton = GlassTheme.PillButton("\u25B7 Play", AppFontSizes.Caption, height: 34)
            .Bind(Button.TextProperty, nameof(MainViewModel.SelectedWorkPlayButtonText))
            .Bind(Button.CommandProperty, nameof(MainViewModel.PlayWorkCommand))
            .Bind(Button.CommandParameterProperty, nameof(MainViewModel.SelectedWork))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);

        // Always visible: disabled clearly as "No Extras" when empty so users know extras were checked.
        var extrasButton = GlassTheme.PillButton("Extras", AppFontSizes.Caption, height: 34)
            .Bind(Button.TextProperty, nameof(MainViewModel.SelectedWorkExtrasButtonText))
            .Bind(Button.CommandProperty, nameof(MainViewModel.OpenExtrasCommand))
            .Bind(Button.CommandParameterProperty, nameof(MainViewModel.SelectedWork))
            .Bind(VisualElement.IsEnabledProperty, nameof(MainViewModel.SelectedWorkHasExtras))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill);
        ToolTipProperties.SetText(extrasButton, "Open bundled images, scripts, or PDF booklets");

        var quickRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = AppLayout.SpacingLarge,
            Children = { playQuickButton.Column(0), extrasButton.Column(1) }
        };

        var selectedContent = new ScrollView
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Never,
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16),
                Spacing = 12,
                Children =
                {
                    GlassTheme.SectionLabel("SELECTED JACKET").Invoke(l => l.Margin = new Thickness(0)),
                    coverFrame,
                    new VerticalStackLayout { Spacing = 3, Children = { title, translatedTitle } },
                    specWell,
                    openButton,
                    quickRow
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, nameof(MainViewModel.HasSelectedWork));

        Content = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Children =
            {
                topAccent.Row(0),
                new Grid { Children = { emptyState, selectedContent } }.Row(1)
            }
        };

        this.Glass(strong: true, elevated: true);
    }

    private static Grid CreditRow(string role, string valuePath, bool accentValue = false)
    {
        var roleLabel = new Label
        {
            Text = role,
            FontSize = AppFontSizes.Overline,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 1.2,
            WidthRequest = 56,
            VerticalOptions = LayoutOptions.Start
        }
        .Column(0)
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var value = new Label
        {
            FontSize = AppFontSizes.DetailText,
            FontAttributes = accentValue ? AppFonts.Bold : AppFonts.None,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        }
        .Column(1)
        .Bind(Label.TextProperty, valuePath)
        .AppThemeBinding(Label.TextColorProperty,
            accentValue ? AppColors.PrimaryLight : AppColors.TextPrimaryLight,
            accentValue ? AppColors.PrimaryDark : AppColors.TextPrimaryDark);

        var row = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 8,
            Children = { roleLabel, value }
        };

        row.Bind(VisualElement.IsVisibleProperty, valuePath, converter: EmptyStringToFalseConverter.Instance);
        return row;
    }
}
