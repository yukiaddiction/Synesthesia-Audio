using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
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
    private readonly ScanFolderService _scanFolderService;
    private readonly SettingsService _settingsService;
    private readonly WorkProgressService _workProgressService;
    private readonly PlaylistService _playlistService;
    private readonly ExtrasService _extrasService;
    private readonly ITranslationService _translationService;
    private readonly ILogger<AlbumViewModel> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IDialogService _dialog;
    private readonly INavigationService _navigation;

    private VariantPlan _variantPlan = new(Array.Empty<SectionVariantInfo>(), Array.Empty<string>(), Array.Empty<string>(), null, null);
    private string? _selectedFormat;
    private string? _selectedEdition;
    private bool _showAllFolders;

    public event EventHandler? VariantSelectionChanged;
    public event EventHandler? ExtrasChanged;

    private List<ExtraFileItem> _discoveredExtras = new();
    private CancellationTokenSource? _extrasCts;
    private IDispatcherTimer? _cooldownTimer;
    private bool _eventsAttached;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TranslateButtonText))]
    [NotifyPropertyChangedFor(nameof(CanTranslate))]
    private int _translateCooldownSeconds;

    public bool CanTranslate => !IsBusy && TranslateCooldownSeconds <= 0;

    public string TranslateButtonText =>
        IsBusy ? "Translating\u2026" :
        TranslateCooldownSeconds > 0 ? $"Cooldown {TranslateCooldownSeconds}s" :
        "Translate";

    public string TranslationScopeNote =>
        $"Titles & scenes use {_translationService.ActiveProviderName}. Cast & circle names stay local.";

    public IReadOnlyList<ExtraFileItem> DiscoveredExtras => _discoveredExtras;

    public bool IsExtrasSectionExpanded { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExtras))]
    [NotifyPropertyChangedFor(nameof(ExtrasButtonText))]
    private int _extrasCount;

    public bool HasExtras => ExtrasCount > 0;
    public string ExtrasButtonText => ExtrasCount > 0 ? $"Extras ({ExtrasCount})" : "Extras";

    private WorkMetadata? _album;
    public WorkMetadata? Album
    {
        get => _album;
        set
        {
            if (SetProperty(ref _album, value))
            {
                IsCoverRevealed = false;
                IsExtrasSectionExpanded = true;
                InitializeVariants();
                NotifyAlbumDerivedProperties();
                LoadExtrasForAlbum(value);
            }
        }
    }

    public VariantPlan VariantPlan => _variantPlan;
    public bool HasMultipleVariants => _variantPlan.HasMultipleVariants;
    public string? SelectedFormat => _selectedFormat;
    public string? SelectedEdition => _selectedEdition;
    public bool ShowAllFolders => _showAllFolders;

    public void SelectFormat(string format)
    {
        _showAllFolders = false;
        _selectedFormat = format;
        OnVariantUpdated();
    }

    public void SelectEdition(string edition)
    {
        _showAllFolders = false;
        _selectedEdition = edition;
        OnVariantUpdated();
    }

    public void ToggleShowAllFolders()
    {
        _showAllFolders = !_showAllFolders;
        OnVariantUpdated();
    }

    private void InitializeVariants()
    {
        var titles = _album?.SubAlbums?.Select(sa => sa.Title).ToList() ?? new List<string>();
        _variantPlan = VariantClassifier.Build(titles);
        _selectedFormat = _variantPlan.DefaultFormat;
        _selectedEdition = _variantPlan.DefaultEdition;
        _showAllFolders = false;
    }

    private void OnVariantUpdated()
    {
        OnPropertyChanged(nameof(SceneCountText));
        OnPropertyChanged(nameof(SelectedFormat));
        OnPropertyChanged(nameof(SelectedEdition));
        OnPropertyChanged(nameof(ShowAllFolders));
        VariantSelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<SubAlbum> GetVisibleSubAlbums()
    {
        if (Album?.SubAlbums == null) return Array.Empty<SubAlbum>();
        if (!HasMultipleVariants || _showAllFolders) return Album.SubAlbums;

        var allowed = new HashSet<string>(
            _variantPlan.SelectSections(_selectedFormat, _selectedEdition, _showAllFolders),
            StringComparer.OrdinalIgnoreCase);

        return Album.SubAlbums.Where(sa => allowed.Contains(sa.Title)).ToList();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RevealCoverButtonText))]
    private bool _isCoverRevealed;

    public bool IsCoverMaskedByPolicy => Album != null && DiscreetMode.ShouldMaskCover(Album.IsNsfw);

    public string RevealCoverButtonText => IsCoverRevealed ? "Hide cover" : "Reveal cover";

    [RelayCommand]
    private void ToggleRevealCover() => IsCoverRevealed = !IsCoverRevealed;

    public WorkPlaybackProgress? CurrentProgress =>
        Album != null ? _workProgressService.GetProgress(Album.FolderPath) : null;

    public bool HasResumePoint => CurrentProgress?.HasResumePoint == true;

    public string PrimaryPlayButtonText
    {
        get
        {
            var progress = CurrentProgress;
            if (progress?.HasResumePoint == true)
            {
                var pos = TimeSpan.FromSeconds(progress.PositionSeconds);
                var timeText = pos.TotalHours >= 1
                    ? $"{(int)pos.TotalHours}:{pos.Minutes:D2}:{pos.Seconds:D2}"
                    : pos.ToString(@"mm\:ss");
                return $"\u25B7  Resume \u00B7 {timeText}";
            }
            return "\u25B7  Play all scenes";
        }
    }

    public string PlayStatusText => _workProgressService.GetStatus(Album?.FolderPath) switch
    {
        WorkPlayStatus.Completed => "Completed",
        WorkPlayStatus.InProgress => "In progress",
        _ => "Unplayed"
    };

    public List<string> GenreTags => Album?.Genre?
        .Split(new[] { ',', '/' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(t => t.Trim())
        .Where(t => !string.IsNullOrEmpty(t))
        .ToList() ?? new();

    /// <summary>Counts visible variant tracks, because a voice drama's "chapters" can sit in sub-folders.</summary>
    public string SceneCountText
    {
        get
        {
            var count = GetVisibleSubAlbums().Sum(sub => sub.Tracks.Count);
            return count switch
            {
                0 => string.Empty,
                1 => "1 scene",
                _ => $"{count} scenes"
            };
        }
    }

    public AlbumViewModel(
        AudioService audioService,
        DiscreetModeService discreetMode,
        LibraryCacheService cacheService,
        MainViewModel mainViewModel,
        DLsiteService dlsiteService,
        ScanFolderService scanFolderService,
        SettingsService settingsService,
        WorkProgressService workProgressService,
        PlaylistService playlistService,
        ExtrasService extrasService,
        ITranslationService translationService,
        IDialogService dialogService,
        INavigationService navigationService,
        ILoggerFactory loggerFactory)
    {
        AudioService = audioService;
        DiscreetMode = discreetMode;
        _cacheService = cacheService;
        _mainViewModel = mainViewModel;
        _dlsiteService = dlsiteService;
        _scanFolderService = scanFolderService;
        _settingsService = settingsService;
        _workProgressService = workProgressService;
        _playlistService = playlistService;
        _extrasService = extrasService;
        _translationService = translationService;
        _dialog = dialogService;
        _navigation = navigationService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<AlbumViewModel>();

        _discreetChangedHandler = (_, _) => MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(IsCoverMaskedByPolicy)));
        _progressChangedHandler = (_, workPath) =>
        {
            if (Album != null && string.Equals(ScanListing.NormalizePath(workPath), ScanListing.NormalizePath(Album.FolderPath), StringComparison.OrdinalIgnoreCase))
                MainThread.BeginInvokeOnMainThread(NotifyProgressProperties);
        };

        AttachEvents();
    }

    private readonly EventHandler _discreetChangedHandler;
    private readonly EventHandler<string> _progressChangedHandler;

    public void Activate()
    {
        AttachEvents();
        SyncTranslationCooldown();
        OnPropertyChanged(nameof(TranslationScopeNote));
        if (Album != null && _discoveredExtras.Count == 0)
        {
            if (Album.ExtrasScanned)
                ApplyIndexedExtras(Album);
            else
                _ = LoadExtrasAsync(Album);
        }
    }

    private void AttachEvents()
    {
        if (_eventsAttached) return;
        DiscreetMode.DiscreetStateChanged += _discreetChangedHandler;
        _workProgressService.ProgressChanged += _progressChangedHandler;
        _eventsAttached = true;
    }

    public void Cleanup()
    {
        StopCooldownTimer();
        if (_eventsAttached)
        {
            DiscreetMode.DiscreetStateChanged -= _discreetChangedHandler;
            _workProgressService.ProgressChanged -= _progressChangedHandler;
            _eventsAttached = false;
        }
        _extrasCts?.Cancel();
        _extrasCts?.Dispose();
        _extrasCts = null;
    }

    private void SyncTranslationCooldown()
    {
        var remaining = _translationService.RateLimitRemaining;
        if (remaining is { TotalSeconds: > 0 })
        {
            TranslateCooldownSeconds = (int)Math.Ceiling(remaining.Value.TotalSeconds);
            StartCooldownTimer();
        }
        else
        {
            TranslateCooldownSeconds = 0;
            StopCooldownTimer();
        }
    }

    private void StartCooldownTimer()
    {
        if (_cooldownTimer != null) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        _cooldownTimer = dispatcher.CreateTimer();
        _cooldownTimer.Interval = TimeSpan.FromSeconds(1);
        _cooldownTimer.Tick += (_, _) =>
        {
            var rem = _translationService.RateLimitRemaining;
            if (rem is { TotalSeconds: > 0 })
                TranslateCooldownSeconds = (int)Math.Ceiling(rem.Value.TotalSeconds);
            else
            {
                TranslateCooldownSeconds = 0;
                StopCooldownTimer();
            }
        };
        _cooldownTimer.Start();
    }

    private void StopCooldownTimer()
    {
        if (_cooldownTimer == null) return;
        _cooldownTimer.Stop();
        _cooldownTimer = null;
    }

    private void LoadExtrasForAlbum(WorkMetadata? work)
    {
        _extrasCts?.Cancel();
        _extrasCts?.Dispose();
        _extrasCts = null;

        if (work == null)
        {
            _discoveredExtras = new List<ExtraFileItem>();
            ExtrasCount = 0;
            ExtrasChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (work.ExtrasScanned)
        {
            ApplyIndexedExtras(work);
            return;
        }

        _discoveredExtras = new List<ExtraFileItem>();
        ExtrasCount = 0;
        _ = LoadExtrasAsync(work);
    }

    private void ApplyIndexedExtras(WorkMetadata work)
    {
        _discoveredExtras = _extrasService.GetIndexedExtras(work);
        ExtrasCount = _discoveredExtras.Count;
        ExtrasChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task LoadExtrasAsync(WorkMetadata? work)
    {
        _extrasCts?.Cancel();
        _extrasCts?.Dispose();
        _extrasCts = null;
        _discoveredExtras = new List<ExtraFileItem>();
        ExtrasCount = 0;

        if (work == null) return;

        var cts = new CancellationTokenSource();
        _extrasCts = cts;
        try
        {
            var found = await _extrasService.DiscoverExtrasAsync(work, cts.Token).ConfigureAwait(false);
            if (cts.IsCancellationRequested || !ReferenceEquals(Album, work)) return;
            _discoveredExtras = found;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                ExtrasCount = found.Count;
                ExtrasChanged?.Invoke(this, EventArgs.Empty);
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Discovering extras failed for {Title}", work.Title);
        }
    }

    [RelayCommand]
    private async Task OpenExtrasAsync()
    {
        if (Album == null) return;
        await NavigationGuard.RunAsync(() =>
            _navigation.GoToAsync(nameof(ExtrasViewerPage), new Dictionary<string, object>
            {
                { "Album", Album },
                { "Extras", _discoveredExtras }
            }));
    }

    [RelayCommand]
    private async Task OpenExtraItemAsync(ExtraFileItem? item)
    {
        if (Album == null || item == null) return;
        await NavigationGuard.RunAsync(() =>
            _navigation.GoToAsync(nameof(ExtrasViewerPage), new Dictionary<string, object>
            {
                { "Album", Album },
                { "Extras", _discoveredExtras },
                { "SelectedExtra", item }
            }));
    }

    private void NotifyAlbumDerivedProperties()
    {
        OnPropertyChanged(nameof(GenreTags));
        OnPropertyChanged(nameof(SceneCountText));
        OnPropertyChanged(nameof(IsCoverMaskedByPolicy));
        OnPropertyChanged(nameof(HasMultipleVariants));
        NotifyProgressProperties();
    }

    private void NotifyProgressProperties()
    {
        OnPropertyChanged(nameof(CurrentProgress));
        OnPropertyChanged(nameof(HasResumePoint));
        OnPropertyChanged(nameof(PrimaryPlayButtonText));
        OnPropertyChanged(nameof(PlayStatusText));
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
        OnPropertyChanged(nameof(CanTranslate));
        OnPropertyChanged(nameof(TranslateButtonText));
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
            {
                SyncTranslationCooldown();
                await _dialog.AlertAsync("Please wait",
                    $"Too many translations at once. Try again in {(int)Math.Ceiling(cooldown.TotalSeconds)} seconds.", "OK");
            }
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
            SyncTranslationCooldown();
            OnPropertyChanged(nameof(CanTranslate));
            OnPropertyChanged(nameof(TranslateButtonText));
        }
    }

    [RelayCommand]
    private async Task OpenEditDialog()
    {
        if (Album == null) return;

        var editPage = new EditWorkPage(
            Album,
            _cacheService,
            _scanFolderService,
            _settingsService,
            () =>
            {
                _mainViewModel.RefreshFromCache();
                OnPropertyChanged(nameof(Album));
                NotifyAlbumDerivedProperties();
            },
            _loggerFactory.CreateLogger<EditWorkPage>());

        await _navigation.PushModalAsync(editPage);
    }

    [RelayCommand]
    private void CyclePlayStatus()
    {
        if (Album == null) return;
        var next = _workProgressService.GetStatus(Album.FolderPath) switch
        {
            WorkPlayStatus.Unplayed => WorkPlayStatus.InProgress,
            WorkPlayStatus.InProgress => WorkPlayStatus.Completed,
            _ => WorkPlayStatus.Unplayed
        };
        _workProgressService.SetStatus(Album.FolderPath, next);
        NotifyProgressProperties();
    }

    private List<Track> PrepareQueueTracks(bool includeAllSubAlbums = false)
    {
        if (Album?.SubAlbums == null) return new List<Track>();
        var sections = includeAllSubAlbums ? (IEnumerable<SubAlbum>)Album.SubAlbums : GetVisibleSubAlbums();
        var allTracks = sections.SelectMany(sa => sa.Tracks).ToList();

        foreach (var t in allTracks)
        {
            t.CoverImagePath = Album.CoverImagePath;
            t.VoiceActors = Album.VA;
            t.IsNsfw = Album.IsNsfw;
            t.WorkFolderPath = Album.FolderPath;
        }

        return allTracks;
    }

    [RelayCommand]
    private void PlayTrack(Track track)
    {
        if (track == null || Album?.SubAlbums == null) return;

        var queue = PrepareQueueTracks();
        if (!queue.Contains(track))
            queue = PrepareQueueTracks(includeAllSubAlbums: true);

        AudioService.SetCurrentAlbumFolderPath(Album.FolderPath);
        AudioService.PlayTrack(track, queue);
    }

    /// <summary>Resumes from the last saved scene/timestamp if available, otherwise starts at the first scene.</summary>
    [RelayCommand]
    private void PlayPrimary()
    {
        if (Album == null) return;
        var progress = CurrentProgress;
        if (progress?.HasResumePoint == true)
        {
            var queue = PrepareQueueTracks();
            var match = queue.FirstOrDefault(t => string.Equals(t.FilePath, progress.LastTrackFilePath, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                queue = PrepareQueueTracks(includeAllSubAlbums: true);
                match = queue.FirstOrDefault(t => string.Equals(t.FilePath, progress.LastTrackFilePath, StringComparison.OrdinalIgnoreCase));
            }
            if (match != null)
            {
                AudioService.SetCurrentAlbumFolderPath(Album.FolderPath);
                AudioService.PlayTrackAtPosition(match, queue, progress.PositionSeconds);
                return;
            }
        }

        PlayAll();
    }

    /// <summary>Starts the work at its first scene, which is how a voice drama is normally listened to.</summary>
    [RelayCommand]
    private void PlayAll()
    {
        var queue = PrepareQueueTracks();
        var first = queue.FirstOrDefault();
        if (first != null && Album != null)
        {
            AudioService.SetCurrentAlbumFolderPath(Album.FolderPath);
            AudioService.PlayTrack(first, queue);
        }
    }

    [RelayCommand]
    private async Task AddTrackToPlaylistAsync(Track? track)
    {
        if (track == null || Album == null) return;

        await _playlistService.Loaded;
        var playlists = _playlistService.GetAll();
        const string createNewOption = "+ New playlist...";
        var options = playlists.Select(p => p.Name).Append(createNewOption).ToArray();

        var choice = await _dialog.ChooseAsync("Add scene to playlist", "Cancel", options);
        if (string.IsNullOrEmpty(choice) || choice == "Cancel") return;

        UserPlaylist? target;
        if (choice == createNewOption)
        {
            var name = await _dialog.PromptAsync("New Playlist", "Enter a playlist name:", "Create", "Cancel", "e.g. Rainy Night Sleep");
            if (string.IsNullOrWhiteSpace(name)) return;
            target = _playlistService.CreatePlaylist(name);
        }
        else
        {
            target = playlists.FirstOrDefault(p => string.Equals(p.Name, choice, StringComparison.Ordinal));
        }

        if (target == null) return;

        var item = new PlaylistTrackItem
        {
            WorkFolderPath = Album.FolderPath,
            WorkTitle = !string.IsNullOrWhiteSpace(Album.TranslatedTitle) ? Album.TranslatedTitle : Album.Title,
            TrackFilePath = track.FilePath,
            Title = track.Title,
            TranslatedTitle = track.TranslatedTitle,
            VoiceActors = Album.VA,
            CoverImagePath = Album.CoverImagePath,
            IsNsfw = Album.IsNsfw
        };

        if (_playlistService.AddTrack(target.Id, item))
        {
            await _dialog.AlertAsync("Added to Playlist", $"Added \"{item.DisplayTitle}\" to \"{target.Name}\".", "OK");
        }
    }

    [RelayCommand]
    private void ToggleExpand(SubAlbum subAlbum)
    {
        if (subAlbum == null) return;
        subAlbum.IsExpanded = !subAlbum.IsExpanded;
    }
}
