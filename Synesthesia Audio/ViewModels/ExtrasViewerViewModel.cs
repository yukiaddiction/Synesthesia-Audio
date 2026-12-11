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
    private CancellationTokenSource? _renderCts;
    private int _activeImageIndex = -1;
    private string _originalText = string.Empty;
    private string _translatedText = string.Empty;
    private int _pdfPageIndex;
    private int _pdfPageCount;
    private double _pdfZoom = 1.0;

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
    private ExtraFileItem? _activeTextItem;

    public bool HasActiveText => ActiveTextItem != null;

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
    private ExtraFileItem? _activePdfItem;

    public bool HasActivePdf => ActivePdfItem != null;

    [ObservableProperty]
    private ImageSource? _activePdfPageSource;

    [ObservableProperty]
    private string _activePdfTitle = string.Empty;

    [ObservableProperty]
    private string _pdfPageLabel = string.Empty;

    [ObservableProperty]
    private string _pdfZoomLabel = "1.0x";

    [ObservableProperty]
    private bool _isRenderingPdf;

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

            OnPropertyChanged(nameof(ImagesTabText));
            OnPropertyChanged(nameof(TextsTabText));
            OnPropertyChanged(nameof(PdfsTabText));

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

                if (Texts.Count > 0 && ActiveTextItem == null)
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
            IsBusy = false;
        }
    }

    public void Cleanup()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _renderCts?.Cancel();
        _renderCts?.Dispose();
        _renderCts = null;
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

    [RelayCommand]
    private async Task OpenImageAsync(ExtraFileItem? item)
    {
        if (item == null) return;
        _activeImageIndex = Images.IndexOf(item);
        await LoadLightboxImageAsync(item);
    }

    [RelayCommand]
    private async Task NextImageAsync()
    {
        if (Images.Count == 0) return;
        _activeImageIndex = (_activeImageIndex + 1) % Images.Count;
        await LoadLightboxImageAsync(Images[_activeImageIndex]);
    }

    [RelayCommand]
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
        IsBusy = true;
        try
        {
            var local = await _extrasService.EnsureLocalFileAsync(item);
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
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loading extra image failed");
            await _dialog.AlertAsync("Image Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenTextAsync(ExtraFileItem? item)
    {
        if (item == null) return;
        IsBusy = true;
        try
        {
            var decoded = await _extrasService.ReadTextAsync(item);
            ActiveTextItem = item;
            ActiveTextTitle = item.RelativePath;
            ActiveTextEncoding = decoded.EncodingName;
            _originalText = decoded.Text;
            _translatedText = string.Empty;
            ShowingTranslatedText = false;
            ActiveTextContent = _originalText;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reading extra text file failed");
            await _dialog.AlertAsync("Script Error", ex.Message, "OK");
        }
        finally
        {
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
    private async Task OpenPdfAsync(ExtraFileItem? item)
    {
        if (item == null) return;
        IsRenderingPdf = true;
        try
        {
            var local = await _extrasService.EnsureLocalFileAsync(item);
            if (string.IsNullOrEmpty(local))
            {
                await _dialog.AlertAsync("Unavailable", "PDF file could not be loaded.", "OK");
                return;
            }

            ActivePdfItem = item;
            ActivePdfTitle = item.RelativePath;
            _pdfPageIndex = 0;
            _pdfZoom = 1.0;
            PdfZoomLabel = "1.0x";

            if (!_pdfRenderService.IsSupported)
            {
                PdfPageLabel = "Tap Open Externally to read this PDF";
                ActivePdfPageSource = null;
                return;
            }

            await RenderCurrentPdfPageAsync(local);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Opening PDF extra failed");
            await _dialog.AlertAsync("PDF Error", ex.Message, "OK");
        }
        finally
        {
            IsRenderingPdf = false;
        }
    }

    [RelayCommand]
    private async Task NextPdfPageAsync()
    {
        if (ActivePdfItem == null || _pdfPageCount <= 0 || _pdfPageIndex >= _pdfPageCount - 1) return;
        _pdfPageIndex++;
        await RenderCurrentPdfPageAsync(ActivePdfItem.LocalPath);
    }

    [RelayCommand]
    private async Task PreviousPdfPageAsync()
    {
        if (ActivePdfItem == null || _pdfPageIndex <= 0) return;
        _pdfPageIndex--;
        await RenderCurrentPdfPageAsync(ActivePdfItem.LocalPath);
    }

    [RelayCommand]
    private async Task CyclePdfZoomAsync()
    {
        if (ActivePdfItem == null) return;
        _pdfZoom = _pdfZoom switch
        {
            < 1.3 => 1.5,
            < 1.8 => 2.0,
            _ => 1.0
        };
        PdfZoomLabel = $"{_pdfZoom:0.0}x";
        await RenderCurrentPdfPageAsync(ActivePdfItem.LocalPath);
    }

    [RelayCommand]
    private async Task OpenActivePdfExternallyAsync()
    {
        if (ActivePdfItem == null) return;
        await OpenExternallyAsync(ActivePdfItem);
    }

    private async Task RenderCurrentPdfPageAsync(string localPath)
    {
        if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath)) return;

        _renderCts?.Cancel();
        _renderCts?.Dispose();
        _renderCts = new CancellationTokenSource();
        var token = _renderCts.Token;

        IsRenderingPdf = true;
        try
        {
            var widthPx = (int)Math.Round(1100 * _pdfZoom);
            var page = await _pdfRenderService.RenderPageAsync(localPath, _pdfPageIndex, widthPx, token);
            if (token.IsCancellationRequested || page == null) return;

            _pdfPageCount = page.PageCount;
            PdfPageLabel = $"Page {_pdfPageIndex + 1} / {_pdfPageCount}";
            var bytes = page.PngBytes;
            ActivePdfPageSource = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
        }
        catch (OperationCanceledException) { }
        finally
        {
            IsRenderingPdf = false;
        }
    }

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
