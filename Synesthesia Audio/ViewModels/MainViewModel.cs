using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Views;
using CommunityToolkit.Maui.Storage;

namespace Synesthesia_Audio.ViewModels;

public partial class MainViewModel : BaseViewModel, IDisposable
{
    private readonly ScanFolderService _scanService;
    private readonly SettingsService _settingsService;
    private readonly ScanStateService _scanStateService;
    private readonly WorkProgressService _workProgressService;
    private readonly AudioService _audioService;
    public DiscreetModeService DiscreetMode { get; }
    private List<WorkMetadata> _allWorks = new();

    private readonly LibraryCacheService _cacheService;
    private readonly ILogger<MainViewModel> _logger;
    private readonly IDialogService _dialog;
    private readonly INavigationService _navigation;

    public ObservableCollection<WorkMetadata> Albums { get; set; } = new();
    public ObservableCollection<ContinueListeningItem> ContinueListening { get; } = new();
    public bool HasContinueListening => ContinueListening.Count > 0;

    // The only filter that includes works with an unknown rating.
    public const string FilterAll = "All";

    public const string FilterAllAge = AgeRatings.Sfw;

    public const string FilterR18 = AgeRatings.Nsfw;

    private static string FilterTitle(string? filter)
    {
        if (string.Equals(filter, FilterR18, StringComparison.OrdinalIgnoreCase)) return "Voice Works (R-18)";
        if (string.Equals(filter, FilterAllAge, StringComparison.OrdinalIgnoreCase)) return "Voice Works (All Age)";
        return "Voice Works";
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveSecondaryFilters))]
    [NotifyPropertyChangedFor(nameof(ClearFiltersButtonText))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedFilter = FilterAllAge;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortButtonLabel))]
    private string _sortOption = "Title A-Z";

    public string SortButtonLabel => $"Sort: {SortOption}";

    private static readonly string[] SortOptions =
    {
        "Title A-Z", "Title Z-A", "Recently Played", "RJ Code Newest", "RJ Code Oldest", "Circle A-Z", "VA A-Z"
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceFilterLabel))]
    [NotifyPropertyChangedFor(nameof(HasActiveSecondaryFilters))]
    [NotifyPropertyChangedFor(nameof(ClearFiltersButtonText))]
    private string _selectedSourceFilter = "All";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusFilterLabel))]
    [NotifyPropertyChangedFor(nameof(HasActiveSecondaryFilters))]
    [NotifyPropertyChangedFor(nameof(ClearFiltersButtonText))]
    private string _selectedStatusFilter = "All";

    public string SourceFilterLabel => SelectedSourceFilter == "All" ? "Source: All" : $"Source: {SelectedSourceFilter}";
    public string StatusFilterLabel => SelectedStatusFilter == "All" ? "Status: All" : $"Status: {SelectedStatusFilter}";

    public int ActiveSecondaryFilterCount =>
        (SelectedSourceFilter != "All" ? 1 : 0) +
        (SelectedStatusFilter != "All" ? 1 : 0) +
        (!string.IsNullOrWhiteSpace(SearchText) ? 1 : 0);

    public bool HasActiveSecondaryFilters => ActiveSecondaryFilterCount > 0;

    public string ClearFiltersButtonText => $"Clear ({ActiveSecondaryFilterCount})";

    [RelayCommand]
    private void ClearSecondaryFilters()
    {
        SelectedSourceFilter = "All";
        SelectedStatusFilter = "All";
        SearchText = string.Empty;
        ApplyFilters();
    }

    private static readonly string[] SourceFilterOptions =
    {
        "All", "DLsite", "Booth", "VTuber Voice Pack", "Drama CD", "Local / Other"
    };

    private static readonly string[] StatusFilterOptions =
    {
        "All", "Unplayed", "In Progress", "Completed"
    };

    [ObservableProperty]
    private double _scanProgress;

    [ObservableProperty]
    private string _scanProgressText = string.Empty;

    [ObservableProperty]
    private bool _isScanning;

    // Drives the desktop preview pane only; unused in the compact layout.
    [ObservableProperty]
    private WorkMetadata? _selectedWork;

    public bool HasSelectedWork => SelectedWork != null;

    [RelayCommand]
    private void SelectWork(WorkMetadata? work) => SelectedWork = work;

    public string SelectedWorkPlayButtonText
    {
        get
        {
            if (SelectedWork == null) return "\u25B7 Play";
            var progress = _workProgressService.GetProgress(SelectedWork.FolderPath);
            return progress?.HasResumePoint == true ? "\u25B7 Resume" : "\u25B7 Play";
        }
    }

    public string SelectedWorkStatusText =>
        SelectedWork == null
            ? string.Empty
            : _workProgressService.GetStatus(SelectedWork.FolderPath) switch
            {
                WorkPlayStatus.Completed => "Completed",
                WorkPlayStatus.InProgress => "In progress",
                _ => "Unplayed"
            };

    public bool SelectedWorkHasExtras => SelectedWork?.HasExtras == true;

    public string SelectedWorkExtrasButtonText =>
        SelectedWork?.HasExtras == true ? $"Extras ({SelectedWork.ExtrasCount})" : "No Extras";

    partial void OnSelectedWorkChanged(WorkMetadata? value)
    {
        OnPropertyChanged(nameof(HasSelectedWork));
        OnPropertyChanged(nameof(SelectedWorkPlayButtonText));
        OnPropertyChanged(nameof(SelectedWorkStatusText));
        OnPropertyChanged(nameof(SelectedWorkHasExtras));
        OnPropertyChanged(nameof(SelectedWorkExtrasButtonText));
    }

    [RelayCommand]
    private async Task PlayWorkAsync(WorkMetadata? work)
    {
        if (work == null) return;
        if (work.IsNsfw && DiscreetMode.IsR18LockedNow)
        {
            if (!await DiscreetMode.EnsureR18UnlockedAsync("Authenticate to play this R-18 work"))
                return;
        }

        var tracks = work.SubAlbums.SelectMany(sa => sa.Tracks).ToList();
        foreach (var t in tracks)
        {
            t.CoverImagePath = work.CoverImagePath;
            t.VoiceActors = work.VA;
            t.IsNsfw = work.IsNsfw;
            t.WorkFolderPath = work.FolderPath;
        }

        var progress = _workProgressService.GetProgress(work.FolderPath);
        Track? target = null;
        double startSec = 0;

        if (progress?.HasResumePoint == true)
        {
            target = tracks.FirstOrDefault(t => string.Equals(t.FilePath, progress.LastTrackFilePath, StringComparison.OrdinalIgnoreCase));
            if (target != null) startSec = progress.PositionSeconds;
        }

        target ??= tracks.FirstOrDefault();
        if (target == null)
        {
            await OpenAlbumAsync(work);
            return;
        }

        _audioService.SetCurrentAlbumFolderPath(work.FolderPath);
        _audioService.PlayTrackAtPosition(target, tracks, startSec);
    }

    public bool IsScanStatusVisible => IsScanning;

    partial void OnIsScanningChanged(bool value) => OnPropertyChanged(nameof(IsScanStatusVisible));

    public bool HasFolderSelected => !string.IsNullOrEmpty(_settingsService.CurrentSettings.BaseAudioFolderPath);

    public MainViewModel(ScanFolderService scanService, SettingsService settingsService, LibraryCacheService cacheService, ScanStateService scanStateService, WorkProgressService workProgressService, AudioService audioService, DiscreetModeService discreetMode, IDialogService dialogService, INavigationService navigationService, ILoggerFactory loggerFactory)
    {
        _scanService = scanService;
        _settingsService = settingsService;
        _cacheService = cacheService;
        _scanStateService = scanStateService;
        _workProgressService = workProgressService;
        _audioService = audioService;
        DiscreetMode = discreetMode;
        _logger = loggerFactory.CreateLogger<MainViewModel>();
        _dialog = dialogService;
        _navigation = navigationService;

        var savedFilter = Preferences.Get("LastSelectedFilter", FilterAllAge);
        if (DiscreetMode.IsR18LockedNow && !string.Equals(savedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase))
            savedFilter = FilterAllAge;
        _selectedFilter = savedFilter;
        Title = FilterTitle(savedFilter);
        _sortOption = Preferences.Get("LastSortOption", SortOptions[0]);

        DiscreetMode.R18Locked += OnR18Locked;
        _workProgressService.ProgressChanged += OnWorkProgressChanged;

        _logger.LogInformation("MainViewModel initialized — filter: {Filter}, sort: {Sort}", savedFilter, SortOption);
    }

    private void OnWorkProgressChanged(object? sender, string workFolderPath)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            RebuildContinueListening();
            if (NeedsShelfRefreshForProgress(workFolderPath))
                ApplyFilters();
        });
    }

    private bool NeedsShelfRefreshForProgress(string workFolderPath)
    {
        var normPath = ScanListing.NormalizePath(workFolderPath);
        if (string.IsNullOrEmpty(normPath)) return false;

        var currentIndex = -1;
        for (var i = 0; i < Albums.Count; i++)
        {
            if (string.Equals(ScanListing.NormalizePath(Albums[i].FolderPath), normPath, StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
                break;
            }
        }

        if (SortOption == "Recently Played" && currentIndex > 0)
            return true;

        if (SelectedStatusFilter != "All")
        {
            var expectedStatus = SelectedStatusFilter switch
            {
                "In Progress" => WorkPlayStatus.InProgress,
                "Completed" => WorkPlayStatus.Completed,
                _ => WorkPlayStatus.Unplayed
            };

            var matchesStatus = _workProgressService.GetStatus(workFolderPath) == expectedStatus;
            var currentlyShown = currentIndex >= 0;

            if (currentlyShown && !matchesStatus)
                return true;

            if (!currentlyShown && matchesStatus)
            {
                var work = _allWorks.FirstOrDefault(w =>
                    string.Equals(ScanListing.NormalizePath(w.FolderPath), normPath, StringComparison.OrdinalIgnoreCase));
                if (work != null && MatchesNonStatusFilters(work))
                    return true;
            }
        }

        return false;
    }

    private bool MatchesNonStatusFilters(WorkMetadata w)
    {
        if (string.Equals(SelectedFilter, FilterR18, StringComparison.OrdinalIgnoreCase) && !w.IsNsfw)
            return false;
        if (string.Equals(SelectedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase) && !w.IsSfw)
            return false;

        if (SelectedSourceFilter != "All")
        {
            var expectedSource = WorkSources.FromDisplayName(SelectedSourceFilter);
            if (!string.Equals(w.EffectiveSourceType, expectedSource, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var query = SearchText.Trim();
            var matchesQuery =
                (w.Title?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.TranslatedTitle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.ProductId?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Series?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Genre?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Circle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.VA?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
            if (!matchesQuery) return false;
        }

        return true;
    }

    private void OnR18Locked(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!string.Equals(SelectedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase))
                SelectedFilter = FilterAllAge;
            if (SelectedWork?.IsNsfw == true)
                SelectedWork = null;
        });
    }

    /// <summary>
    /// Switches the active shelf filter, prompting for authentication when R-18 lock is enabled and the target
    /// shelf can display adult works.
    /// </summary>
    public async Task<bool> TrySelectFilterAsync(string filter)
    {
        var requiresUnlock = !string.Equals(filter, FilterAllAge, StringComparison.OrdinalIgnoreCase);
        if (requiresUnlock && DiscreetMode.IsR18LockedNow)
        {
            var reason = string.Equals(filter, FilterR18, StringComparison.OrdinalIgnoreCase)
                ? "Authenticate to open the R-18 shelf"
                : "Authenticate to view all works (includes R-18)";
            if (!await DiscreetMode.EnsureR18UnlockedAsync(reason))
                return false;
        }

        SelectedFilter = filter;
        return true;
    }

    [RelayCommand]
    private void ToggleDiscreetMode() => DiscreetMode.ToggleDiscreetMode();

    [RelayCommand]
    private void LockR18() => DiscreetMode.LockR18();

    [RelayCommand]
    private async Task ShowSourceFilterOptionsAsync()
    {
        var choice = await _dialog.ChooseAsync("Filter by Source", "Cancel", SourceFilterOptions);
        if (!string.IsNullOrEmpty(choice) && choice != "Cancel")
            SelectedSourceFilter = choice;
    }

    [RelayCommand]
    private async Task ShowStatusFilterOptionsAsync()
    {
        var choice = await _dialog.ChooseAsync("Filter by Play Status", "Cancel", StatusFilterOptions);
        if (!string.IsNullOrEmpty(choice) && choice != "Cancel")
            SelectedStatusFilter = choice;
    }

    [RelayCommand]
    private async Task ResumeWorkAsync(ContinueListeningItem? item)
    {
        if (item?.Work == null) return;

        if (item.Work.IsNsfw && DiscreetMode.IsR18LockedNow)
        {
            if (!await DiscreetMode.EnsureR18UnlockedAsync("Authenticate to resume this R-18 work"))
                return;
        }

        var tracks = item.Work.SubAlbums.SelectMany(sa => sa.Tracks).ToList();
        foreach (var t in tracks)
        {
            t.CoverImagePath = item.Work.CoverImagePath;
            t.VoiceActors = item.Work.VA;
            t.IsNsfw = item.Work.IsNsfw;
            t.WorkFolderPath = item.Work.FolderPath;
        }

        var match = tracks.FirstOrDefault(t => string.Equals(t.FilePath, item.Progress.LastTrackFilePath, StringComparison.OrdinalIgnoreCase))
                 ?? tracks.FirstOrDefault();
        if (match == null)
        {
            await OpenAlbumAsync(item.Work);
            return;
        }

        _audioService.SetCurrentAlbumFolderPath(item.Work.FolderPath);
        _audioService.PlayTrackAtPosition(match, tracks, item.Progress.PositionSeconds);
    }

    partial void OnSelectedSourceFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedStatusFilterChanged(string value) => ApplyFilters();

    private Timer? _searchDebounceTimer;

    /// <summary>Debounced so typing doesn't rebuild the whole album list on every keystroke.</summary>
    partial void OnSearchTextChanged(string value)
    {
        lock (_scanPollLock)
        {
            _searchDebounceTimer ??= new Timer(_ => MainThread.BeginInvokeOnMainThread(ApplyFilters), null, Timeout.Infinite, Timeout.Infinite);
            _searchDebounceTimer.Change(250, Timeout.Infinite);
        }
    }
    partial void OnSortOptionChanged(string value)
    {
        Preferences.Set("LastSortOption", value);
        ApplyFilters();
    }
    partial void OnSelectedFilterChanged(string value)
    {
        Title = FilterTitle(value);
        Preferences.Set("LastSelectedFilter", value);
        _logger.LogInformation("Library filter changed to {Filter}", value);
        ApplyFilters();
    }

    private int _isInitializing;
    private Timer? _scanPollTimer;
    private readonly object _scanPollLock = new();
    private int _scanFinishedHandled;
    private const int PollIntervalMs = 500;

    public void RefreshFromCache()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _allWorks = _cacheService.GetAllWorks();
            ApplyFilters();
            OnPropertyChanged(nameof(HasFolderSelected));
        });
    }

    public async Task InitializeAsync()
    {
        if (Interlocked.CompareExchange(ref _isInitializing, 1, 0) != 0) return;
        try
        {
            // Stores load lazily; reading before they finish shows an empty library and makes every folder look new.
            await Task.WhenAll(_cacheService.Loaded, _settingsService.Loaded, _scanStateService.Loaded, _workProgressService.Loaded);
            DiscreetMode.SyncFromSettings();

            if (DiscreetMode.IsR18LockedNow && !string.Equals(SelectedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase))
            {
                await MainThread.InvokeOnMainThreadAsync(() => SelectedFilter = FilterAllAge);
            }

            _logger.LogInformation("Library initializing — works in cache: {Count}", _allWorks.Count);
#if ANDROID
            Platforms.Android.BatteryOptimizationHelper.RequestIgnoreBatteryOptimizations();
#endif

            // Always reconcile with the full cache so removed/reset works and old-folder works do not linger.
            _allWorks = _cacheService.GetAllWorks();
            _logger.LogInformation("Loaded {Count} works from cache", _allWorks.Count);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                // Make the CollectionView visible before populating Albums so MAUI Android measures
                // the GridLayoutManager against real bounds instead of a collapsed (IsVisible=false) host.
                OnPropertyChanged(nameof(HasFolderSelected));
                ApplyFilters();
            });

            var basePath = _settingsService.CurrentSettings.BaseAudioFolderPath;
            bool isCloud = StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType);

            if (!string.IsNullOrEmpty(basePath) && (isCloud || Directory.Exists(basePath)))
            {
                var cachedPaths = _allWorks.Select(w => w.FolderPath).ToList();
                var newWorks = await _scanService.CheckForNewWorksAsync(basePath, cachedPaths);
                if (newWorks.Count > 0)
                {
                    _logger.LogInformation("Found {Count} new works during quick background check", newWorks.Count);
                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        _allWorks.AddRange(newWorks);
                        ApplyFilters();
                    });
                }
            }

            await HandleScanStateOnReturnAsync();
        }
        finally
        {
            Volatile.Write(ref _isInitializing, 0);
        }
    }

    public async Task HandleResumeAsync()
    {
        try
        {
            if (string.IsNullOrEmpty(_settingsService.CurrentSettings.BaseAudioFolderPath)) return;
            if (Volatile.Read(ref _isInitializing) != 0) return;
            await HandleScanStateOnReturnAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Resume scan-state handling failed");
        }
    }

    private async Task HandleScanStateOnReturnAsync()
    {
        var state = _scanStateService.Snapshot();

        if (state.Status == ScanStatus.Running)
        {
#if ANDROID
            if (Platforms.Android.ScanForegroundService.IsRunning)
            {
                IsScanning = true;
                ScanProgress = state.Progress;
                ScanProgressText = state.ProgressText;
                StartScanPolling();
                return;
            }
#else
            if (IsScanning)
            {
                return;
            }
#endif
            _logger.LogWarning("Scan state is Running but no background service is alive — previous scan was interrupted");
            await PromptResumeScanAsync(state);
            return;
        }

        if (state.Status == ScanStatus.Failed)
        {
            if (!state.AlertShown)
            {
                _scanStateService.MarkAlertShown();
                await _dialog.AlertAsync("Scan Failed",
                    state.ErrorMessage ?? "The last library scan failed for an unknown reason.", "OK");
            }
            return;
        }

        if (state.Status == ScanStatus.Completed)
        {
            if (!state.AlertShown)
            {
                _scanStateService.MarkAlertShown();
                await _dialog.AlertAsync("Scan Complete", FormatScanCompleteMessage(state), "OK");
            }
        }
    }

    private async Task PromptResumeScanAsync(ScanState state)
    {
        _scanStateService.MarkInterrupted("The previous scan was interrupted while the app was closed.");

        var resume = await _dialog.ConfirmAsync("Scan Interrupted",
            $"The previous library scan was interrupted while the app was closed.\n\nIt had reached {Math.Round(state.Progress * 100)}% before stopping.\n\nResume the scan now?",
            "Resume Scan", "Later");

        if (resume)
        {
            await StartBackgroundScanAsync();
        }
    }

    private async Task StartBackgroundScanAsync()
    {
        if (IsScanning) return;

        var basePath = _settingsService.CurrentSettings.BaseAudioFolderPath;
        if (string.IsNullOrEmpty(basePath))
        {
            await _dialog.AlertAsync("Not Configured", "Please pick a library folder in Settings first.", "OK");
            return;
        }

        _scanStateService.MarkRunning("Scanning — 0 works, 0 audio files");
        IsScanning = true;
        ScanProgress = 0;
        ScanProgressText = "Scanning — 0 works, 0 audio files";

#if ANDROID
        StartScanPolling();
        Platforms.Android.ScanForegroundService.StartScanService();
#else
        RunInProcessScan(basePath);
#endif
    }

    private CancellationTokenSource? _scanCts;

    [RelayCommand]
    private void CancelScan()
    {
        if (!IsScanning) return;
        _logger.LogInformation("User requested library scan cancellation");
        lock (_scanPollLock)
        {
            _scanCts?.Cancel();
        }
#if ANDROID
        try
        {
            var context = Android.App.Application.Context;
            context.StopService(new Android.Content.Intent(context, typeof(Platforms.Android.ScanForegroundService)));
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Stopping Android ScanForegroundService failed"); }
#endif
        ScanProgressText = "Cancelling scan...";
    }

    private void RunInProcessScan(string pathToScan)
    {
        Interlocked.Exchange(ref _scanFinishedHandled, 0);
        CancellationToken token;
        lock (_scanPollLock)
        {
            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();
            token = _scanCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var progress = new Progress<(double, string)>(p =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ScanProgress = p.Item1;
                        ScanProgressText = p.Item2;
                    });
                });

                await _scanService.ScanLibraryAsync(pathToScan, progress, token);
                MainThread.BeginInvokeOnMainThread(OnScanFinishedInProcess);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Library scan cancelled by user");
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _scanStateService.MarkInterrupted("Scan cancelled.");
                    StopScanPolling();
                    IsScanning = false;
                    ReloadFromCache();
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Library scan failed — path: {Path}", LogRedactor.FileName(pathToScan));
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _scanStateService.MarkFailed($"Scan failed: {ex.Message}");
                    OnScanFinishedInProcess();
                });
            }
        });
    }

    private void OnScanFinishedInProcess()
    {
        StopScanPolling();
        IsScanning = false;
        ReloadFromCache();
        if (TryClaimScanFinished()) HandleScanFinished(_scanStateService.Snapshot());
    }

    private void HandleScanFinished(ScanState state)
    {
        SetStatusLine(state);
        if (state.AlertShown) return;

        _scanStateService.MarkAlertShown();

        if (state.Status == ScanStatus.Failed)
        {
            _ = _dialog.AlertAsync("Scan Failed",
                state.ErrorMessage ?? "The library scan failed.", "OK");
        }
        else if (state.Status == ScanStatus.Completed)
        {
            _ = _dialog.AlertAsync("Scan Complete", FormatScanCompleteMessage(state), "OK");
        }
    }

    private static string FormatScanCompleteMessage(ScanState state) =>
        state.TotalExtraFiles > 0
            ? $"Found {state.WorksFound} works ({state.TotalFiles} audio files, {state.TotalExtraFiles} additional materials)."
            : $"Found {state.WorksFound} works ({state.TotalFiles} audio files).";

    private void ReloadFromCache()
    {
        _allWorks = _cacheService.GetAllWorks();
        _logger.LogInformation("Library reloaded from cache — {Count} works", _allWorks.Count);
        ApplyFilters();
    }

    private void SetStatusLine(ScanState state)
    {
        if (state.Status == ScanStatus.Running)
        {
            ScanProgress = state.Progress;
            ScanProgressText = state.ProgressText;
        }
    }

    private void StartScanPolling()
    {
        lock (_scanPollLock)
        {
            _scanFinishedHandled = 0;

            if (_scanPollTimer == null)
            {
                _scanPollTimer = new Timer(_ => PollScanStatus(), null, PollIntervalMs, PollIntervalMs);
                return;
            }

            // StopScanPolling only pauses the timer, so it must be restarted or later scans never finish in the UI.
            _scanPollTimer.Change(PollIntervalMs, PollIntervalMs);
        }
    }

    private void StopScanPolling()
    {
        lock (_scanPollLock)
        {
            _scanPollTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>
    /// Both the in-process task and the poller can see the same finished scan; only the first may show the alert.
    /// </summary>
    private bool TryClaimScanFinished() =>
        Interlocked.Exchange(ref _scanFinishedHandled, 1) == 0;

    private void PollScanStatus()
    {
        var state = _scanStateService.Snapshot();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!state.IsRunning)
            {
                StopScanPolling();
                IsScanning = false;
                ReloadFromCache();
                if (TryClaimScanFinished()) HandleScanFinished(state);
                return;
            }

            ScanProgress = state.Progress;
            ScanProgressText = state.ProgressText;
        });
    }

    private void ApplyFilters()
    {
        var filtered = _allWorks.AsEnumerable();

        // Unknown ratings are excluded from All Age on purpose; they stay reachable through All.
        if (string.Equals(SelectedFilter, FilterR18, StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(w => w.IsNsfw);
        else if (string.Equals(SelectedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(w => w.IsSfw);

        if (SelectedSourceFilter != "All")
        {
            var expectedSource = WorkSources.FromDisplayName(SelectedSourceFilter);
            filtered = filtered.Where(w => string.Equals(w.EffectiveSourceType, expectedSource, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedStatusFilter != "All")
        {
            var expectedStatus = SelectedStatusFilter switch
            {
                "In Progress" => WorkPlayStatus.InProgress,
                "Completed" => WorkPlayStatus.Completed,
                _ => WorkPlayStatus.Unplayed
            };
            filtered = filtered.Where(w => _workProgressService.GetStatus(w.FolderPath) == expectedStatus);
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var query = SearchText.Trim();
            filtered = filtered.Where(w =>
                (w.Title?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.TranslatedTitle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.ProductId?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Series?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Genre?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.Circle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (w.VA?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            );
        }

        filtered = SortOption switch
        {
            "Title Z-A" => filtered.OrderByDescending(w => w.Title, StringComparer.OrdinalIgnoreCase),
            "Recently Played" => filtered.OrderByDescending(w => _workProgressService.GetLastPlayedUtc(w.FolderPath)).ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            "RJ Code Newest" => filtered.OrderByDescending(w => GetRjNumber(w.ProductId)),
            "RJ Code Oldest" => filtered.OrderBy(w => GetRjNumber(w.ProductId)),
            "Circle A-Z" => filtered.OrderBy(w => w.Circle, StringComparer.OrdinalIgnoreCase).ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            "VA A-Z" => filtered.OrderBy(w => w.VA, StringComparer.OrdinalIgnoreCase).ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            _ => filtered.OrderBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
        };

        var result = filtered.ToList();
        Albums = new ObservableCollection<WorkMetadata>(result);
        OnPropertyChanged(nameof(Albums));
        RebuildContinueListening();

        // Never leave a filtered-out work (e.g. R-18 when switching to All Age) visible in the preview pane.
        if (SelectedWork != null && !result.Any(w => string.Equals(w.FolderPath, SelectedWork.FolderPath, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedWork = result.FirstOrDefault();
        }
    }

    private static long GetRjNumber(string? productId)
    {
        if (string.IsNullOrEmpty(productId)) return 0;
        var digits = new string(productId.Where(char.IsDigit).ToArray());
        return long.TryParse(digits, out var n) ? n : 0;
    }

    [RelayCommand]
    private async Task ShowSortOptionsAsync()
    {
        var choice = await _dialog.ChooseAsync("Sort By", "Cancel", SortOptions);
        if (string.IsNullOrEmpty(choice) || choice == "Cancel") return;
        SortOption = choice;
    }

    [RelayCommand]
    private async Task ScanLibraryAsync()
    {
        bool isCloud = StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType);
        string pathToScan = _settingsService.CurrentSettings.BaseAudioFolderPath;

        if (isCloud)
        {
            if (string.IsNullOrEmpty(pathToScan))
            {
                await _dialog.AlertAsync("Not Configured", "Please configure your WebDAV cloud server URL and remote library folder in Settings first.", "OK");
                return;
            }
        }
        else
        {
            if (string.IsNullOrEmpty(pathToScan))
            {
                try
                {
#if ANDROID
                    var status = await Permissions.CheckStatusAsync<AudioStoragePermission>();
                    if (status != PermissionStatus.Granted)
                    {
                        status = await Permissions.RequestAsync<AudioStoragePermission>();
                    }

                    if (status != PermissionStatus.Granted)
                    {
                        await _dialog.AlertAsync("Permission Denied", "Permission to read audio files was denied. The app cannot scan the library.", "OK");
                        return;
                    }
#endif

                    var result = await FolderPicker.Default.PickAsync(default);
                    if (!result.IsSuccessful) return;

                    // Shared with the Settings picker so both agree on what a picked folder's path is.
                    pathToScan = AndroidStoragePath.ToFileSystemPath(result.Folder.Path);

                    if (!Directory.Exists(pathToScan)) return;

                    _settingsService.UpdateSettings(s => s.BaseAudioFolderPath = pathToScan);
                    OnPropertyChanged(nameof(HasFolderSelected));
                }
                catch (Exception ex)
                {
                    await _dialog.AlertAsync("Error", ex.Message, "OK");
                    return;
                }
            }
            else if (!Directory.Exists(pathToScan))
            {
                // Ask first: the folder may just be on an unmounted drive, and replacing it orphans every cached work under it.
                var repick = await _dialog.ConfirmAsync(
                    "Folder Not Found",
                    $"The configured folder could not be opened:\n{pathToScan}\n\n" +
                    "It may be on a drive that is not connected right now. Pick another folder?",
                    "Pick another folder",
                    "Keep it");

                if (!repick) return;

                try
                {
                    var pick = await FolderPicker.Default.PickAsync(default);
                    if (!pick.IsSuccessful) return;

                    pathToScan = AndroidStoragePath.ToFileSystemPath(pick.Folder.Path);
                    if (!Directory.Exists(pathToScan)) return;

                    _settingsService.UpdateSettings(s => s.BaseAudioFolderPath = pathToScan);
                    OnPropertyChanged(nameof(HasFolderSelected));
                }
                catch (Exception ex)
                {
                    await _dialog.AlertAsync("Error", ex.Message, "OK");
                    return;
                }
            }
        }

        if (IsScanning)
        {
            return;
        }

        try
        {
            _scanStateService.MarkRunning("Scanning — 0 works, 0 audio files");

#if ANDROID
            IsScanning = true;
            ScanProgress = 0;
            ScanProgressText = "Scanning — 0 works, 0 audio files";
            StartScanPolling();
            Platforms.Android.ScanForegroundService.StartScanService();
#else
            IsScanning = true;
            _logger.LogInformation("Library scan started — isCloud: {IsCloud}, path: {Path}", isCloud, LogRedactor.FileName(pathToScan));
            ScanProgress = 0;
            ScanProgressText = "Scanning — 0 works, 0 audio files";
            RunInProcessScan(pathToScan);
#endif
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start library scan — path: {Path}", LogRedactor.FileName(pathToScan));
            IsScanning = false;
            _scanStateService.MarkFailed($"Scan could not be started: {ex.Message}");
            await _dialog.AlertAsync("Scan Error",
                $"Scan failed to start. Check your connection and folder permissions.\n\nPath: {pathToScan}",
                "OK");
        }
    }

    [RelayCommand]
    private async Task OpenAlbumAsync(WorkMetadata album)
    {
        if (album == null) return;

        if (album.IsNsfw && DiscreetMode.IsR18LockedNow)
        {
            if (!await DiscreetMode.EnsureR18UnlockedAsync("Authenticate to open this R-18 work"))
                return;
        }

        // A double tap also fires the single-tap handler; the guard stops two album pages being pushed.
        await NavigationGuard.RunAsync(() =>
            _navigation.GoToAsync(nameof(AlbumPage), new Dictionary<string, object> { { "Album", album } }));
    }

    [RelayCommand]
    private async Task OpenExtrasAsync(WorkMetadata? album)
    {
        if (album == null) return;

        if (album.IsNsfw && DiscreetMode.IsR18LockedNow)
        {
            if (!await DiscreetMode.EnsureR18UnlockedAsync("Authenticate to open this R-18 work's extras"))
                return;
        }

        await NavigationGuard.RunAsync(() =>
            _navigation.GoToAsync(nameof(ExtrasViewerPage), new Dictionary<string, object> { { "Album", album } }));
    }

    [RelayCommand]
    private async Task GoToSettingsAsync()
    {
        await _navigation.GoToAsync("//Settings");
    }

    public void ClearAllWorks()
    {
        _allWorks.Clear();
        Albums.Clear();
        ContinueListening.Clear();
        OnPropertyChanged(nameof(HasContinueListening));
        SelectedWork = null;
    }

    private void RebuildContinueListening()
    {
        var workLookup = new Dictionary<string, WorkMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in _allWorks)
        {
            var key = ScanListing.NormalizePath(w.FolderPath);
            if (!string.IsNullOrEmpty(key)) workLookup[key] = w;
        }

        var desired = new List<(string Key, WorkMetadata Work, WorkPlaybackProgress Progress)>();
        foreach (var progress in _workProgressService.GetRecentlyPlayed(max: 10))
        {
            if (progress.Status != WorkPlayStatus.InProgress || !progress.HasResumePoint) continue;
            var key = ScanListing.NormalizePath(progress.WorkFolderPath);
            if (!workLookup.TryGetValue(key, out var work)) continue;

            // Respect both active shelf filter and R-18 lock so adult works never appear on All Age or while locked.
            if (work.IsNsfw && DiscreetMode.IsR18LockedNow) continue;
            if (string.Equals(SelectedFilter, FilterAllAge, StringComparison.OrdinalIgnoreCase) && !work.IsSfw) continue;
            if (string.Equals(SelectedFilter, FilterR18, StringComparison.OrdinalIgnoreCase) && !work.IsNsfw) continue;

            desired.Add((key, work, progress));
        }

        var wasVisible = ContinueListening.Count > 0;

        // Fast path: same ordered works (every 5-second playback tick) — update bindings in-place with zero view churn.
        if (desired.Count == ContinueListening.Count)
        {
            var sameOrder = true;
            for (var i = 0; i < desired.Count; i++)
            {
                if (!string.Equals(ScanListing.NormalizePath(ContinueListening[i].Work.FolderPath), desired[i].Key, StringComparison.OrdinalIgnoreCase))
                {
                    sameOrder = false;
                    break;
                }
            }

            if (sameOrder)
            {
                for (var i = 0; i < desired.Count; i++)
                    ContinueListening[i].Update(desired[i].Work, desired[i].Progress);
                return;
            }
        }

        // Reconcile membership/order changes cleanly without tearing down surviving item views.
        var desiredKeys = new HashSet<string>(desired.Select(d => d.Key), StringComparer.OrdinalIgnoreCase);
        for (var i = ContinueListening.Count - 1; i >= 0; i--)
        {
            var key = ScanListing.NormalizePath(ContinueListening[i].Work.FolderPath);
            if (!desiredKeys.Contains(key))
                ContinueListening.RemoveAt(i);
        }

        for (var targetIndex = 0; targetIndex < desired.Count; targetIndex++)
        {
            var (key, work, progress) = desired[targetIndex];
            var existingIndex = -1;
            for (var i = targetIndex; i < ContinueListening.Count; i++)
            {
                if (string.Equals(ScanListing.NormalizePath(ContinueListening[i].Work.FolderPath), key, StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = i;
                    break;
                }
            }

            if (existingIndex >= 0)
            {
                ContinueListening[existingIndex].Update(work, progress);
                if (existingIndex != targetIndex)
                    ContinueListening.Move(existingIndex, targetIndex);
            }
            else
            {
                ContinueListening.Insert(targetIndex, new ContinueListeningItem { Work = work, Progress = progress });
            }
        }

        if (wasVisible != (ContinueListening.Count > 0))
            OnPropertyChanged(nameof(HasContinueListening));
    }

    public void Dispose()
    {
        DiscreetMode.R18Locked -= OnR18Locked;
        _workProgressService.ProgressChanged -= OnWorkProgressChanged;
        lock (_scanPollLock)
        {
            _searchDebounceTimer?.Dispose();
            _searchDebounceTimer = null;
            _scanPollTimer?.Dispose();
            _scanPollTimer = null;
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }
}

#if ANDROID
#pragma warning disable CA1416
public class AudioStoragePermission : Microsoft.Maui.ApplicationModel.Permissions.BasePlatformPermission
{
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions
    {
        get
        {
            if (Android.OS.Build.VERSION.SdkInt >= Android.OS.BuildVersionCodes.Tiramisu)
            {
                return new[] { (Android.Manifest.Permission.ReadMediaAudio, true) };
            }
            else
            {
                return new[] { (Android.Manifest.Permission.ReadExternalStorage, true) };
            }
        }
    }
}
#pragma warning restore CA1416
#endif
