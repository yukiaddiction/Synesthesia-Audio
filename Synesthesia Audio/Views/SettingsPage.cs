using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Converters;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// 5-category Settings workspace:
/// 0) Library & Storage, 1) Translation & Tags, 2) Appearance, 3) Privacy & Lock, 4) Diagnostics & About.
/// Uses joined segmented capsules for mutually exclusive choices, desktop category rail + phone jump strip,
/// honest disabled/capability cues, and folds About & Sources (EDRDG attribution) cleanly under Diagnostics & About.
/// </summary>
public class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;
    private readonly AudioService _audioService;
    private readonly GlassScaffold _scaffold;

    private readonly VerticalStackLayout[] _groups;
    private readonly GlassNavItem[] _railItems;
    private readonly Button[] _compactChips;
    private readonly VerticalStackLayout _scrollContent;

    private readonly GlassSegmentedControl _storageSegment;
    private readonly GlassSegmentedControl _providerSegment;
    private readonly GlassSegmentedControl _discreetScopeSegment;

    private int _activeGroupIndex;

    private readonly ILogger<SettingsPage> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly TagMappingViewModel _tagMappingViewModel;

    public SettingsPage(
        SettingsViewModel viewModel,
        AudioService audioService,
        TagMappingService tagService,
        LibraryCacheService cacheService,
        MainViewModel mainViewModel,
        TagMappingViewModel tagMappingViewModel,
        ILoggerFactory loggerFactory)
    {
        _tagMappingViewModel = tagMappingViewModel;
        _audioService = audioService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<SettingsPage>();
        BindingContext = _viewModel = viewModel;

        this.Bind(ContentPage.TitleProperty, nameof(SettingsViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        _scaffold = new GlassScaffold("Settings", "Storage, translation, privacy and diagnostics", showBottomNav: true);

        _storageSegment = new GlassSegmentedControl(
            30,
            (StorageTypes.Local, "Local Folder", () => _viewModel.StorageType = StorageTypes.Local),
            (StorageTypes.WebDav, "WebDAV Cloud", () => _viewModel.StorageType = StorageTypes.WebDav));

        _providerSegment = new GlassSegmentedControl(
            30,
            (TranslationProviders.GTranslate, "GTranslate", () => _viewModel.TranslationProvider = TranslationProviders.GTranslate),
            (TranslationProviders.DeepL, "DeepL", () => _viewModel.TranslationProvider = TranslationProviders.DeepL),
            (TranslationProviders.Custom, "Custom", () => _viewModel.TranslationProvider = TranslationProviders.Custom));

        _discreetScopeSegment = new GlassSegmentedControl(
            30,
            ("R-18 works only", "R-18 works only", () => _viewModel.DiscreetScopeDisplay = "R-18 works only"),
            ("All works", "All works", () => _viewModel.DiscreetScopeDisplay = "All works"));

        var libraryGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("LIBRARY & STORAGE"), CreateLibrarySourceCard() }
        };

        var translationGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children =
            {
                GlassTheme.SectionLabel("TRANSLATION & TAGS"),
                CreateTranslationCard(),
                CreateScrapingCard(),
                CreateTagManagementCard(tagService, cacheService, mainViewModel)
            }
        };

        var appearanceGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("APPEARANCE"), CreateAppearanceCard() }
        };

        var privacyGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("PRIVACY & R-18 LOCK"), CreateDiscreetModeCard(), CreateR18LockCard() }
        };

        var diagnosticsGroup = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            Children = { GlassTheme.SectionLabel("DIAGNOSTICS & ABOUT"), CreateCacheCard(), CreateBatteryCard(), CreateLogsCard(), CreateAboutCard() }
        };

        _groups = new[] { libraryGroup, translationGroup, appearanceGroup, privacyGroup, diagnosticsGroup };

        var titles = new[] { "Library & Storage", "Translation & Tags", "Appearance", "Privacy & Lock", "Diagnostics & About" };
        _railItems = new GlassNavItem[titles.Length];
        _compactChips = new Button[titles.Length];

        var railStack = new VerticalStackLayout { Spacing = 2 };
        var compactStripStack = new HorizontalStackLayout { Spacing = 6 };

        for (var i = 0; i < titles.Length; i++)
        {
            var idx = i;
            _railItems[i] = new GlassNavItem(titles[i], (_, _) => SelectGroup(idx));
            railStack.Children.Add(_railItems[i]);

            var chip = GlassTheme.PillButton(titles[i], AppFontSizes.Caption, height: 32);
            chip.Padding = new Thickness(12, 0);
            chip.Clicked += (_, _) => SelectGroup(idx);
            _compactChips[i] = chip;
            compactStripStack.Children.Add(chip);
        }

        var compactChipBar = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            Margin = new Thickness(0, 0, 0, 8),
            Content = compactStripStack
        };

        _scrollContent = new VerticalStackLayout
        {
            Spacing = AppLayout.GlassSectionGap,
            MaximumWidthRequest = 800,
            HorizontalOptions = LayoutOptions.Fill,
            Children = { libraryGroup, translationGroup, appearanceGroup, privacyGroup, diagnosticsGroup }
        };

        var scroll = new ScrollView { Content = _scrollContent };

        var rail = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(10),
            IsVisible = false,
            VerticalOptions = LayoutOptions.Start,
            Content = railStack
        }.Glass(strong: true, elevated: true);

        var rightPane = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Children =
            {
                compactChipBar.Row(0),
                scroll.Row(1)
            }
        };

        var body = new Grid
        {
            Padding = new Thickness(16, 4, 16, 0),
            ColumnDefinitions = { new ColumnDefinition(new GridLength(0)), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 0,
            Children =
            {
                rail.Column(0),
                rightPane.Column(1)
            }
        };

        var compactPlayerHost = new Grid { Children = { new FloatingPlayerBar(audioService, cacheService, aboveBottomNav: true) } };
        var dockHost = new Grid { Children = { new TransportDock(audioService, cacheService) }, IsVisible = false };

        _scaffold.LayoutModeChanged += (_, wide) =>
        {
            body.ColumnDefinitions[0].Width = wide
                ? new GridLength(AppBreakpoints.SettingsRailWidth)
                : new GridLength(0);
            body.ColumnSpacing = wide ? AppLayout.SpacingSection : 0;

            rail.IsVisible = wide;
            compactChipBar.IsVisible = !wide;
            compactPlayerHost.IsVisible = !wide;
            dockHost.IsVisible = wide;
            UpdateBottomReserves();
        };

        _scaffold.SetBody(body);
        _scaffold.AddOverlay(compactPlayerHost);
        _scaffold.AddOverlay(dockHost);

        Content = _scaffold;

        SelectGroup(0);
        SyncSegmentedControls();
        UpdateBottomReserves();
    }

    private void SelectGroup(int index)
    {
        _activeGroupIndex = index;

        for (var i = 0; i < _groups.Length; i++)
        {
            var active = i == _activeGroupIndex;
            _groups[i].IsVisible = active;
            _railItems[i].SetActive(active);
            _compactChips[i].GlassPill(accent: active);
        }
    }

    private void SyncSegmentedControls()
    {
        _storageSegment.SetActive(_viewModel.StorageType);
        _providerSegment.SetActive(_viewModel.TranslationProvider);
        _discreetScopeSegment.SetActive(_viewModel.DiscreetScopeDisplay);
    }

    private void UpdateBottomReserves()
    {
        var hasPlayer = _audioService.CurrentTrack != null;
        double bottom = _scaffold.IsWide
            ? (hasPlayer ? AppLayout.PlayerReserveDesktop : 24)
            : (hasPlayer ? AppLayout.PlayerReserveCompactWithNav : AppLayout.BottomNavReserve);

        _scrollContent.Padding = new Thickness(0, 0, 0, bottom);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.StorageType)
            or nameof(SettingsViewModel.TranslationProvider)
            or nameof(SettingsViewModel.DiscreetScopeDisplay))
        {
            MainThread.BeginInvokeOnMainThread(SyncSegmentedControls);
        }
    }

    private void OnAudioPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(UpdateBottomReserves);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        _audioService.PropertyChanged += OnAudioPropertyChanged;

        try
        {
            _viewModel.RefreshStatus();
            SyncSegmentedControls();
            UpdateBottomReserves();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SettingsPage OnAppearing error");
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _audioService.PropertyChanged -= OnAudioPropertyChanged;
        base.OnDisappearing();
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
                        CreateCardTitle("Dark Glass Mode"),
                        CreateCardCaption("Switch between the deep ocean dark glass and crisp light glass themes across the whole listening room.")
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
                                CreateCardCaption("Replace track titles, cast and artwork on OS lock screens, notifications and media controls.")
                            }
                        }.Column(0),

                        new Switch { VerticalOptions = LayoutOptions.Center }
                            .Bind(Switch.IsToggledProperty, nameof(SettingsViewModel.IsDiscreetModeEnabled))
                            .Invoke(s => SemanticProperties.SetDescription(s, "Discreet mode"))
                            .GlassSwitch()
                            .Column(1)
                    }
                },

                GlassTheme.HairlineHorizontal(new Thickness(0, 2)),

                CreateFormLabel("Redaction Scope"),
                _discreetScopeSegment,

                GlassTheme.HairlineHorizontal(new Thickness(0, 2)),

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
                                CreateCardCaption("Overlay a privacy shield on sensitive artwork; individual works still have a temporary Reveal toggle on the cover.")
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
                                CreateCardCaption("Require authentication before viewing R-18 works or playing mixed R-18 playlists. Automatically re-locks when the app goes to background.")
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

                new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                    Padding = new Thickness(12, 8),
                    Content = new Label { FontSize = AppFontSizes.Caption }
                        .Bind(Label.TextProperty, nameof(SettingsViewModel.PrivacyStatusText))
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                }.GlassRecessed(),

                new Label { FontSize = AppFontSizes.Caption }
                    .Bind(Label.TextProperty, nameof(SettingsViewModel.SecureStorageWarning))
                    .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsSecureStorageWarningVisible))
                    .AppThemeBinding(Label.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark),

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

    private View CreateAboutCard()
    {
        return CreateCard(new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = AppLayout.SpacingLarge,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingExtraSmall,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        CreateCardTitle("About, Name Data & Licences"),
                        CreateCardCaption($"Synesthesia Audio \u00B7 {_viewModel.AppVersionText}"),
                        CreateCardCaption("EDRDG JMnedict (CC BY-SA 4.0) freshness date & third-party licence notices.")
                    }
                }.Column(0),

                GlassTheme.PillButton("About & Sources \u2192", AppFontSizes.Caption, height: AppLayout.ButtonHeightCompact)
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.OpenAboutCommand))
                    .Invoke(b => b.VerticalOptions = LayoutOptions.Center)
                    .Column(1)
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

    private static Label CreateCardTitle(string text) =>
        new Label { Text = text, FontSize = AppFontSizes.GroupTitle, FontAttributes = AppFonts.Bold }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

    private static Label CreateCardCaption(string text) =>
        new Label { Text = text, FontSize = AppFontSizes.Caption, LineBreakMode = LineBreakMode.WordWrap }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

    private static Label CreateFormLabel(string text) => GlassTheme.FormLabel(text);

    private View CreateLibrarySourceCard()
    {
        return CreateCard(new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingExtraLarge,
            Children =
            {
                CreateCardTitle("Library Storage Source"),
                CreateCardCaption("Choose where your voice works live. Local and WebDAV paths are kept separate so switching never overwrites either path."),

                _storageSegment,

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        CreateFormLabel("Base Audio Folder Path"),
                        new Grid
                        {
                            ColumnDefinitions = Columns.Define(Star, Auto),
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
                        },
                        new Border
                        {
                            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                            Padding = new Thickness(12, 8),
                            Content = CreateCardCaption("Direct file playback \u00B7 Supports exporting synesthesia.json sidecars into local work folders. Audio files are never modified.")
                        }.GlassRecessed()
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsLocalSelected)),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        CreateFormLabel("WebDAV Server URL"),
                        GlassTheme.FormEntry(placeholder: "e.g. https://webdav.pcloud.com")
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudServerUrl)),

                        CreateFormLabel("Username"),
                        GlassTheme.FormEntry(placeholder: "WebDAV username")
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudUsername)),

                        CreateFormLabel("Password / Token (OS Secure Store)"),
                        GlassTheme.FormEntry(placeholder: "App-specific password", isPassword: true)
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.CloudPassword)),

                        CreateFormLabel("Remote Library Folder Path"),
                        new Grid
                        {
                            ColumnDefinitions = Columns.Define(Star, Auto),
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

                        new Border
                        {
                            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                            Padding = new Thickness(12, 8),
                            Content = CreateCardCaption("Read-only cloud streaming via authenticated loopback proxy. Android blocks plain http:// WebDAV servers; sidecar export is unavailable on WebDAV.")
                        }.GlassRecessed(),

                        GlassTheme.PillButton("Test Connection", AppFontSizes.Body)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.TestCloudConnectionCommand))
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Start)
                    }
                }
                .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsWebDavSelected)),

                GlassTheme.HairlineHorizontal(new Thickness(0, 2)),

                GlassTheme.PillButton("Save & Rescan Library", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                    .Bind(Button.CommandProperty, nameof(SettingsViewModel.SaveSettingsCommand))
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
                CreateCardTitle("Translation Provider"),
                CreateCardCaption("Titles, tags and scripts are sent to the selected provider only when you request translation. Voice actor and circle names are romanized locally and never sent externally."),

                _providerSegment,

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        CreateFormLabel("API Key"),
                        GlassTheme.FormEntry(placeholder: "DeepL key (ends with :fx) or your provider key", isPassword: true)
                            .Bind(Entry.TextProperty, nameof(SettingsViewModel.TranslationApiKey)),

                        new VerticalStackLayout
                        {
                            Spacing = AppLayout.SpacingLarge,
                            Children =
                            {
                                CreateFormLabel("Custom Base URL (HTTPS required except localhost)"),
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
                    .AppThemeBinding(Label.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark),

                new HorizontalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    Children =
                    {
                        GlassTheme.PillButton("Save Provider", AppFontSizes.Body, accent: true)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.SaveTranslationSettingsCommand)),

                        GlassTheme.PillButton("Test Translation", AppFontSizes.Body)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.TestTranslationCommand))
                            .Bind(Button.IsEnabledProperty, nameof(SettingsViewModel.IsTestingTranslation), converter: InvertedBoolConverter.Instance)
                    }
                },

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
                        CreateCardTitle("Auto-Translate Unmapped DLsite Tags"),
                        CreateCardCaption("Off by default to keep library scans local. Already-mapped tags always translate offline from your local dictionary without network calls.")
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
                CreateCardTitle("Offline Tag Dictionary"),
                CreateCardCaption("Maintain the local Japanese-to-English tag mappings applied to your library."),

                new FlexLayout
                {
                    Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
                    Direction = Microsoft.Maui.Layouts.FlexDirection.Row,
                    Children =
                    {
                        GlassTheme.PillButton("Manage Tag Mappings \u2192", AppFontSizes.Body, accent: true)
                            .Invoke(b => b.Margin = new Thickness(0, 0, AppLayout.SpacingLarge, AppLayout.SpacingSmall))
                            .Invoke(b => b.Clicked += async (_, _) =>
                            {
                                try
                                {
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
            Spacing = AppLayout.SpacingLarge,
            Children =
            {
                CreateCardTitle("Cache Management"),
                CreateCardCaption("Clear scraped DLsite metadata so works re-fetch on the next scan. Your audio files on disk are never touched."),

                new HorizontalStackLayout
                {
                    Spacing = 12,
                    Children =
                    {
                        GlassTheme.DangerPill("Reset RJ Works Cache", AppFontSizes.Body, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.ResetRjCacheCommand))
                            .Bind(VisualElement.IsEnabledProperty, nameof(SettingsViewModel.CanResetRjCache)),

                        new Label
                        {
                            Text = "Unavailable while a scan is running.",
                            FontSize = AppFontSizes.Caption,
                            VerticalOptions = LayoutOptions.Center
                        }
                        .Bind(VisualElement.IsVisibleProperty, nameof(SettingsViewModel.IsScanningLibrary))
                        .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }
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
                        CreateCardTitle("Background Playback Stability"),
                        CreateCardCaption("Exclude the app from Android battery optimizations to prevent background audio from stopping."),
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
                }.Column(0),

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
                        CreateCardCaption("Review redacted diagnostics for scans, playback, WebDAV proxy and scraping."),
                        new Label { FontSize = AppFontSizes.Caption }
                            .Bind(Label.TextProperty, nameof(SettingsViewModel.LogSummary))
                            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark)
                    }
                }.Column(0),

                new VerticalStackLayout
                {
                    Spacing = AppLayout.SpacingLarge,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        GlassTheme.PillButton("View Logs \u2192", AppFontSizes.ButtonMedium, accent: true, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.ViewLogsCommand))
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill),

                        GlassTheme.PillButton("Copy Logs", AppFontSizes.ButtonMedium, height: AppLayout.ButtonHeightCompact)
                            .Bind(Button.CommandProperty, nameof(SettingsViewModel.CopyLogsCommand))
                            .Invoke(b => b.HorizontalOptions = LayoutOptions.Fill)
                    }
                }.Column(1)
            }
        });
    }

    protected override bool OnBackButtonPressed()
    {
        _ = GoBackAsync(_logger);
        return true;
    }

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
