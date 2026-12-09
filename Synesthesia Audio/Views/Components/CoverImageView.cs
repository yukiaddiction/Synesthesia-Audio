using CommunityToolkit.Maui.Markup;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Cover image with its placeholder, shared by card, hero and preview pane. The thumbnail edge is a parameter
/// so each surface states which size it decodes.
/// </summary>
public static class CoverImageView
{
    /// <param name="pathBinding">A binding path, so the same view can bind to a card's work or the selected work.</param>
    public static Grid Create(string pathBinding, int thumbnailEdge, double? heightRequest = null,
        Aspect aspect = Aspect.AspectFill, View? placeholderContent = null, View? overlay = null)
    {
        var thumbnailConverter = thumbnailEdge == CoverThumbnails.CardEdge
            ? Converters.CoverThumbnailConverter.Card
            : thumbnailEdge == CoverThumbnails.SmallEdge
                ? Converters.CoverThumbnailConverter.Small
                : new Converters.CoverThumbnailConverter { Edge = thumbnailEdge };

        var placeholder = new Grid
        {
            BackgroundColor = AppColors.CoverPlaceholder,
            Children =
            {
                placeholderContent ?? new Label
                {
                    Text = "NO COVER",
                    FontSize = AppFontSizes.SmallText,
                    FontAttributes = AppFonts.Bold,
                    TextColor = AppColors.CoverPlaceholderText,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center
                }
            }
        }
        .Bind(VisualElement.IsVisibleProperty, pathBinding, converter: Converters.EmptyStringToTrueConverter.Instance);

        var image = new Image { Aspect = aspect }
            .Bind(Image.SourceProperty, pathBinding, converter: thumbnailConverter)
            .Bind(VisualElement.IsVisibleProperty, pathBinding, converter: Converters.EmptyStringToFalseConverter.Instance);

        if (heightRequest is { } height)
        {
            placeholder.HeightRequest = height;
            image.HeightRequest = height;
        }

        var grid = new Grid { Children = { placeholder, image } };

        if (overlay != null) grid.Children.Add(overlay);

        return grid;
    }

    public static Grid Card(string pathBinding) =>
        Create(pathBinding, CoverThumbnails.CardEdge, AppLayout.GlassCardCoverHeight);

    /// <summary>
    /// Opaque privacy shield overlaid on covers when Discreet Mode cover masking applies. Uses a MultiBinding so
    /// every visible surface updates live when Discreet Mode or scope changes.
    /// </summary>
    public static Grid CreatePrivacyShield(
        string isNsfwBindingPath,
        DiscreetModeService? discreetMode = null,
        bool compact = false,
        string? revealedBindingPath = null,
        object? revealedSource = null)
    {
        var service = discreetMode ?? IPlatformApplication.Current?.Services?.GetService<DiscreetModeService>();

        var shield = new Grid
        {
            IsVisible = false,
            InputTransparent = true
        }.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.SurfaceLight, AppColors.SurfaceAltDark);

        if (compact)
        {
            shield.Children.Add(new Label
            {
                Text = "\uD83D\uDEE1",
                FontSize = AppFontSizes.Body,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark));
        }
        else
        {
            shield.Children.Add(new VerticalStackLayout
            {
                Spacing = 4,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label
                    {
                        Text = "\uD83D\uDEE1",
                        FontSize = 26,
                        HorizontalTextAlignment = TextAlignment.Center
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),
                    new Label
                    {
                        Text = "DISCREET",
                        FontSize = AppFontSizes.Overline,
                        FontAttributes = AppFonts.Bold,
                        CharacterSpacing = 1.6,
                        HorizontalTextAlignment = TextAlignment.Center
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }
            });
        }

        if (service != null)
        {
            var binding = new MultiBinding
            {
                Bindings =
                {
                    new Binding(nameof(DiscreetModeService.ShouldMaskNsfwCovers), source: service),
                    new Binding(nameof(DiscreetModeService.ShouldMaskAllCovers), source: service),
                    new Binding(isNsfwBindingPath)
                },
                Converter = Converters.DiscreetCoverMaskConverter.Instance
            };

            if (!string.IsNullOrEmpty(revealedBindingPath))
            {
                binding.Bindings.Add(revealedSource != null
                    ? new Binding(revealedBindingPath, source: revealedSource)
                    : new Binding(revealedBindingPath));
            }

            shield.SetBinding(VisualElement.IsVisibleProperty, binding);
        }

        return shield;
    }
}
