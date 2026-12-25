using CommunityToolkit.Maui.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace Synesthesia_Audio.Styles;

/// <summary>
/// Glass treatments draw only from <see cref="AppColors"/> so they never add a hue outside the palette.
/// </summary>
public static class GlassTheme
{
    public static Shadow Elevation(double offsetY = 10, float radius = 24f, float opacity = 0.35f)
    {
        var shadow = new Shadow
        {
            Offset = new Point(0, offsetY),
            Radius = radius,
            Opacity = opacity
        };

        shadow.AppThemeBinding(
            Shadow.BrushProperty,
            new SolidColorBrush(AppColors.GlassShadowLight),
            new SolidColorBrush(AppColors.GlassShadowDark));

        return shadow;
    }

    public static Label SectionLabel(string text)
    {
        return new Label
        {
            Text = text,
            FontSize = AppFontSizes.ButtonSmall,
            FontAttributes = AppFonts.Bold,
            CharacterSpacing = 1.6,
            Margin = new Thickness(6, 6, 0, 0)
        }
        .Invoke(l => SemanticProperties.SetHeadingLevel(l, SemanticHeadingLevel.Level2))
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);
    }

    /// <summary>
    /// Use for every form field so none ships with default colours, which are unreadable in dark mode.
    /// </summary>
    public static Entry FormEntry(string? text = null, string? placeholder = null,
        bool isPassword = false, bool isReadOnly = false, bool fillWidth = false)
    {
        var entry = new Entry
        {
            Text = text,
            Placeholder = placeholder,
            IsPassword = isPassword,
            IsReadOnly = isReadOnly,
            IsTextPredictionEnabled = !isPassword,
            IsSpellCheckEnabled = !isPassword
        };

        if (fillWidth) entry.HorizontalOptions = LayoutOptions.Fill;

        entry.AppThemeBinding(Entry.TextColorProperty, AppColors.TextFormInputLight, AppColors.TextFormInputDark);
        entry.AppThemeBinding(Entry.PlaceholderColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);
        entry.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark);
        return entry;
    }

    /// <summary>The single form-label style, so labels look the same on every page.</summary>
    public static Label FormLabel(string text) =>
        new Label { Text = text, FontSize = AppFontSizes.BodyBold, FontAttributes = AppFonts.Bold }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextFormLabelLight, AppColors.TextFormLabelDark);
    public static Border Chip(View content)
    {
        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 1,
            Padding = new Thickness(10, 5),
            Content = content
        }.GlassSoft();
    }

    /// <summary>
    /// Flat recessed badge for read-only metadata (encoding, product ID, genre tags). Visually distinct from
    /// interactive pill buttons (no specular rim, smaller radius) so passive facts are never mistaken for buttons.
    /// </summary>
    public static Border MetaTag(View content)
    {
        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            StrokeThickness = 0,
            Padding = new Thickness(8, 3),
            Content = content
        }.GlassRecessed(withStroke: false);
    }

    public static Border MetaTag(string text)
    {
        var label = new Label
        {
            Text = text,
            FontSize = AppFontSizes.Caption,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        }
        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        return MetaTag(label);
    }

    public static BoxView HairlineHorizontal(Thickness? margin = null)
    {
        return new BoxView
        {
            HeightRequest = 1,
            Margin = margin ?? new Thickness(0, 6)
        }
        .AppThemeBinding(BoxView.ColorProperty, AppColors.GlassStrokeEdgeLight, AppColors.GlassStrokeEdgeDark);
    }

    public static BoxView HairlineVertical(double height = 22, Thickness? margin = null)
    {
        return new BoxView
        {
            WidthRequest = 1,
            HeightRequest = height,
            VerticalOptions = LayoutOptions.Center,
            Margin = margin ?? new Thickness(4, 0)
        }
        .AppThemeBinding(BoxView.ColorProperty, AppColors.GlassStrokeEdgeLight, AppColors.GlassStrokeEdgeDark);
    }

    /// <summary>Round glass tile holding a glyph; the app's only mark, reused by the rail and the flyout.</summary>
    public static Border BrandMark(string glyph, double size = 40, double fontSize = 18)
    {
        var label = new Label
        {
            Text = glyph,
            FontSize = fontSize,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        }
        .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = (int)(size / 2) },
            StrokeThickness = 1,
            WidthRequest = size,
            HeightRequest = size,
            Padding = 0,
            VerticalOptions = LayoutOptions.Center,
            Content = label
        }.GlassSoft();
    }

    public static Button IconButton(string glyph, double fontSize = 15, double size = AppLayout.GlassBarButtonSize)
    {
        var button = new Button
        {
            Text = glyph,
            FontSize = fontSize,
            WidthRequest = size,
            HeightRequest = size,
            MinimumWidthRequest = size,
            MinimumHeightRequest = size,
            Padding = 0,
            CornerRadius = (int)(size / 2)
        };

        return button.GlassPill();
    }

    /// <summary>Replaces the platform's default blue track with the brand colour.</summary>
    public static TSwitch GlassSwitch<TSwitch>(this TSwitch toggle) where TSwitch : Switch
    {
        toggle.AppThemeBinding(Switch.OnColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);
        toggle.AppThemeBinding(Switch.ThumbColorProperty, Colors.White, AppColors.TextPrimaryLight);
        return toggle;
    }

    public static Button PillButton(string text, double fontSize, bool accent = false, double height = AppLayout.GlassBarButtonSize)
    {
        var button = new Button
        {
            Text = text,
            FontSize = fontSize,
            HeightRequest = height,
            MinimumHeightRequest = height,
            MinimumWidthRequest = 0,
            Padding = new Thickness(16, 0),
            CornerRadius = (int)(height / 2)
        };

        return button.GlassPill(accent);
    }

    /// <summary>
    /// Reserved exclusively for destructive actions (Delete, Reset Cache, Remove, Stop/Clear Queue).
    /// Never use for harmless Cancel buttons.
    /// </summary>
    public static Button DangerPill(string text, double fontSize, double height = AppLayout.GlassBarButtonSize)
    {
        var button = new Button
        {
            Text = text,
            FontSize = fontSize,
            FontAttributes = AppFonts.Bold,
            HeightRequest = height,
            MinimumHeightRequest = height,
            MinimumWidthRequest = 0,
            Padding = new Thickness(14, 0),
            CornerRadius = (int)(height / 2)
        };

        return button.GlassDangerPill();
    }

    public static Button DangerIconButton(string glyph, double fontSize = 14, double size = 32)
    {
        var button = new Button
        {
            Text = glyph,
            FontSize = fontSize,
            WidthRequest = size,
            HeightRequest = size,
            MinimumWidthRequest = size,
            MinimumHeightRequest = size,
            Padding = 0,
            CornerRadius = (int)(size / 2)
        };

        return button.GlassDangerPill();
    }
}

public static class GlassExtensions
{
    // Shared immutable brushes avoid allocating two SolidColorBrush objects per virtualized card/row.
    private static readonly SolidColorBrush StrokeTopLightBrush = new(AppColors.GlassStrokeTopLight);
    private static readonly SolidColorBrush StrokeTopDarkBrush = new(AppColors.GlassStrokeTopDark);
    private static readonly SolidColorBrush StrokeEdgeLightBrush = new(AppColors.GlassStrokeEdgeLight);
    private static readonly SolidColorBrush StrokeEdgeDarkBrush = new(AppColors.GlassStrokeEdgeDark);

    public static TBorder Glass<TBorder>(this TBorder border, bool strong = false, bool elevated = false)
        where TBorder : Border
    {
        border.StrokeThickness = 1;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            strong ? AppColors.GlassFillStrongLight : AppColors.GlassFillLight,
            strong ? AppColors.GlassFillStrongDark : AppColors.GlassFillDark);

        border.AppThemeBinding(
            Border.StrokeProperty,
            strong ? StrokeTopLightBrush : StrokeEdgeLightBrush,
            strong ? StrokeTopDarkBrush : StrokeEdgeDarkBrush);

        if (elevated)
            border.Shadow = GlassTheme.Elevation();

        return border;
    }

    /// <summary>For elements nested on another glass panel.</summary>
    public static TBorder GlassSoft<TBorder>(this TBorder border, bool elevated = false)
        where TBorder : Border
    {
        border.StrokeThickness = 1;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            AppColors.GlassFillSoftLight,
            AppColors.GlassFillSoftDark);

        border.AppThemeBinding(
            Border.StrokeProperty,
            StrokeEdgeLightBrush,
            StrokeEdgeDarkBrush);

        if (elevated)
            border.Shadow = GlassTheme.Elevation();

        return border;
    }

    /// <summary>Recessed grouping well for passive spec grids, segmented capsules, and grouped sub-cards.</summary>
    public static TBorder GlassRecessed<TBorder>(this TBorder border, bool withStroke = true)
        where TBorder : Border
    {
        border.StrokeThickness = withStroke ? 1 : 0;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            AppColors.GlassRecessedLight,
            AppColors.GlassRecessedDark);

        if (withStroke)
        {
            border.AppThemeBinding(
                Border.StrokeProperty,
                StrokeEdgeLightBrush,
                StrokeEdgeDarkBrush);
        }

        return border;
    }

    /// <summary>Near-opaque glass for the log terminal, where text contrast matters most.</summary>
    public static TBorder GlassDeep<TBorder>(this TBorder border) where TBorder : Border
    {
        border.StrokeThickness = 1;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            AppColors.GlassDeepLight,
            AppColors.GlassDeepDark);

        border.AppThemeBinding(
            Border.StrokeProperty,
            StrokeEdgeLightBrush,
            StrokeEdgeDarkBrush);

        return border;
    }

    /// <summary>
    /// The playback bar floats over scene lists, so it uses denser glass than a panel: the page can still be
    /// glimpsed through it, but the cast line and waveform stay readable.
    /// </summary>
    public static TBorder GlassPlayer<TBorder>(this TBorder border) where TBorder : Border
    {
        border.StrokeThickness = 1;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            AppColors.GlassFillPlayerLight,
            AppColors.GlassFillPlayerDark);

        border.AppThemeBinding(
            Border.StrokeProperty,
            StrokeTopLightBrush,
            StrokeTopDarkBrush);

        border.Shadow = GlassTheme.Elevation();
        return border;
    }

    /// <summary>
    /// The plate under a shelf card's artwork. Near-opaque by design: the title and credits must stay readable
    /// whether the cover behind the card is a dark illustration or a white photograph.
    /// </summary>
    public static TBorder GlassLabel<TBorder>(this TBorder border) where TBorder : Border
    {
        border.StrokeThickness = 1;

        border.AppThemeBinding(
            VisualElement.BackgroundColorProperty,
            AppColors.GlassLabelLight,
            AppColors.GlassLabelDark);

        border.AppThemeBinding(
            Border.StrokeProperty,
            StrokeTopLightBrush,
            StrokeTopDarkBrush);

        return border;
    }

    public static TBorder GlassTint<TBorder>(this TBorder border) where TBorder : Border
    {
        border.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassTintLight, AppColors.GlassTintDark);
        return border;
    }

    /// <summary>
    /// <paramref name="accent"/> marks primary actions; in dark mode it uses dark text, since the brand colour there is light.
    /// </summary>
    public static TButton GlassPill<TButton>(this TButton button, bool accent = false)
        where TButton : Button
    {
        button.BorderWidth = 1;

        if (accent)
        {
            button.AppThemeBinding(Button.TextColorProperty, Colors.White, AppColors.TextPrimaryLight);
            button.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);
            button.AppThemeBinding(Button.BorderColorProperty, Colors.Transparent, Colors.Transparent);
        }
        else
        {
            button.AppThemeBinding(Button.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
            button.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark);
            button.AppThemeBinding(Button.BorderColorProperty, AppColors.GlassStrokeEdgeLight, AppColors.GlassStrokeEdgeDark);
        }

        return ApplyInteractiveVisualStates(button);
    }

    public static TButton GlassDangerPill<TButton>(this TButton button)
        where TButton : Button
    {
        button.BorderWidth = 1;
        button.AppThemeBinding(Button.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark);
        button.AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.DangerBgLight, AppColors.DangerBgDark);
        button.AppThemeBinding(Button.BorderColorProperty, AppColors.DangerStrokeLight, AppColors.DangerStrokeDark);

        return ApplyInteractiveVisualStates(button);
    }

    private static TButton ApplyInteractiveVisualStates<TButton>(TButton button)
        where TButton : Button
    {
        var group = new VisualStateGroup { Name = "CommonStates" };
        var normal = new VisualState { Name = "Normal" };
        normal.Setters.Add(new Setter { Property = VisualElement.OpacityProperty, Value = 1.0 });
        var disabled = new VisualState { Name = "Disabled" };
        disabled.Setters.Add(new Setter { Property = VisualElement.OpacityProperty, Value = 0.45 });
        var focused = new VisualState { Name = "Focused" };
        focused.Setters.Add(new Setter { Property = VisualElement.OpacityProperty, Value = 0.92 });
        var pointerOver = new VisualState { Name = "PointerOver" };
        pointerOver.Setters.Add(new Setter { Property = VisualElement.OpacityProperty, Value = 0.88 });
        group.States.Add(normal);
        group.States.Add(disabled);
        group.States.Add(focused);
        group.States.Add(pointerOver);
        VisualStateManager.SetVisualStateGroups(button, new VisualStateGroupList { group });

        return button;
    }
}
