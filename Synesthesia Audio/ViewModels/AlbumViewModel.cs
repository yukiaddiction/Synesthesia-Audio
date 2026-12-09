using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Views;

namespace Synesthesia_Audio.ViewModels;

[QueryProperty(nameof(Album), "Album")]
public partial class AlbumViewModel : BaseViewModel
{
    public AudioService AudioService { get; }
    public DiscreetModeService DiscreetMode { get; }
    private readonly LibraryCacheService _cacheService;
    private readonly MainViewModel _mainViewModel;
    private readonly DLsiteService _dlsiteService;
    private readonly ITranslationService _translationService;
    private readonly ILogger<AlbumViewModel> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IDialogService _dialog;
    private readonly INavigationService _navigation;

    private WorkMetadata? _album;
    public WorkMetadata? Album
    {
        get => _album;
        set
        {
            if (SetProperty(ref _album, value))
            {
                IsCoverRevealed = false;
                OnPropertyChanged(nameof(GenreTags));
                OnPropertyChanged(nameof(SceneCountText));
                OnPropertyChanged(nameof(IsCoverMaskedByPolicy));
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RevealCoverButtonText))]
    private bool _isCoverRevealed;

    public bool IsCoverMaskedByPolicy => Album != null && DiscreetMode.ShouldMaskCover(Album.IsNsfw);

    public string RevealCoverButtonText => IsCoverRevealed ? "Hide cover" : "Reveal cover";

    [RelayCommand]
    private void ToggleRevealCover() => IsCoverRevealed = !IsCoverRevealed;

    public List<string> GenreTags => Album?.Genre?
        .Split(new[] { ',', '/' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(t => t.Trim())
        .Where(t => !string.IsNullOrEmpty(t))
        .ToList() ?? new();

    /// <summary>Counts every folder's tracks, because a voice drama's "chapters" can sit in sub-folders.</summary>
    public string SceneCountText
    {
        get
        {
            var count = Album?.SubAlbums?.Sum(sub => sub.Tracks.Count) ?? 0;
            return count switch
            {
                0 => string.Empty,
                1 => "1 scene",
                _ => $"{count} scenes"
            };
        }
    }

    public AlbumViewModel(AudioService audioService, DiscreetModeService discreetMode, LibraryCacheService cacheService, MainViewModel mainViewModel, DLsiteService dlsiteService, ITranslationService translationService, IDialogService dialogService, INavigationService navigationService, ILoggerFactory loggerFactory)
    {
        AudioService = audioService;
        DiscreetMode = discreetMode;
        _cacheService = cacheService;
        _mainViewModel = mainViewModel;
        _dlsiteService = dlsiteService;
        _translationService = translationService;
        _dialog = dialogService;
        _navigation = navigationService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<AlbumViewModel>();
        _discreetChangedHandler = (_, _) => MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(IsCoverMaskedByPolicy)));
        DiscreetMode.DiscreetStateChanged += _discreetChangedHandler;
    }

    private readonly EventHandler _discreetChangedHandler;

    public void Cleanup()
    {
        DiscreetMode.DiscreetStateChanged -= _discreetChangedHandler;
    }

    private CancellationTokenSource? _translateCts;

    [RelayCommand]
    private void CancelTranslate()
    {
        _translateCts?.Cancel();
    }

    [RelayCommand]
    private async Task Translate()
    {
        if (Album == null || IsBusy) return;

        if (_translationService.RateLimitRemaining is { } pending)
        {
            await _dialog.AlertAsync("Please wait",
                $"Translation services are busy. Try again in {(int)Math.Ceiling(pending.TotalSeconds)} seconds.", "OK");
            return;
        }

        _translateCts?.Dispose();
        _translateCts = new CancellationTokenSource();
        var token = _translateCts.Token;

        IsBusy = true;
        try
        {
            _translationService.ClearError();
            _logger.LogInformation("Translating work: {Title}", Album.Title);
            await _dlsiteService.TranslateWorkAsync(Album, token);
            _cacheService.UpdateWork(Album);
            _mainViewModel.RefreshFromCache();
            OnPropertyChanged(nameof(Album));
            OnPropertyChanged(nameof(GenreTags));

            if (_translationService.RateLimitRemaining is { } cooldown)
                await _dialog.AlertAsync("Please wait",
                    $"Too many translations at once. Try again in {(int)Math.Ceiling(cooldown.TotalSeconds)} seconds.", "OK");
            else if (_translationService.LastError != null)
                await _dialog.AlertAsync("Translation", _translationService.LastError, "OK");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Translation cancelled for work: {Title}", Album.Title);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Translation error for work: {Title}", Album.Title);
            await _dialog.AlertAsync("Translation Error", $"Could not translate: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenEditDialog()
    {
        if (Album == null) return;

        var editPage = new EditWorkPage(Album, _cacheService, () =>
        {
            _mainViewModel.RefreshFromCache();
            OnPropertyChanged(nameof(Album));
            OnPropertyChanged(nameof(GenreTags));
        }, _loggerFactory.CreateLogger<EditWorkPage>());

        await _navigation.PushModalAsync(editPage);
    }

    [RelayCommand]
    private void PlayTrack(Track track)
    {
        if (track == null || Album?.SubAlbums == null) return;

        var allTracks = Album.SubAlbums.SelectMany(sa => sa.Tracks).ToList();

        // The Android lock-screen notification reads metadata from the playing track, so copy album-level info onto each.
        foreach (var t in allTracks)
        {
            t.CoverImagePath = Album.CoverImagePath;
            t.VoiceActors = Album.VA;
            t.IsNsfw = Album.IsNsfw;
        }

        AudioService.SetCurrentAlbumFolderPath(Album.FolderPath);
        AudioService.PlayTrack(track, allTracks);
    }

    /// <summary>Starts the work at its first scene, which is how a voice drama is normally listened to.</summary>
    [RelayCommand]
    private void PlayAll()
    {
        var first = Album?.SubAlbums?.SelectMany(sa => sa.Tracks).FirstOrDefault();
        if (first != null)
            PlayTrack(first);
    }

    [RelayCommand]
    private void ToggleExpand(SubAlbum subAlbum)
    {
        if (subAlbum == null) return;
        subAlbum.IsExpanded = !subAlbum.IsExpanded;
    }
}
