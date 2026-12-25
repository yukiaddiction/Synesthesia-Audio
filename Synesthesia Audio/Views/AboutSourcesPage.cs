using System.Text;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// Opened from Settings -> Diagnostics & About, never a splash screen: the EDRDG licence requires attribution on a
/// menu-reached screen displaying the creation date of the bundled/refreshed JMnedict name data.
/// Styled with the unified GlassScaffold sheet language so it belongs to the same application.
/// </summary>
public sealed class AboutSourcesPage : ContentPage
{
    private readonly ILogger<AboutSourcesPage> _logger;

    public AboutSourcesPage(string version, string? nameDataCreated, ILogger<AboutSourcesPage> logger)
    {
        _logger = logger;
        Title = "About & Sources";
        Shell.SetNavBarIsVisible(this, false);

        var dataLine = string.IsNullOrEmpty(nameDataCreated)
            ? "EDRDG JMnedict (creation date unavailable)"
            : $"EDRDG JMnedict \u00B7 created {nameDataCreated}";

        var notices = new Label
        {
            Text = "Loading notices\u2026",
            FontSize = AppFontSizes.Caption,
            LineBreakMode = LineBreakMode.WordWrap
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        var identityRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 12,
            Children =
            {
                GlassTheme.BrandMark("\u266B", 46, 20).Column(0),
                new VerticalStackLayout
                {
                    Spacing = 2,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { Text = "Synesthesia Audio", FontSize = AppFontSizes.SectionTitle, FontAttributes = AppFonts.Bold }
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                        new Label { Text = $"Version {version} \u00B7 ASMR & Voice Drama Player", FontSize = AppFontSizes.Caption }
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }.Column(1)
            }
        };

        var nameDataCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
            Padding = new Thickness(14),
            Content = new VerticalStackLayout
            {
                Spacing = 5,
                Children =
                {
                    GlassTheme.SectionLabel("NAME ROMANIZATION DATA").Invoke(l => l.Margin = new Thickness(0)),
                    new Label { Text = dataLine, FontSize = AppFontSizes.BodyBold, FontAttributes = AppFonts.Bold }
                        .AppThemeBinding(Label.TextColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark),
                    new Label
                    {
                        Text = "Licensed under CC BY-SA 4.0 and modified (personal-name kanji to romanization pairs only). Voice actor and circle names are romanized locally and never sent to machine translation services.",
                        FontSize = AppFontSizes.Caption,
                        LineBreakMode = LineBreakMode.WordWrap
                    }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }
            }
        }.GlassRecessed();

        var noticesCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
            Padding = new Thickness(14),
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    GlassTheme.SectionLabel("THIRD-PARTY LICENCE NOTICES").Invoke(l => l.Margin = new Thickness(0)),
                    notices
                }
            }
        }.GlassRecessed();

        var doneButton = GlassTheme.PillButton("Done", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
            .Invoke(b => b.HorizontalOptions = LayoutOptions.End);
        doneButton.Clicked += async (_, _) => await CloseAsync();

        var sheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            MaximumWidthRequest = AppBreakpoints.ReaderMaxWidth,
            HorizontalOptions = LayoutOptions.Fill,
            Margin = new Thickness(16, 4, 16, 16),
            Padding = new Thickness(18),
            Content = new Grid
            {
                RowDefinitions = Rows.Define(Star, Auto),
                RowSpacing = 12,
                Children =
                {
                    new ScrollView
                    {
                        Content = new VerticalStackLayout
                        {
                            Spacing = 14,
                            Children = { identityRow, nameDataCard, noticesCard }
                        }
                    }.Row(0),
                    doneButton.Row(1)
                }
            }
        }.Glass(strong: true, elevated: true);

        var scaffold = new GlassScaffold("About & Sources", "Attribution & name data freshness", back: true, menu: false, showSidebar: false);
        scaffold.SetBody(sheet);
        Content = scaffold;

        _ = LoadNoticesAsync(notices);
    }

    private async Task CloseAsync()
    {
        try
        {
            var navigation = Navigation;
            if (navigation.ModalStack.Count > 0 && ReferenceEquals(navigation.ModalStack[^1], this))
            {
                await navigation.PopModalAsync();
                return;
            }

            if (Shell.Current != null)
            {
                await Shell.Current.GoToAsync("//Settings");
                return;
            }

            await navigation.PopAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Closing the About page failed");
        }
    }

    private async Task LoadNoticesAsync(Label target)
    {
        try
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync("LICENSES.txt");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            target.Text = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            target.Text = $"Could not load the licence notices: {ex.Message}";
        }
    }
}
