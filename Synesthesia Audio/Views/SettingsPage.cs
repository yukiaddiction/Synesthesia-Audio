using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

public class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;
    private readonly GlassScaffold _scaffold;
    private readonly VerticalStackLayout _libraryGroup;
    private readonly VerticalStackLayout _appearanceGroup;
    private readonly VerticalStackLayout _privacyGroup;
    private readonly VerticalStackLayout _diagnosticsGroup;
    private readonly GlassNavItem _libraryNav;
    private readonly GlassNavItem _appearanceNav;
    private readonly GlassNavItem _privacyNav;
    private readonly GlassNavItem _diagnosticsNav;

    private int _activeGroupIndex;

    private readonly ILogger<SettingsPage> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly TagMappingViewModel _tagMappingViewModel;

    public SettingsPage(SettingsViewModel viewModel, AudioService audioService, TagMappingService tagService, LibraryCacheService cacheService, MainViewModel mainViewModel, TagMappingViewModel tagMappingViewModel, ILoggerFactory loggerFactory)
    {
        _tagMappingViewModel = tagMappingViewModel;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<SettingsPage>();
        BindingContext = _viewModel = viewModel;

        this.Bind(ContentPage.TitleProperty, nameof(SettingsViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        _scaffold = new GlassScaffold("Settings", "Your shelf, appearance and diagnostics", back: true);

        _libraryGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("LIBRARY"), CreateLibrarySourceCard(), CreateScrapingCard(), CreateTranslationCard(), CreateTagManagementCard(tagService, cacheService, mainViewModel) }
        };

        _appearanceGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("APPEARANCE"), CreateAppearanceCard() }
        };

        _privacyGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("PRIVACY & DISCREET MODE"), CreateDiscreetModeCard(), CreateR18LockCard() }
        };

        _diagnosticsGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("DIAGNOSTICS"), CreateCacheCard(), CreateBatteryCard(), CreateLogsCard() }
        };

        var scrollContent = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { CreateIdentityCard(), _libraryGroup, _appearanceGroup, _privacyGroup, _diagnosticsGroup }
        }
        .Bind(VerticalStackLayout.PaddingProperty,
            path: nameof(audioService.CurrentTrack),
            source: audioService,
            convert: (Models.Track? track) => track != null
                ? new Thickness(0, 0, 0, AppLayout.PlayerReserve)
                : new Thickness(0, 0, 0, 24));

        var scroll = new ScrollView
        {
            Content = scrollContent
        };

        _libraryNav = new GlassNavItem("Library", (_, _) => SelectGroup(0));
        _appearanceNav = new GlassNavItem("Appearance", (_, _) => SelectGroup(1));
        _privacyNav = new GlassNavItem("Privacy", (_, _) => SelectGroup(2));
        _diagnosticsNav = new GlassNavItem("Diagnostics", (_, _) => SelectGroup(3));

        var rail = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(10),
            IsVisible = false,
            VerticalOptions = LayoutOptions.Start,
            Content = new VerticalStackLayout
            {
                Spacing = 0,
                Children = { _libraryNav, _appearanceNav, _privacyNav, _diagnosticsNav }
            }
        }.Glass(strong: true, elevated: true);

        var body = new Grid
        {
            Padding = new Thickness(16, 6, 16, 0),
            ColumnDefinitions = { new ColumnDefinition(new GridLength(0)), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 0,
            Children =
            {
                rail.Column(0),
                scroll.Column(1)
            }
        };

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        _scaffold.LayoutModeChanged += (_, wide) =>
        {
            body.ColumnDefinitions[0].Width = wide
                ? new GridLength(AppBreakpoints.SettingsRailWidth)
                : new GridLength(0);
            body.ColumnSpacing = wide ? AppLayout.SpacingSection : 0;

            rail.IsVisible = wide;
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;
            ApplyGroupVisibility(wide);
        };

        _scaffold.SetBody(body);
        _scaffold.AddOverlay(compactPlayerHost);
        _scaffold.AddOverlay(dockHost);

        Content = _scaffold;

        SelectGroup(0);
    }

    private void SelectGroup(int index)
    {
        _activeGroupIndex = index;

        _libraryNav.SetActive(index == 0);
        _appearanceNav.SetActive(index == 1);
        _privacyNav.SetActive(index == 2);
        _diagnosticsNav.SetActive(index == 3);

        ApplyGroupVisibility(_scaffold.IsWide);
    }

    /// <summary>Compact keeps every group stacked; wide shows only the group picked on the rail.</summary>
    private void ApplyGroupVisibility(bool wide)
    {
        var groups = new[] { _libraryGroup, _appearanceGroup, _privacyGroup, _diagnosticsGroup };
        for (var i = 0; i < groups.Length; i++)
            groups[i].IsVisible = !wide || i == _activeGroupIndex;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            _viewModel.RefreshStatus();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SettingsPage OnAppearing error");
        }
    }

    private View CreateAppearanceCard()
    {
        return CreateCard(new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = AppLayout.SpacingSection,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    Children =
                    {
                        CreateCardTitle("Dark mode"),
                        CreateCardCaption("Switch between the dark and light glass theme")
                    }
                }.Column(0),

                new Switch { VerticalOptions = LayoutOptions.Center }
                    .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.IsDarkMode))
                    .Invoke(s => SemanticProperties.SetDescription(s, "Dark mode"))
                    .GlassSwitch()
                    .Column(1)
            }
        });
    }

    private View CreateDiscreetModeCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = Columns.Define(Star, Auto),
                    ColumnSpacing = AppLayout.SpacingSection,
                    Children =
                    {
                        new VerticalStackLayout
                        {
                            Spacing = AppLayout.SpacingExtraSmall,
                            Children =
                            {
                                CreateCardTitle("Discreet Mode"),
                                CreateCardCaption("Replace track titles, cast and artwork on lock screens, notifications and media controls")
                            }
                        }.Column(0),

                        new Switch { VerticalOptions = LayoutOptions.Center }
                            .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.IsDiscreetModeEnabled))
                            .Invoke(s => SemanticProperties.SetDescription(s, "Discreet mode"))
                            .GlassSwitch()
                            .Column(1)
                    }
                },

                CreateFormLabel("Redaction Scope"),
                new Picker { Title = "Select Redaction Scope" }
                    .Bind(Picker.ItemsSourceProperty, nameof(SettingsViewModel.DiscreetScopeOptions))
                    .Bind(Picker.SelectedItemProperty, nameof(SettingsViewModel.DiscreetScopeDisplay))
                    .Invoke(p => SemanticProperties.SetDescription(p, "Redaction scope"))
                    .AppThemeBinding(Picker.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                    .AppThemeBinding(Picker.TitleColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark),

                new Grid
                {
                    ColumnDefinitions = Columns.Define(Star, Auto),
                    ColumnSpacing = AppLayout.SpacingSection,
                    Children =
                    {
                        new VerticalStackLayout
                        {
                            Spacing = AppLayout.SpacingExtraSmall,
                            Children =
                            {
                                CreateFormLabel("Mask Covers In App"),
                                CreateCardCaption("Cover sensitive artwork with a privacy shield while Discreet Mode is active")
                            }
                        }.Column(0),

                        new Switch { VerticalOptions = LayoutOptions.Center }
                            .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.MaskNsfwCoversInApp))
                            .Invoke(s => SemanticProperties.SetDescription(s, "Mask covers in app"))
                            .GlassSwitch()
                            .Column(1)
                    }
                }
            }
        });
    }

    private View CreateR18LockCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = Columns.Define(Star, Auto),
                    ColumnSpacing = AppLayout.SpacingSection,
                    Children =
                    {
                        new VerticalStackLayout
                        {
                            Spacing = AppLayout.SpacingExtraSmall,
                            Children =
                            {
                                CreateCardTitle("R-18 Shelf Lock"),
                                CreateCardCaption("Require authentication before viewing R-18 works; automatically re-locks when the app goes to background")
                            }
                        }.Column(0),

                        new Switch { VerticalOptions = LayoutOptions.Center }
                            .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.IsR18LockEnabled))
                            .Invoke(s => SemanticProperties.SetDescription(s, "R-18 shelf lock"))
                            .GlassSwitch()
                            .Column(1)
                    }
                },

                CreateFormLabel("Unlock Method"),
                new Picker { Title = "Select Unlock Method" }
                    .Bind(Picker.ItemsSourceProperty, nameof(SettingsViewModel.AuthMethodOptions))
                    .Bind(Picker.SelectedItemProperty, nameof(SettingsViewModel.AuthMethodDisplay))
                    .Invoke(p => SemanticProperties.SetDescription(p, "Unlock method"))
                    .AppThemeBinding(Picker.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
                    .AppThemeBinding(Picker.TitleColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark),

                new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, nameof(SettingsViewModel.PrivacyStatusText))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),

                new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, nameof(SettingsViewModel.SecureStorageWarning))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsSecureStorageWarningVisible))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.WarningLight, AppColors.WarningDark),

                new HorizontalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        GlassTheme.PillButton("Set / Change PIN", AppFontSizes.Body, accent: true, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.ConfigureR18PinCommand)),

                        GlassTheme.PillButton("Lock R-18 Now", AppFontSizes.Body, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.LockR18NowCommand))
                            .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.CanLockR18Now))
                    }
                }
            }
        });
    }

    private View CreateIdentityCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraSmall,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = "Synesthesia Audio", FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark),
                CreateCardCaption("ASMR \u00B7 Voice drama"),
                CreateCardCaption(_viewModel.AppVersionText),

                GlassTheme.PillButton("About & Sources", AppFontSizes.Caption)
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.OpenAboutCommand))
                    .Invoke(b => b.HorizontalOptions = LayoutOptions.Start)
            }
        });
    }

    private Border CreateCard(View content)
    {
        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = AppLayout.GlassCardPadding,
            Content = content
        }.Glass();
    }

    private Label CreateCardTitle(string text)
    {
        return new Label { Text = text, FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
    }

    private Label CreateCardCaption(string text)
    {
        return new Label { Text = text, FontSize = AppFontSizes.Caption }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);
    }

    private Label CreateFormLabel(string text) => GlassTheme.FormLabel(text);

    private View CreateLibrarySourceCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                CreateCardTitle("Library Source"),
                CreateCardCaption("Choose where your voice works live"),

                CreateFormLabel("Storage Source"),

                new Picker
                {
                    Title = "Select Storage Source",
                    ItemsSource = new List<string> { Synesthesia_Audio.Core.StorageTypes.Local, Synesthesia_Audio.Core.StorageTypes.WebDav }
                }
                .Bind(Picker.SelectedItemProperty, nameof(SettingsViewModel.StorageType))
                .AppThemeBinding(Picker.TextColorProperty, AppColors.TextFormInputLight, AppColors.TextFormInputDark)
                .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraLarge,
                    Children =
                    {
                        CreateFormLabel("Base Audio Folder Path"),

                        // Star field, auto button: the path field shrinks on a phone instead of pushing the button off-screen.
                        new Grid
                        {
                            ColumnDefinitions =
                            {
                                new ColumnDefinition(GridLength.Star),
                                new ColumnDefinition(GridLength.Auto)
                            },
                            ColumnSpacing = AppLayout.SpacingLarge,
                            Children =
                            {
                                GlassTheme.FormEntry(placeholder: "e.g. D:\\Audio", isReadOnly: true, fillWidth: true)
                                    .Bind(Entry.TextProperty, nameof(SettingsViewModel.BaseAudioFolderPath))
                                    .Column(0),

                                GlassTheme.PillButton("Browse", AppFontSizes.Body)
                                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.PickFolderCommand))
                                    .Column(1)
                            }
                        }
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsLocalSelected)),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraLarge,
                    Children =
                    {
                        CreateFormLabel("WebDAV Server URL"),
                        GlassTheme.FormEntry(placeholder: "e.g. https://webdav.pcloud.com")
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudServerUrl)),

                        CreateFormLabel("Username"),
                        GlassTheme.FormEntry(placeholder: "WebDAV username")
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudUsername)),

                        CreateFormLabel("Password / Token"),
                        GlassTheme.FormEntry(placeholder: "App-specific password", isPassword: true)
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudPassword)),

                        CreateFormLabel("Remote Library Folder Path"),

                        new Grid
                        {
                            ColumnDefinitions =
                            {
                                new ColumnDefinition(GridLength.Star),
                                new ColumnDefinition(GridLength.Auto)
                            },
                            ColumnSpacing = AppLayout.SpacingLarge,
                            Children =
                            {
                                GlassTheme.FormEntry(placeholder: "e.g. /Audio (leave blank for root)", fillWidth: true)
                                    .Bind(Entry.TextProperty, nameof(SettingsViewModel.BaseAudioFolderPath))
                                    .Column(0),

                                GlassTheme.PillButton("Browse", AppFontSizes.Body)
                                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.BrowseCloudFolderCommand))
                                    .Column(1)
                            }
                        },

                        GlassTheme.PillButton("Test Connection", AppFontSizes.Body, accent: true)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.TestCloudConnectionCommand))
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Start)
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsWebDavSelected)),

                GlassTheme.PillButton("Save & Rescan Library", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.SaveSettingsCommand))
                    .Invoke(b => b.Margin = new Thickness(0, 4, 0, 0))
            }
        });
    }

    private View CreateTranslationCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                CreateCardTitle("Translation"),
                CreateCardCaption("Free Google/Bing chain by default. Switch to your own paid API key for better quality. " +
                                  "Anything translated — tag names, titles and track titles — is sent to those services, " +
                                  "so translating is only done for a work you choose, or during a scan when tag " +
                                  "translation is switched on below."),

                CreateFormLabel("Provider"),

                new Picker
                {
                    Title = "Select Translation Provider",
                    ItemsSource = _viewModel.TranslationProviderOptions
                }
                .Bind(Picker.SelectedItemProperty, nameof(SettingsViewModel.TranslationProvider))
                .AppThemeBinding(Picker.TextColorProperty, AppColors.TextFormInputLight, AppColors.TextFormInputDark)
                .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraLarge,
                    Children =
                    {
                        CreateFormLabel("API Key"),
                        GlassTheme.FormEntry(placeholder: "DeepL key (ends with :fx) or your provider key", isPassword: true)
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.TranslationApiKey)),

                        new VerticalStackLayout
                        {
                            Spacing = AppLayout.SpacingExtraLarge,
                            Children =
                            {
                                CreateFormLabel("Custom Base URL"),
                                GlassTheme.FormEntry(placeholder: "e.g. https://api-free.deepl.com")
                                    .Bind(Entry.TextProperty, nameof(SettingsViewModel.TranslationCustomBaseUrl)),

                                CreateFormLabel("Auth Header Name"),
                                GlassTheme.FormEntry(placeholder: "Authorization")
                                    .Bind(Entry.TextProperty, nameof(SettingsViewModel.TranslationCustomAuthHeader)),

                                CreateFormLabel("Auth Scheme"),
                                GlassTheme.FormEntry(placeholder: "Bearer")
                                    .Bind(Entry.TextProperty, nameof(SettingsViewModel.TranslationCustomAuthScheme))
                            }
                        }
                        .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsCustomTranslationSelected))
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsTranslationKeyVisible)),

                new Label { FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.WordWrap }
                    .Bind(Label.TextProperty, nameof(SettingsViewModel.SecureStorageWarning))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsSecureStorageWarningVisible))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.DangerLight, AppColors.DangerDark),

                new HorizontalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        GlassTheme.PillButton("Save Translation", AppFontSizes.Body, accent: true)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.SaveTranslationSettingsCommand)),

                        GlassTheme.PillButton("Test Translation", AppFontSizes.Body)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.TestTranslationCommand))
                            .Bind(Button.IsEnabledProperty, nameof(SettingsViewModel.IsTestingTranslation), converter: new Converters.InvertedBoolConverter())
                    }
                },

                // Without visible motion a slow provider looks frozen.
                new ActivityIndicator { HeightRequest = 20, WidthRequest = 20 }
                    .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
                    .Bind(ActivityIndicator.IsRunningProperty, nameof(SettingsViewModel.IsTestingTranslation))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsTestingTranslation))
                    .Invoke(a => a.HorizontalOptions = LayoutOptions.Start),

                CreateCardCaption(string.Empty)
                    .Bind(Label.TextProperty, nameof(SettingsViewModel.TranslationStatus))
            }
        });
    }

    private View CreateScrapingCard()
    {
        return CreateCard(new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = AppLayout.SpacingSection,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    Children =
                    {
                        CreateCardTitle("Scraping"),
                        CreateCardCaption("Translate DLsite tags to English during library scans. This sends the " +
                                          "unmapped Japanese tags to Google/Bing. Leave it off to keep your library " +
                                          "local — already-mapped tags still translate without any network call.")
                    }
                }
                .Column(0),

                new Switch { VerticalOptions = LayoutOptions.Center }
                    .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.TranslateDlsiteTags))
                    .Invoke(s => SemanticProperties.SetDescription(s, "Translate DLsite tags"))
                    .GlassSwitch()
                    .Column(1)
            }
        });
    }

    private View CreateTagManagementCard(TagMappingService tagService, LibraryCacheService cacheService, MainViewModel mainViewModel)
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                CreateCardTitle("Tag & Genre Management"),
                CreateCardCaption("Maintain the Japanese-to-English tag dictionary used by the library"),

                new FlexLayout
                {
                    Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
                    Direction = Microsoft.Maui.Layouts.FlexDirection.Row,
                    Children =
                    {
                        GlassTheme.PillButton("Manage Tag Mappings", AppFontSizes.Body, accent: true)
                            .Invoke(b => b.Margin = new Thickness(0, 0, AppLayout.SpacingLarge, AppLayout.SpacingSmall))
                            .Invoke(b => b.Clicked += async (_, _) =>
                            {
                                try
                                {
                                    // Guarded so a double click doesn't push the page twice.
                                    await NavigationGuard.RunAsync(() =>
                                        Shell.Current.Navigation.PushAsync(new TagMappingPage(_tagMappingViewModel, _loggerFactory.CreateLogger<TagMappingPage>())));
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Failed to open tag mapping page");
                                }
                            }),

                        GlassTheme.PillButton("Clean & Reset Bad Tags", AppFontSizes.Body)
                            .Invoke(b => b.Margin = new Thickness(0, 0, 0, AppLayout.SpacingSmall))
                            .Invoke(b => b.Clicked += async (_, _) =>
                            {
                                if (!b.IsEnabled) return;
                                b.IsEnabled = false;
                                try
                                {
                                    await Task.Run(() => cacheService.CleanAndReMapAllWorkGenres(tagService));
                                    mainViewModel.RefreshFromCache();
                                    await DisplayAlert("Tags Cleaned", Services.TagCleanup.SuccessMessage, "OK");
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Tag clean failed");
                                    await DisplayAlert("Tag Cleanup Failed", ex.Message, "OK");
                                }
                                finally
                                {
                                    b.IsEnabled = true;
                                }
                            })
                    }
                }
            }
        });
    }

    private View CreateCacheCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                CreateCardTitle("Cache Management"),
                CreateCardCaption("Clear scraped DLsite metadata so it is fetched again on the next scan"),

                new Button { Text = "Reset RJ Works Cache", HorizontalOptions = LayoutOptions.Start }
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.ResetRjCacheCommand))
                    .AppThemeBinding(Button.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark)
                    .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.DangerBgLight, AppColors.DangerBgDark)
            }
        });
    }

    private View CreateBatteryCard()
    {
        return CreateCard(new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    Children =
                    {
                        CreateCardTitle("Background Stability"),
                        CreateCardCaption("Exclude app from battery optimizations to prevent audio playback from stopping in the background."),
                        new HorizontalStackLayout
                        {
                            Spacing = AppLayout.SpacingSmall,
                            Margin = new Thickness(0, 5, 0, 0),
                            Children =
                            {
                                new Label { Text = "Status: ", FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold }
                                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
                                new Label { FontSize = AppFontSizes.Caption, FontAttributes = AppFonts.Bold }
                                    .Bind(Label.TextProperty, nameof(SettingsViewModel.BatteryStatusText))
                                    .Bind(Label.TextColorProperty, nameof(SettingsViewModel.BatteryStatusColor))
                            }
                        }
                    }
                }
                .Column(0),

                GlassTheme.PillButton("Configure", AppFontSizes.Body, accent: true)
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.RequestBatteryExemptionCommand))
                    .Invoke(b => b.VerticalOptions = LayoutOptions.Center)
                    .Column(1)
            }
        })
        .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsBatteryCardVisible));
    }

    private View CreateLogsCard()
    {
        return CreateCard(new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    Children =
                    {
                        CreateCardTitle("Application Logs"),
                        CreateCardCaption("Review diagnostics for scans, playback, cloud streaming and scraping"),
                        new Label { FontSize = AppFontSizes.Caption }
                            .Bind(Label.TextProperty, nameof(SettingsViewModel.LogSummary))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }
                .Column(0),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        GlassTheme.PillButton("View Logs", AppFontSizes.ButtonMedium, accent: true, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.ViewLogsCommand))
                            // Fills its column rather than a fixed width so it shrinks on narrow layouts.
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill),

                        GlassTheme.PillButton("Copy Logs", AppFontSizes.ButtonMedium, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.CopyLogsCommand))
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill)
                    }
                }
                .Column(1)
            }
        });
    }

    protected override bool OnBackButtonPressed()
    {
        _ = GoBackAsync(_logger);
        return true;
    }

    // Static so the fire-and-forget back navigation doesn't depend on the page still being alive.
    private static async Task GoBackAsync(ILogger logger)
    {
        try
        {
            if (Shell.Current.Navigation.NavigationStack.Count > 1)
                await Shell.Current.Navigation.PopAsync();
            else
                await Shell.Current.GoToAsync("//Library");
        }
        catch (Exception ex)
        {
            try { await Shell.Current.GoToAsync("//Library"); }
            catch (Exception fallbackEx) { logger.LogDebug(fallbackEx, "Fallback navigation to the library failed"); }
            logger.LogWarning(ex, "Back navigation failed");
        }
    }
}
