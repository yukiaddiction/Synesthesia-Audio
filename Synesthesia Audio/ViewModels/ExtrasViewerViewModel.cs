using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;

namespace Synesthesia_Audio.ViewModels;

[QueryProperty(nameof(Album), "Album")]
[QueryProperty(nameof(PreloadedExtras), "Extras")]
[QueryProperty(nameof(InitialExtra), "SelectedExtra")]
public sealed partial class ExtrasViewerViewModel : BaseViewModel
{
    private readonly ExtrasService _extrasService;
    private readonly Synesthesia_Audio.Services.IPdfRenderService _pdfRenderService;
    private readonly ITranslationService _translationService;
    private readonly DiscreetModeService _discreetMode;
    private readonly IDialogService _dialog;
    private readonly ILogger<ExtrasViewerViewModel> _logger;

    private CancellationTokenSource? _loadCts;
    private CancellationTokenSource? _pdfLoadCts;
    private CancellationTokenSource? _textLoadCts;
    private CancellationTokenSource? _imageLoadCts;
    private CancellationTokenSource? _renderCts;
    private CancellationTokenSource? _prefetchCts;

    private readonly PdfPageCache<PdfPageImage> _pdfCache = new(capacity: 5);
    private string? _initializedAlbumPath;
    private string _activePdfLocalPath = string.Empty;
    private int _activeImageIndex = -1;
    private string _originalText = string.Empty;
    private string _translatedText = string.Empty;

    public event EventHandler? FilePickersChanged;

    public ObservableCollection<ExtraFileItem> Images { get; } = new();
    public ObservableCollection<ExtraFileItem> Texts { get; } = new();
    public ObservableCollection<ExtraFileItem> Pdfs { get; } = new();

    private WorkMetadata? _album;
    public WorkMetadata? Album
    {
        get => _album;
        set
        {
            if (SetProperty(ref _album, value))
            {
                Title = value?.Title ?? "Bundled Extras";
                OnPropertyChanged(nameof(IsContentMasked));
                OnPropertyChanged(nameof(RevealButtonText));
            }
        }
    }

    public List<ExtraFileItem>? PreloadedExtras { get; set; }

    public ExtraFileItem? InitialExtra { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImagesTabActive))]
    [NotifyPropertyChangedFor(nameof(IsTextsTabActive))]
    [NotifyPropertyChangedFor(nameof(IsPdfsTabActive))]
    private int _activeTab;

    public bool IsImagesTabActive => ActiveTab == 0;
    public bool IsTextsTabActive => ActiveTab == 1;
    public bool IsPdfsTabActive => ActiveTab == 2;

    public string ImagesTabText => $"Images ({Images.Count})";
    public string TextsTabText => $"Scripts ({Texts.Count})";
    public string PdfsTabText => $"PDF ({Pdfs.Count})";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContentMasked))]
    [NotifyPropertyChangedFor(nameof(RevealButtonText))]
    private bool _isRevealed;

    public bool IsContentMasked => Album != null && _discreetMode.ShouldMaskCover(Album.IsNsfw) && !IsRevealed;
    public string RevealButtonText => IsRevealed ? "Hide artwork" : "Reveal artwork";

    // Image lightbox state
    [ObservableProperty]
    private bool _isLightboxVisible;

    [ObservableProperty]
    private ImageSource? _activeImageSource;

    [ObservableProperty]
    private string _activeImageTitle = string.Empty;

    [ObservableProperty]
    private string _activeImageCounter = string.Empty;

    private ExtraFileItem? _activeImageItem;

    // Text/script reader state
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveText))]
    [NotifyPropertyChangedFor(nameof(TextFileCounterText))]
    private ExtraFileItem? _activeTextItem;

    public bool HasActiveText => ActiveTextItem != null;
    public bool HasMultipleTexts => Texts.Count > 1;
    public string TextFileCounterText => BuildCounterText(Texts, ActiveTextItem);

    [ObservableProperty]
    private string _activeTextTitle = string.Empty;

    [ObservableProperty]
    private string _activeTextEncoding = string.Empty;

    [ObservableProperty]
    private string _activeTextContent = string.Empty;

    [ObservableProperty]
    private double _textFontSize = 14;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TranslateToggleText))]
    private bool _showingTranslatedText;

    [ObservableProperty]
    private bool _isTranslatingText;

    public string TranslateToggleText => ShowingTranslatedText ? "Show original" : "Translate EN";

    // PDF booklet viewer state
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActivePdf))]
    [NotifyPropertyChangedFor(nameof(PdfFileCounterText))]
    [NotifyPropertyChangedFor(nameof(CanGoPreviousPdfPage))]
    [NotifyPropertyChangedFor(nameof(CanGoNextPdfPage))]
    private ExtraFileItem? _activePdfItem;

    public bool HasActivePdf => ActivePdfItem != null;
    public bool HasMultiplePdfs => Pdfs.Count > 1;
    public string PdfFileCounterText => BuildCounterText(Pdfs, ActivePdfItem);

    [ObservableProperty]
    private ImageSource? _activePdfPageSource;

    [ObservableProperty]
    private string _activePdfTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PdfPageNumber))]
    [NotifyPropertyChangedFor(nameof(PdfPageLabel))]
    [NotifyPropertyChangedFor(nameof(CanGoPreviousPdfPage))]
    [NotifyPropertyChangedFor(nameof(CanGoNextPdfPage))]
    private int _pdfPageIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PdfPageNumber))]
    [NotifyPropertyChangedFor(nameof(PdfPageLabel))]
    [NotifyPropertyChangedFor(nameof(HasMultiplePdfPages))]
    [NotifyPropertyChangedFor(nameof(PdfPageSliderMax))]
    [NotifyPropertyChangedFor(nameof(CanGoPreviousPdfPage))]
    [NotifyPropertyChangedFor(nameof(CanGoNextPdfPage))]
    private int _pdfPageCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PdfZoomLabel))]
    [NotifyPropertyChangedFor(nameof(CanZoomInPdf))]
    [NotifyPropertyChangedFor(nameof(CanZoomOutPdf))]
    [NotifyPropertyChangedFor(nameof(IsPdfZoomed))]
    [NotifyPropertyChangedFor(nameof(PdfPanModeHint))]
    private double _pdfZoom = PdfReaderState.MinZoom;

    [ObservableProperty]
    private double _pdfPageAspectRatio = 1.414;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PdfDirectionLabel))]
    private bool _isPdfRtl;

    [ObservableProperty]
    private bool _isPdfFullscreen;

    [ObservableProperty]
    private bool _isPdfFullscreenChromeVisible = true;

    [ObservableProperty]
    private bool _isRenderingPdf;

    [ObservableProperty]
    private string _pdfStatusMessage = string.Empty;

    public int PdfPageNumber => PdfPageCount > 0 ? PdfPageIndex + 1 : 0;
    public bool HasMultiplePdfPages => PdfPageCount > 1;
    public double PdfPageSliderMax => Math.Max(2, PdfPageCount);
    public bool CanGoPreviousPdfPage => HasActivePdf && PdfPageIndex > 0;
    public bool CanGoNextPdfPage => HasActivePdf && PdfPageCount > 0 && PdfPageIndex < PdfPageCount - 1;
    public string PdfPageLabel => PdfPageCount > 0
        ? $"{PdfPageIndex + 1} / {PdfPageCount}"
        : (string.IsNullOrEmpty(PdfStatusMessage) ? "— / —" : PdfStatusMessage);
    public string PdfZoomLabel => $"{(int)Math.Round(PdfZoom * 100)}%";
    public bool CanZoomInPdf => PdfZoom < PdfReaderState.MaxZoom - 0.01;
    public bool CanZoomOutPdf => PdfZoom > PdfReaderState.MinZoom + 0.01;
    public bool IsPdfZoomed => PdfZoom > 1.05;
    public string PdfPanModeHint => $"Zoomed {PdfZoomLabel} \u00B7 Pan mode (tap {PdfZoomLabel} to reset & swipe)";
    public string PdfDirectionLabel => IsPdfRtl ? "RTL" : "LTR";

    public bool IsInAppPdfSupported => _pdfRenderService.IsSupported;

    public ExtrasViewerViewModel(
        ExtrasService extrasService,
        Synesthesia_Audio.Services.IPdfRenderService pdfRenderService,
        ITranslationService translationService,
        DiscreetModeService discreetMode,
        IDialogService dialog,
        ILogger<ExtrasViewerViewModel> logger)
    {
        Title = "Bundled Extras";
        _extrasService = extrasService;
        _pdfRenderService = pdfRenderService;
        _translationService = translationService;
        _discreetMode = discreetMode;
        _dialog = dialog;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        if (Album == null) return;

        // Avoid wiping collections or resetting the active tab when returning from an external app or resume.
        var sameAlbumAlreadyLoaded =
            string.Equals(_initializedAlbumPath, Album.FolderPath, StringComparison.OrdinalIgnoreCase) &&
            (Images.Count + Texts.Count + Pdfs.Count) > 0 &&
            InitialExtra == null;

        if (sameAlbumAlreadyLoaded)
        {
            FilePickersChanged?.Invoke(this, EventArgs.Empty);
            if (ActiveTab == 2 && ActivePdfItem != null && ActivePdfPageSource == null && _pdfRenderService.IsSupported)
                await OpenPdfAsync(ActivePdfItem);
            return;
        }

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;

        IsBusy = true;
        try
        {
            var items = PreloadedExtras is { Count: > 0 }
                ? PreloadedExtras
                : await _extrasService.DiscoverExtrasAsync(Album, token);

            if (token.IsCancellationRequested) return;

            _pdfCache.Clear();
            _activePdfLocalPath = string.Empty;
            ActivePdfItem = null;
            ActivePdfPageSource = null;
            PdfPageIndex = 0;
            PdfPageCount = 0;
            ActiveTextItem = null;

            Images.Clear();
            Texts.Clear();
            Pdfs.Clear();

            foreach (var item in items)
            {
                switch (item.Kind)
                {
                    case ExtraFileKind.Image: Images.Add(item); break;
                    case ExtraFileKind.Text: Texts.Add(item); break;
                    case ExtraFileKind.Pdf: Pdfs.Add(item); break;
                }
            }

            _initializedAlbumPath = Album.FolderPath;

            OnPropertyChanged(nameof(ImagesTabText));
            OnPropertyChanged(nameof(TextsTabText));
            OnPropertyChanged(nameof(PdfsTabText));
            OnPropertyChanged(nameof(HasMultiplePdfs));
            OnPropertyChanged(nameof(HasMultipleTexts));
            OnPropertyChanged(nameof(PdfFileCounterText));
            OnPropertyChanged(nameof(TextFileCounterText));
            FilePickersChanged?.Invoke(this, EventArgs.Empty);

            var target = InitialExtra;
            InitialExtra = null;
            var matched = target != null ? FindLoadedMatch(target) : null;

            if (matched != null)
            {
                ActiveTab = matched.Kind switch
                {
                    ExtraFileKind.Image => 0,
                    ExtraFileKind.Text => 1,
                    ExtraFileKind.Pdf => 2,
                    _ => 0
                };

                if (matched.Kind == ExtraFileKind.Image)
                    await OpenImageAsync(matched);
                else if (matched.Kind == ExtraFileKind.Text)
                    await OpenTextAsync(matched);
                else if (matched.Kind == ExtraFileKind.Pdf)
                    await OpenPdfAsync(matched);
            }
            else
            {
                ActiveTab = Images.Count > 0 ? 0 : (Texts.Count > 0 ? 1 : (Pdfs.Count > 0 ? 2 : 0));

                if (Texts.Count > 0 && ActiveTextItem == null && ActiveTab == 1)
                    await OpenTextAsync(Texts[0]);
                if (Pdfs.Count > 0 && ActivePdfItem == null && ActiveTab == 2)
                    await OpenPdfAsync(Pdfs[0]);
            }

            if (!IsContentMasked)
                _ = HydrateCloudImageThumbnailsAsync(token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loading bundled extras failed");
            await _dialog.AlertAsync("Extras Error", $"Could not load extras: {ex.Message}", "OK");
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsBusy = false;
        }
    }

    public void Cleanup()
    {
        CancelAndDispose(ref _loadCts);
        CancelAndDispose(ref _pdfLoadCts);
        CancelAndDispose(ref _textLoadCts);
        CancelAndDispose(ref _imageLoadCts);
        CancelAndDispose(ref _renderCts);
        CancelAndDispose(ref _prefetchCts);
    }

    private static void CancelAndDispose(ref CancellationTokenSource? cts)
    {
        cts?.Cancel();
        cts?.Dispose();
        cts = null;
    }

    [RelayCommand]
    private void SelectTab(int index)
    {
        ActiveTab = index;
        if (index == 1 && ActiveTextItem == null && Texts.Count > 0)
            _ = OpenTextAsync(Texts[0]);
        else if (index == 2 && ActivePdfItem == null && Pdfs.Count > 0)
            _ = OpenPdfAsync(Pdfs[0]);
    }

    [RelayCommand]
    private void ToggleReveal()
    {
        IsRevealed = !IsRevealed;
        if (!IsContentMasked)
            _ = HydrateCloudImageThumbnailsAsync(_loadCts?.Token ?? CancellationToken.None);
    }

    private ExtraFileItem? FindLoadedMatch(ExtraFileItem target)
    {
        IEnumerable<ExtraFileItem> pool = target.Kind switch
        {
            ExtraFileKind.Image => Images,
            ExtraFileKind.Text => Texts,
            ExtraFileKind.Pdf => Pdfs,
            _ => Images.Concat(Texts).Concat(Pdfs)
        };

        return pool.FirstOrDefault(i =>
            string.Equals(i.FilePath, target.FilePath, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildCounterText(ObservableCollection<ExtraFileItem> list, ExtraFileItem? active)
    {
        if (list.Count <= 1) return string.Empty;
        var idx = active != null ? list.IndexOf(active) : -1;
        return idx >= 0 ? $"{idx + 1}/{list.Count} \u25BE" : $"{list.Count} \u25BE";
    }

    private async Task HydrateCloudImageThumbnailsAsync(CancellationToken token)
    {
        var pending = Images.Where(i => i.IsCloud && string.IsNullOrEmpty(i.LocalPath)).ToList();
        if (pending.Count == 0) return;

        using var gate = new SemaphoreSlim(3);
        var tasks = pending.Select(async item =>
        {
            try
            {
                await gate.WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                if (token.IsCancellationRequested || !string.IsNullOrEmpty(item.LocalPath)) return;
                var local = await _extrasService.EnsureLocalFileAsync(item, token).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(local))
                    MainThread.BeginInvokeOnMainThread(() => item.LocalPath = local);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Hydrating cloud extra thumbnail failed for {File}", item.FileName);
            }
            finally
            {
                gate.Release();
            }
        });

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenImageAsync(ExtraFileItem? item)
    {
        if (item == null) return;
        _activeImageIndex = Images.IndexOf(item);
        await LoadLightboxImageAsync(item);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task NextImageAsync()
    {
        if (Images.Count == 0) return;
        _activeImageIndex = (_activeImageIndex + 1) % Images.Count;
        await LoadLightboxImageAsync(Images[_activeImageIndex]);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PreviousImageAsync()
    {
        if (Images.Count == 0) return;
        _activeImageIndex = (_activeImageIndex - 1 + Images.Count) % Images.Count;
        await LoadLightboxImageAsync(Images[_activeImageIndex]);
    }

    [RelayCommand]
    private void CloseLightbox() => IsLightboxVisible = false;

    [RelayCommand]
    private async Task OpenActiveImageExternallyAsync()
    {
        if (_activeImageItem == null) return;
        await OpenExternallyAsync(_activeImageItem);
    }

    private async Task LoadLightboxImageAsync(ExtraFileItem item)
    {
        CancelAndDispose(ref _imageLoadCts);
        _imageLoadCts = new CancellationTokenSource();
        var token = _imageLoadCts.Token;

        IsBusy = true;
        try
        {
            var local = await _extrasService.EnsureLocalFileAsync(item, token);
            if (token.IsCancellationRequested) return;
            if (string.IsNullOrEmpty(local))
            {
                await _dialog.AlertAsync("Unavailable", "Image file could not be loaded.", "OK");
                return;
            }

            _activeImageItem = item;
            ActiveImageTitle = item.RelativePath;
            ActiveImageCounter = Images.Count > 0 ? $"{_activeImageIndex + 1} / {Images.Count}" : string.Empty;
            ActiveImageSource = ImageSource.FromFile(local);
            IsLightboxVisible = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loading extra image failed");
            await _dialog.AlertAsync("Image Error", ex.Message, "OK");
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ChooseTextFileAsync()
    {
        var selected = await ChooseFromListAsync("Select script", Texts, ActiveTextItem);
        if (selected != null)
            await OpenTextAsync(selected);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenTextAsync(ExtraFileItem? item)
    {
        if (item == null) return;

        CancelAndDispose(ref _textLoadCts);
        _textLoadCts = new CancellationTokenSource();
        var token = _textLoadCts.Token;

        ActiveTextItem = item;
        ActiveTextTitle = item.RelativePath;
        FilePickersChanged?.Invoke(this, EventArgs.Empty);

        IsBusy = true;
        try
        {
            var decoded = await _extrasService.ReadTextAsync(item, token);
            if (token.IsCancellationRequested) return;

            ActiveTextEncoding = decoded.EncodingName;
            _originalText = decoded.Text;
            _translatedText = string.Empty;
            ShowingTranslatedText = false;
            ActiveTextContent = _originalText;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reading extra text file failed");
            await _dialog.AlertAsync("Script Error", ex.Message, "OK");
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsBusy = false;
        }
    }

    [RelayCommand]
    private void IncreaseFontSize() => TextFontSize = Math.Min(26, TextFontSize + 2);

    [RelayCommand]
    private void DecreaseFontSize() => TextFontSize = Math.Max(11, TextFontSize - 2);

    [RelayCommand]
    private async Task ToggleTranslateTextAsync()
    {
        if (string.IsNullOrWhiteSpace(_originalText) || IsTranslatingText) return;

        if (ShowingTranslatedText)
        {
            ShowingTranslatedText = false;
            ActiveTextContent = _originalText;
            return;
        }

        if (!string.IsNullOrEmpty(_translatedText))
        {
            ShowingTranslatedText = true;
            ActiveTextContent = _translatedText;
            return;
        }

        if (_translationService.RateLimitRemaining is { } wait)
        {
            await _dialog.AlertAsync("Please wait", $"Translation is cooling down. Try again in {(int)Math.Ceiling(wait.TotalSeconds)}s.", "OK");
            return;
        }

        IsTranslatingText = true;
        try
        {
            var lines = _originalText.Replace("\r\n", "\n").Split('\n');
            var nonEmptyIndexes = new List<int>();
            var toTranslate = new List<string>();
            for (var i = 0; i < lines.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(lines[i]) && AppConstants.JapaneseTextRegex.IsMatch(lines[i]))
                {
                    nonEmptyIndexes.Add(i);
                    toTranslate.Add(lines[i]);
                }
            }

            if (toTranslate.Count == 0)
            {
                await _dialog.AlertAsync("Translate", "No Japanese text detected in this file.", "OK");
                return;
            }

            var translated = await _translationService.TranslateJaToEnBatchAsync(toTranslate);
            var output = (string[])lines.Clone();
            var count = Math.Min(nonEmptyIndexes.Count, translated.Count);
            for (var i = 0; i < count; i++)
            {
                if (!string.IsNullOrWhiteSpace(translated[i]))
                    output[nonEmptyIndexes[i]] = translated[i];
            }

            _translatedText = string.Join(Environment.NewLine, output);
            ShowingTranslatedText = true;
            ActiveTextContent = _translatedText;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Translating extra script failed");
            await _dialog.AlertAsync("Translation Error", ex.Message, "OK");
        }
        finally
        {
            IsTranslatingText = false;
        }
    }

    [RelayCommand]
    private async Task ChoosePdfFileAsync()
    {
        var selected = await ChooseFromListAsync("Select PDF booklet", Pdfs, ActivePdfItem);
        if (selected != null)
            await OpenPdfAsync(selected);
    }

    private async Task<ExtraFileItem?> ChooseFromListAsync(string title, ObservableCollection<ExtraFileItem> items, ExtraFileItem? active)
    {
        if (items.Count <= 1) return null;

        var hasDuplicateNames = items
            .GroupBy(i => i.FileName, StringComparer.OrdinalIgnoreCase)
            .Any(g => g.Count() > 1);

        var options = new string[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            var isCurrent = active != null &&
                string.Equals(items[i].FilePath, active.FilePath, StringComparison.OrdinalIgnoreCase);
            var display = hasDuplicateNames ? items[i].RelativePath : items[i].FileName;
            options[i] = isCurrent ? $"\u2713 {display}" : display;
        }

        var choice = await _dialog.ChooseAsync(title, "Cancel", options);
        if (string.IsNullOrEmpty(choice) || string.Equals(choice, "Cancel", StringComparison.Ordinal))
            return null;

        var idx = Array.IndexOf(options, choice);
        return idx >= 0 && idx < items.Count ? items[idx] : null;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenPdfAsync(ExtraFileItem? item)
    {
        if (item == null) return;

        CancelAndDispose(ref _pdfLoadCts);
        CancelAndDispose(ref _prefetchCts);
        _pdfLoadCts = new CancellationTokenSource();
        var token = _pdfLoadCts.Token;

        ActivePdfItem = item;
        ActivePdfTitle = item.RelativePath;
        _activePdfLocalPath = string.Empty;
        PdfPageIndex = 0;
        PdfPageCount = 0;
        PdfZoom = PdfReaderState.MinZoom;
        PdfStatusMessage = "Loading...";
        OnPropertyChanged(nameof(PdfPageLabel));
        FilePickersChanged?.Invoke(this, EventArgs.Empty);

        IsRenderingPdf = true;
        try
        {
            var local = await _extrasService.EnsureLocalFileAsync(item, token);
            if (token.IsCancellationRequested) return;
            if (string.IsNullOrEmpty(local))
            {
                PdfStatusMessage = "Unavailable";
                OnPropertyChanged(nameof(PdfPageLabel));
                await _dialog.AlertAsync("Unavailable", "PDF file could not be loaded.", "OK");
                return;
            }

            _activePdfLocalPath = local;

            if (!_pdfRenderService.IsSupported)
            {
                PdfStatusMessage = "Tap Open externally";
                OnPropertyChanged(nameof(PdfPageLabel));
                ActivePdfPageSource = null;
                return;
            }

            await RenderCurrentPdfPageAsync(local, token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Opening PDF extra failed");
            PdfStatusMessage = "Error";
            OnPropertyChanged(nameof(PdfPageLabel));
            await _dialog.AlertAsync("PDF Error", ex.Message, "OK");
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsRenderingPdf = false;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task NextPdfPageAsync()
    {
        if (ActivePdfItem == null || PdfPageCount <= 0 || PdfPageIndex >= PdfPageCount - 1) return;
        PdfPageIndex++;
        await RenderCurrentPdfPageAsync(GetActivePdfPath());
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PreviousPdfPageAsync()
    {
        if (ActivePdfItem == null || PdfPageIndex <= 0) return;
        PdfPageIndex--;
        await RenderCurrentPdfPageAsync(GetActivePdfPath());
    }

    public async Task GoToPdfPageAsync(int oneBasedPage)
    {
        if (ActivePdfItem == null || PdfPageCount <= 0) return;
        var targetIndex = PdfReaderState.ClampPageIndex(oneBasedPage - 1, PdfPageCount);
        if (targetIndex == PdfPageIndex) return;
        PdfPageIndex = targetIndex;
        await RenderCurrentPdfPageAsync(GetActivePdfPath());
    }

    [RelayCommand]
    private async Task PromptJumpToPdfPageAsync()
    {
        if (ActivePdfItem == null || PdfPageCount <= 1) return;
        var input = await _dialog.PromptAsync(
            "Go to page",
            $"Enter a page number (1\u2013{PdfPageCount}):",
            "Go",
            "Cancel",
            (PdfPageIndex + 1).ToString());

        if (string.IsNullOrWhiteSpace(input)) return;
        if (int.TryParse(input.Trim(), out var page))
            await GoToPdfPageAsync(page);
    }

    public async Task HandlePdfSwipeAsync(bool swipedLeft)
    {
        if (ActivePdfItem == null || PdfPageCount <= 1 || PdfZoom > 1.05) return;
        var delta = PdfReaderState.GetSwipePageDelta(swipedLeft, IsPdfRtl);
        var target = PdfReaderState.ClampPageIndex(PdfPageIndex + delta, PdfPageCount);
        if (target == PdfPageIndex) return;
        PdfPageIndex = target;
        await RenderCurrentPdfPageAsync(GetActivePdfPath());
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ZoomInPdfAsync() => SetPdfZoomAsync(PdfReaderState.StepZoomIn(PdfZoom));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ZoomOutPdfAsync() => SetPdfZoomAsync(PdfReaderState.StepZoomOut(PdfZoom));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ResetPdfZoomAsync() => SetPdfZoomAsync(PdfReaderState.MinZoom);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleDoubleTapPdfZoomAsync() => SetPdfZoomAsync(PdfReaderState.ToggleDoubleTapZoom(PdfZoom));

    public async Task SetPdfZoomAsync(double targetZoom)
    {
        if (ActivePdfItem == null) return;
        var clamped = PdfReaderState.ClampZoom(targetZoom);
        if (Math.Abs(clamped - PdfZoom) < 0.01) return;

        var oldBucket = PdfReaderState.GetRenderWidthPx(PdfZoom);
        var newBucket = PdfReaderState.GetRenderWidthPx(clamped);
        PdfZoom = clamped;

        if (oldBucket != newBucket)
            await RenderCurrentPdfPageAsync(GetActivePdfPath());
    }

    [RelayCommand]
    private void TogglePdfDirection() => IsPdfRtl = !IsPdfRtl;

    [RelayCommand]
    private void TogglePdfFullscreen()
    {
        if (!HasActivePdf) return;
        IsPdfFullscreen = !IsPdfFullscreen;
        IsPdfFullscreenChromeVisible = true;
    }

    [RelayCommand]
    private void ClosePdfFullscreen()
    {
        IsPdfFullscreen = false;
        IsPdfFullscreenChromeVisible = true;
    }

    [RelayCommand]
    private void TogglePdfFullscreenChrome()
    {
        if (IsPdfFullscreen)
            IsPdfFullscreenChromeVisible = !IsPdfFullscreenChromeVisible;
    }

    [RelayCommand]
    private async Task OpenActivePdfExternallyAsync()
    {
        if (ActivePdfItem == null) return;
        await OpenExternallyAsync(ActivePdfItem);
    }

    private string GetActivePdfPath() =>
        !string.IsNullOrEmpty(_activePdfLocalPath) ? _activePdfLocalPath : (ActivePdfItem?.LocalPath ?? string.Empty);

    private async Task RenderCurrentPdfPageAsync(string localPath, CancellationToken externalToken = default)
    {
        if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath)) return;

        CancelAndDispose(ref _renderCts);
        _renderCts = externalToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(externalToken)
            : new CancellationTokenSource();
        var token = _renderCts.Token;

        var pageIdx = PdfPageIndex;
        var widthPx = PdfReaderState.GetRenderWidthPx(PdfZoom);
        var cacheKey = BuildPdfCacheKey(localPath, pageIdx, widthPx);

        if (_pdfCache.TryGet(cacheKey, out var cached))
        {
            ApplyRenderedPage(cached);
            IsRenderingPdf = false;
            PrefetchAdjacentPages(localPath, pageIdx, cached.PageCount, widthPx);
            return;
        }

        IsRenderingPdf = true;
        try
        {
            var page = await _pdfRenderService.RenderPageAsync(localPath, pageIdx, widthPx, token);
            if (token.IsCancellationRequested || page == null) return;

            _pdfCache.Set(cacheKey, page);
            ApplyRenderedPage(page);
            PrefetchAdjacentPages(localPath, pageIdx, page.PageCount, widthPx);
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!token.IsCancellationRequested)
                IsRenderingPdf = false;
        }
    }

    private void ApplyRenderedPage(PdfPageImage page)
    {
        PdfPageCount = page.PageCount;
        PdfStatusMessage = string.Empty;
        if (page.Width > 0 && page.Height > 0)
            PdfPageAspectRatio = (double)page.Height / page.Width;
        var bytes = page.PngBytes;
        ActivePdfPageSource = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    }

    private void PrefetchAdjacentPages(string localPath, int currentPage, int pageCount, int widthPx)
    {
        if (pageCount <= 1) return;

        CancelAndDispose(ref _prefetchCts);
        _prefetchCts = new CancellationTokenSource();
        var token = _prefetchCts.Token;

        var candidates = new List<int>(2);
        if (currentPage + 1 < pageCount) candidates.Add(currentPage + 1);
        if (currentPage - 1 >= 0) candidates.Add(currentPage - 1);

        _ = Task.Run(async () =>
        {
            foreach (var idx in candidates)
            {
                if (token.IsCancellationRequested) return;
                var key = BuildPdfCacheKey(localPath, idx, widthPx);
                if (_pdfCache.TryGet(key, out _)) continue;

                try
                {
                    var rendered = await _pdfRenderService.RenderPageAsync(localPath, idx, widthPx, token).ConfigureAwait(false);
                    if (rendered != null && !token.IsCancellationRequested)
                        _pdfCache.Set(key, rendered);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "PDF prefetch skipped for page {Page}", idx);
                }
            }
        }, token);
    }

    private static string BuildPdfCacheKey(string localPath, int pageIndex, int widthPx) =>
        $"{localPath}|{pageIndex}|{widthPx}";

    private async Task OpenExternallyAsync(ExtraFileItem item)
    {
        try
        {
            var local = await _extrasService.EnsureLocalFileAsync(item);
            if (string.IsNullOrEmpty(local)) return;
            await Launcher.Default.OpenAsync(new OpenFileRequest
            {
                Title = item.FileName,
                File = new ReadOnlyFile(local)
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "External launcher failed for extra {File}", item.FileName);
            await _dialog.AlertAsync("Open Failed", $"Could not open file externally: {ex.Message}", "OK");
        }
    }
}
