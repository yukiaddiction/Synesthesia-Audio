using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views;

public class EditWorkPage : ContentPage
{
    private readonly WorkMetadata _work;
    private readonly LibraryCacheService _cacheService;
    private readonly ScanFolderService _scanFolderService;
    private readonly SettingsService _settingsService;
    private readonly Action _onSaved;

    private readonly Picker _sourcePicker;
    private readonly Entry _lookupEntry;
    private readonly Button _fetchButton;
    private readonly Entry _titleEntry;
    private readonly Entry _translatedTitleEntry;
    private readonly Label _circleLabel;
    private readonly Entry _circleEntry;
    private readonly Label _vaLabel;
    private readonly Entry _vaEntry;
    private readonly Label _seriesLabel;
    private readonly Entry _seriesEntry;
    private readonly Entry _releaseDateEntry;
    private readonly Entry _genreEntry;
    private readonly Entry _coverPathEntry;
    private readonly Image _coverPreview;
    private readonly Switch _nsfwSwitch;
    private string _fetchedProductId;
    private string _fetchedSourceUrl;
    private bool _isSaving;
    private bool _isFetching;

    private readonly ILogger<EditWorkPage> _logger;

    private static readonly string[] SourceDisplayOptions =
        WorkSources.All.Select(WorkSources.DisplayName).ToArray();

    public EditWorkPage(
        WorkMetadata work,
        LibraryCacheService cacheService,
        ScanFolderService scanFolderService,
        SettingsService settingsService,
        Action onSaved,
        ILogger<EditWorkPage> logger)
    {
        _logger = logger;
        _work = work;
        _cacheService = cacheService;
        _scanFolderService = scanFolderService;
        _settingsService = settingsService;
        _onSaved = onSaved;
        _fetchedProductId = work.ProductId;
        _fetchedSourceUrl = work.SourceUrl;

        Title = "Edit Work Info";
        Shell.SetNavBarIsVisible(this, false);

        _sourcePicker = new Picker
        {
            Title = "Source / Preset",
            ItemsSource = SourceDisplayOptions,
            SelectedItem = WorkSources.DisplayName(work.EffectiveSourceType)
        }
        .AppThemeBinding(Picker.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
        .AppThemeBinding(Picker.TitleColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark);

        _lookupEntry = CreateEntry(
            !string.IsNullOrEmpty(work.SourceUrl) ? work.SourceUrl : work.ProductId,
            "RJ123456 or https://booth.pm/en/items/...");
        _fetchButton = GlassTheme.PillButton("Fetch", AppFontSizes.Body, accent: true);
        _fetchButton.Clicked += OnFetchMetadataClicked;

        _titleEntry = CreateEntry(work.Title, "Title");
        _translatedTitleEntry = CreateEntry(work.TranslatedTitle, "Translated Title");
        _circleLabel = CreateFormLabel("Circle / Maker");
        _circleEntry = CreateEntry(work.Circle, "Circle / Shop / Agency");
        _vaLabel = CreateFormLabel("Cast / Voice Actor");
        _vaEntry = CreateEntry(work.VA, "Voice Actor / Talent");
        _seriesLabel = CreateFormLabel("Series / Event");
        _seriesEntry = CreateEntry(work.Series, "Series, Season or Event (optional)");
        _releaseDateEntry = CreateEntry(work.ReleaseDate, "Release Date (e.g. 2025-08-14)");
        _genreEntry = CreateEntry(work.Genre, "Genres / Tags (comma separated)");
        _coverPathEntry = CreateEntry(work.CoverImagePath, "Cover Image Path");
        _coverPathEntry.IsReadOnly = true;

        _sourcePicker.SelectedIndexChanged += (_, _) => ApplyPresetLabels();
        ApplyPresetLabels();

        _coverPreview = new Image
        {
            Aspect = Aspect.AspectFill,
            HeightRequest = 120,
            WidthRequest = 120,
            Source = string.IsNullOrWhiteSpace(work.CoverImagePath) ? null : ImageSource.FromFile(work.CoverImagePath)
        };
        var coverPreviewBox = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            StrokeThickness = 1,
            HeightRequest = 120,
            WidthRequest = 120,
            HorizontalOptions = LayoutOptions.Start,
            BackgroundColor = AppColors.CoverPlaceholder,
            Content = _coverPreview
        };

        _nsfwSwitch = new Switch { IsToggled = work.IsNsfw }
            .Invoke(s => SemanticProperties.SetDescription(s, "Adult content"))
            .GlassSwitch();

        var isLocalWork = !StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType) &&
                          !string.IsNullOrEmpty(work.FolderPath) &&
                          Directory.Exists(work.FolderPath);

        var exportSidecarButton = GlassTheme.PillButton("Export synesthesia.json", AppFontSizes.Caption, height: 34)
            .Invoke(btn =>
            {
                btn.IsEnabled = isLocalWork;
                btn.HorizontalOptions = LayoutOptions.Start;
                btn.Clicked += OnExportSidecarClicked;
            });

        var sidecarHint = new Label
        {
            Text = isLocalWork
                ? "Writes portable metadata beside your local work files. Audio files are never renamed."
                : "Unavailable on WebDAV \u2014 cloud libraries are read-only.",
            FontSize = AppFontSizes.Caption,
            LineBreakMode = LineBreakMode.WordWrap
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

        // Cancel is neutral glass (never danger crimson); Save is the single primary accent button.
        var actions = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = 14,
            Children =
            {
                GlassTheme.PillButton("Cancel", AppFontSizes.BodyBold, accent: false, height: AppLayout.ButtonHeightDefault)
                    .Column(0)
                    .Invoke(btn => btn.Clicked += OnCancelClicked),

                GlassTheme.PillButton("Save Changes", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                    .Column(1)
                    .Invoke(btn => btn.Clicked += OnSaveClicked)
            }
        };

        Border BuildSection(string heading, params View[] children)
        {
            var stack = new VerticalStackLayout { Spacing = 10 };
            stack.Children.Add(GlassTheme.SectionLabel(heading).Invoke(l => l.Margin = new Thickness(0, 0, 0, 2)));
            foreach (var child in children) stack.Children.Add(child);
            return new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassFooterRadius },
                Padding = new Thickness(14),
                Content = stack
            }.GlassRecessed();
        }

        var sourceSection = BuildSection(
            "1 \u00B7 SOURCE & QUICK LOOKUP",
            CreateFormLabel("Source / Metadata Preset"),
            _sourcePicker,
            CreateFormLabel("Quick Lookup (DLsite RJ Code or Booth URL / ID)"),
            new Grid
            {
                ColumnDefinitions = Columns.Define(Star, Auto),
                ColumnSpacing = AppLayout.SpacingLarge,
                Children = { _lookupEntry.Column(0), _fetchButton.Column(1) }
            },
            new Label
            {
                Text = "Quick fetch supports DLsite RJ codes and Booth item URLs/IDs only.",
                FontSize = AppFontSizes.Caption
            }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark));

        var creditsSection = BuildSection(
            "2 \u00B7 IDENTITY & CREDITS",
            CreateFormLabel("Title"),
            _titleEntry,
            CreateFormLabel("Translated Title"),
            _translatedTitleEntry,
            _circleLabel,
            _circleEntry,
            _vaLabel,
            _vaEntry,
            _seriesLabel,
            _seriesEntry,
            CreateFormLabel("Release Date"),
            _releaseDateEntry,
            CreateFormLabel("Genres / Tags (comma separated)"),
            _genreEntry);

        var artworkSection = BuildSection(
            "3 \u00B7 ARTWORK & AGE RATING",
            CreateFormLabel("Cover Image"),
            coverPreviewBox,
            new Grid
            {
                ColumnDefinitions = Columns.Define(Star, Auto, Auto),
                ColumnSpacing = AppLayout.SpacingLarge,
                Children =
                {
                    _coverPathEntry.Column(0),
                    GlassTheme.PillButton("Browse", AppFontSizes.Body)
                        .Column(1)
                        .Invoke(btn => btn.Clicked += OnBrowseCoverClicked),
                    GlassTheme.PillButton("Clear", AppFontSizes.Body)
                        .Column(2)
                        .Invoke(btn => btn.Clicked += (_, _) =>
                        {
                            _coverPathEntry.Text = string.Empty;
                            _coverPreview.Source = null;
                        })
                }
            },
            GlassTheme.HairlineHorizontal(new Thickness(0, 2)),
            new Grid
            {
                ColumnDefinitions = Columns.Define(Star, Auto),
                Children =
                {
                    CreateFormLabel("Age Restriction (R-18 / NSFW)")
                        .Column(0)
                        .Invoke(l => l.VerticalOptions = LayoutOptions.Center),
                    _nsfwSwitch.Column(1)
                }
            });

        var sidecarSection = BuildSection(
            "4 \u00B7 PORTABLE SIDECAR",
            sidecarHint,
            exportSidecarButton);

        var sheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            MaximumWidthRequest = 680,
            HorizontalOptions = LayoutOptions.Fill,
            Padding = new Thickness(18),
            Content = new VerticalStackLayout
            {
                Spacing = 14,
                Children =
                {
                    sourceSection,
                    creditsSection,
                    artworkSection,
                    sidecarSection,
                    GlassTheme.HairlineHorizontal(new Thickness(0, 2)),
                    actions
                }
            }
        }.Glass(strong: true, elevated: true);

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 6, 16, 24),
                Children = { sheet }
            }
        };

        var scaffold = new GlassScaffold("Edit Work Info", "Updates library cache only \u00B7 Files on disk are untouched", back: true, menu: false, showSidebar: false);
        scaffold.SetBody(scroll);
        Content = scaffold;
    }

    private string SelectedSourceCode => WorkSources.FromDisplayName(_sourcePicker.SelectedItem as string);

    private void ApplyPresetLabels()
    {
        switch (SelectedSourceCode)
        {
            case WorkSources.VTuber:
                _circleLabel.Text = "Agency / Shop / Channel";
                _vaLabel.Text = "Talent / Voice Actor";
                _seriesLabel.Text = "Event / Season / Voice Pack Series";
                break;
            case WorkSources.Booth:
                _circleLabel.Text = "Booth Shop / Creator";
                _vaLabel.Text = "Voice Actor / Cast";
                _seriesLabel.Text = "Series / Collection";
                break;
            case WorkSources.DramaCd:
                _circleLabel.Text = "Label / Publisher";
                _vaLabel.Text = "Cast / Voice Actors";
                _seriesLabel.Text = "Series / Volume";
                break;
            default:
                _circleLabel.Text = "Circle / Maker";
                _vaLabel.Text = "Cast / Voice Actor";
                _seriesLabel.Text = "Series / Event";
                break;
        }
    }

    private bool HasUnsavedChanges() =>
        !string.Equals(_titleEntry.Text?.Trim() ?? string.Empty, _work.Title ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_translatedTitleEntry.Text?.Trim() ?? string.Empty, _work.TranslatedTitle ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_circleEntry.Text?.Trim() ?? string.Empty, _work.Circle ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_vaEntry.Text?.Trim() ?? string.Empty, _work.VA ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_seriesEntry.Text?.Trim() ?? string.Empty, _work.Series ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_releaseDateEntry.Text?.Trim() ?? string.Empty, _work.ReleaseDate ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_genreEntry.Text?.Trim() ?? string.Empty, _work.Genre ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(_coverPathEntry.Text?.Trim() ?? string.Empty, _work.CoverImagePath ?? string.Empty, StringComparison.Ordinal) ||
        !string.Equals(SelectedSourceCode, _work.EffectiveSourceType, StringComparison.OrdinalIgnoreCase) ||
        _nsfwSwitch.IsToggled != _work.IsNsfw;

    private static Entry CreateEntry(string? text, string placeholder) =>
        GlassTheme.FormEntry(text, placeholder)
            .Invoke(e => SemanticProperties.SetDescription(e, placeholder));

    private static Label CreateFormLabel(string text) => GlassTheme.FormLabel(text);

    private async void OnFetchMetadataClicked(object? sender, EventArgs e)
    {
        if (_isFetching) return;
        var input = _lookupEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(input))
        {
            await DisplayAlert("Lookup", "Enter a DLsite RJ code (e.g. RJ123456) or Booth URL/ID.", "OK");
            return;
        }

        _isFetching = true;
        _fetchButton.IsEnabled = false;
        _fetchButton.Text = "...";
        try
        {
            var rjMatch = System.Text.RegularExpressions.Regex.Match(input, @"RJ\d{6,8}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (rjMatch.Success)
            {
                var rjCode = rjMatch.Value.ToUpperInvariant();
                var meta = await _scanFolderService.FetchDlsiteMetadataAsync(rjCode, _work.FolderPath);
                if (string.IsNullOrWhiteSpace(meta.Title))
                {
                    await DisplayAlert("Not Found", $"Could not fetch DLsite metadata for {rjCode}.", "OK");
                    return;
                }

                _sourcePicker.SelectedItem = WorkSources.DisplayName(WorkSources.DLsite);
                _fetchedProductId = rjCode;
                _titleEntry.Text = meta.Title;
                if (!string.IsNullOrWhiteSpace(meta.TranslatedTitle)) _translatedTitleEntry.Text = meta.TranslatedTitle;
                if (!string.IsNullOrWhiteSpace(meta.Circle)) _circleEntry.Text = meta.Circle;
                if (!string.IsNullOrWhiteSpace(meta.VA)) _vaEntry.Text = meta.VA;
                if (!string.IsNullOrWhiteSpace(meta.Genre)) _genreEntry.Text = meta.Genre;
                if (!string.IsNullOrWhiteSpace(meta.AgeRating)) _nsfwSwitch.IsToggled = AgeRatings.IsNsfw(meta.AgeRating);
                if (!string.IsNullOrWhiteSpace(meta.CoverImagePath))
                {
                    _coverPathEntry.Text = meta.CoverImagePath;
                    _coverPreview.Source = ImageSource.FromFile(meta.CoverImagePath);
                }
                return;
            }

            var boothId = BoothParser.ExtractItemId(input);
            if (boothId != null)
            {
                var meta = await _scanFolderService.FetchBoothMetadataAsync(boothId, _work.FolderPath);
                if (string.IsNullOrWhiteSpace(meta.Title))
                {
                    await DisplayAlert("Not Found", $"Could not fetch Booth metadata for item {boothId}.", "OK");
                    return;
                }

                _sourcePicker.SelectedItem = WorkSources.DisplayName(WorkSources.Booth);
                _fetchedProductId = BoothParser.ToProductId(boothId);
                _fetchedSourceUrl = meta.SourceUrl ?? string.Empty;
                _titleEntry.Text = meta.Title;
                if (!string.IsNullOrWhiteSpace(meta.Circle)) _circleEntry.Text = meta.Circle;
                if (!string.IsNullOrWhiteSpace(meta.Genre)) _genreEntry.Text = meta.Genre;
                if (!string.IsNullOrWhiteSpace(meta.AgeRating)) _nsfwSwitch.IsToggled = AgeRatings.IsNsfw(meta.AgeRating);
                if (!string.IsNullOrWhiteSpace(meta.CoverImagePath))
                {
                    _coverPathEntry.Text = meta.CoverImagePath;
                    _coverPreview.Source = ImageSource.FromFile(meta.CoverImagePath);
                }
                return;
            }

            await DisplayAlert("Unrecognized ID", "Paste a DLsite RJ code (e.g. RJ01234567) or a Booth item URL/ID (e.g. https://booth.pm/en/items/1234567).", "OK");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Quick metadata fetch failed");
            await DisplayAlert("Fetch Failed", ex.Message, "OK");
        }
        finally
        {
            _isFetching = false;
            _fetchButton.IsEnabled = true;
            _fetchButton.Text = "Fetch";
        }
    }

    private async void OnExportSidecarClicked(object? sender, EventArgs e)
    {
        try
        {
            if (string.IsNullOrEmpty(_work.FolderPath) || !Directory.Exists(_work.FolderPath))
            {
                await DisplayAlert("Unavailable", "Sidecar export is only available for local work folders.", "OK");
                return;
            }

            var sidecar = new SidecarMetadata
            {
                Title = _titleEntry.Text?.Trim(),
                TranslatedTitle = string.IsNullOrWhiteSpace(_translatedTitleEntry.Text) ? null : _translatedTitleEntry.Text.Trim(),
                Circle = string.IsNullOrWhiteSpace(_circleEntry.Text) ? null : _circleEntry.Text.Trim(),
                VA = string.IsNullOrWhiteSpace(_vaEntry.Text) ? null : _vaEntry.Text.Trim(),
                Series = string.IsNullOrWhiteSpace(_seriesEntry.Text) ? null : _seriesEntry.Text.Trim(),
                ReleaseDate = string.IsNullOrWhiteSpace(_releaseDateEntry.Text) ? null : _releaseDateEntry.Text.Trim(),
                Genre = string.IsNullOrWhiteSpace(_genreEntry.Text) ? null : _genreEntry.Text.Trim(),
                AgeRating = _nsfwSwitch.IsToggled ? AgeRatings.Nsfw : AgeRatings.Sfw,
                SourceType = SelectedSourceCode,
                ProductId = string.IsNullOrWhiteSpace(_fetchedProductId) ? null : _fetchedProductId,
                SourceUrl = string.IsNullOrWhiteSpace(_fetchedSourceUrl) ? null : _fetchedSourceUrl
            };

            var targetPath = System.IO.Path.Combine(_work.FolderPath, SidecarMetadata.PrimaryFileName);
            await File.WriteAllTextAsync(targetPath, sidecar.Serialize());
            await DisplayAlert("Sidecar Saved", $"Saved {SidecarMetadata.PrimaryFileName} inside this work's folder.", "OK");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Exporting sidecar metadata failed");
            await DisplayAlert("Export Failed", ex.Message, "OK");
        }
    }

    private async void OnBrowseCoverClicked(object? sender, EventArgs e)
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select Cover Image",
                FileTypes = FilePickerFileType.Images
            });
            if (result != null)
            {
                _coverPathEntry.Text = result.FullPath;
                _coverPreview.Source = ImageSource.FromFile(result.FullPath);
            }
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", $"Could not pick image: {ex.Message}", "OK");
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        try
        {
            if (HasUnsavedChanges())
            {
                var discard = await DisplayAlert("Discard Changes?", "You have unsaved edits. Discard them?", "Discard", "Keep Editing");
                if (!discard) return;
            }
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cancel navigation failed");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (_isSaving) return;
        var prevTitle = _work.Title;
        var prevTranslated = _work.TranslatedTitle;
        var prevCircle = _work.Circle;
        var prevVa = _work.VA;
        var prevSeries = _work.Series;
        var prevReleaseDate = _work.ReleaseDate;
        var prevGenre = _work.Genre;
        var prevCover = _work.CoverImagePath;
        var prevRating = _work.AgeRating;
        var prevSource = _work.SourceType;
        var prevProductId = _work.ProductId;
        var prevSourceUrl = _work.SourceUrl;

        try
        {
            _isSaving = true;
            if (string.IsNullOrWhiteSpace(_titleEntry.Text))
            {
                await DisplayAlert("Validation", "Title cannot be empty.", "OK");
                return;
            }

            _work.Title = _titleEntry.Text.Trim();
            _work.TranslatedTitle = _translatedTitleEntry.Text?.Trim() ?? string.Empty;
            _work.Circle = _circleEntry.Text?.Trim() ?? string.Empty;
            _work.VA = _vaEntry.Text?.Trim() ?? string.Empty;
            _work.Series = _seriesEntry.Text?.Trim() ?? string.Empty;
            _work.ReleaseDate = _releaseDateEntry.Text?.Trim() ?? string.Empty;
            _work.Genre = _genreEntry.Text?.Trim() ?? string.Empty;
            _work.CoverImagePath = _coverPathEntry.Text?.Trim() ?? string.Empty;
            _work.AgeRating = _nsfwSwitch.IsToggled ? AgeRatings.Nsfw : AgeRatings.Sfw;
            _work.SourceType = SelectedSourceCode;
            _work.ProductId = _fetchedProductId;
            _work.SourceUrl = _fetchedSourceUrl;
            _work.NeedsMetadataRefresh = false;

            _cacheService.UpdateWork(_work);
            _onSaved();

            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            _work.Title = prevTitle;
            _work.TranslatedTitle = prevTranslated;
            _work.Circle = prevCircle;
            _work.VA = prevVa;
            _work.Series = prevSeries;
            _work.ReleaseDate = prevReleaseDate;
            _work.Genre = prevGenre;
            _work.CoverImagePath = prevCover;
            _work.AgeRating = prevRating;
            _work.SourceType = prevSource;
            _work.ProductId = prevProductId;
            _work.SourceUrl = prevSourceUrl;
            _logger.LogError(ex, "Saving work edits failed");
            await DisplayAlert("Error", $"Could not save changes: {ex.Message}", "OK");
        }
        finally
        {
            _isSaving = false;
        }
    }
}
