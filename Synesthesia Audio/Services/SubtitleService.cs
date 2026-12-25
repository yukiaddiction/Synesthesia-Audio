using System.Collections.Concurrent;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Tracks the active playback scene, auto-loads matching timed subtitles (.lrc/.vtt/.srt) or plain scripts (.txt),
/// merges paired Japanese & English files into a single bilingual timeline, syncs active cues in O(log N), and caches
/// optional JA->EN cue translations locally.
/// </summary>
public sealed partial class SubtitleService : ObservableObject
{
    private const string DisplayModePrefKey = "SubtitleDisplayMode";

    private readonly AudioService _audioService;
    private readonly ExtrasService _extrasService;
    private readonly LibraryCacheService _cacheService;
    private readonly ITranslationService _translationService;
    private readonly ILogger<SubtitleService> _logger;
    private readonly string _translationCacheDir;

    // WorkFolderPath -> cached text/subtitle ExtraFileItems so switching scenes in the same work is instant.
    private readonly ConcurrentDictionary<string, List<ExtraFileItem>> _workTextCache = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _loadCts;
    private string _activeTrackPath = string.Empty;
    private string _activeSourceKey = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnySubtitleOrScript))]
    [NotifyPropertyChangedFor(nameof(SubtitleBadgeText))]
    [NotifyPropertyChangedFor(nameof(SubtitleButtonTooltip))]
    private bool _hasTimedSubtitles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnySubtitleOrScript))]
    [NotifyPropertyChangedFor(nameof(SubtitleBadgeText))]
    [NotifyPropertyChangedFor(nameof(SubtitleButtonTooltip))]
    private bool _hasPlainScript;

    public bool HasAnySubtitleOrScript => HasTimedSubtitles || HasPlainScript;

    public string SubtitleBadgeText => HasTimedSubtitles
        ? "\u25CF CC"
        : (HasPlainScript ? "TXT" : "CC \u2014");

    public string SubtitleButtonTooltip => HasTimedSubtitles
        ? "Synced subtitles loaded — open reader"
        : (HasPlainScript
            ? "Unsynced plain text script available — open reader"
            : "No subtitle or script file (.lrc, .vtt, .srt, .txt) found for this scene");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTranslateToEnglish))]
    private bool _hasBilingualContent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTranslateToEnglish))]
    private bool _hasJapaneseContent;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isTranslating;

    [ObservableProperty]
    private string _selectedTrackLabel = string.Empty;

    [ObservableProperty]
    private string _detectedEncoding = string.Empty;

    [ObservableProperty]
    private string _plainScriptText = string.Empty;

    [ObservableProperty]
    private int _activeCueIndex = -1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLiveCaption))]
    private string _currentPrimaryCaption = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSecondaryCaption))]
    private string _currentSecondaryCaption = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TimingOffsetLabel))]
    private double _timingOffsetSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDualMode))]
    [NotifyPropertyChangedFor(nameof(IsEnglishOnlyMode))]
    [NotifyPropertyChangedFor(nameof(IsJapaneseOnlyMode))]
    private SubtitleDisplayMode _displayMode = SubtitleDisplayMode.Dual;

    public bool IsDualMode => DisplayMode == SubtitleDisplayMode.Dual;
    public bool IsEnglishOnlyMode => DisplayMode == SubtitleDisplayMode.EnglishOnly;
    public bool IsJapaneseOnlyMode => DisplayMode == SubtitleDisplayMode.JapaneseOnly;

    public bool HasLiveCaption => HasTimedSubtitles && !string.IsNullOrWhiteSpace(CurrentPrimaryCaption);
    public bool HasSecondaryCaption => HasTimedSubtitles && !string.IsNullOrWhiteSpace(CurrentSecondaryCaption);
    public bool CanTranslateToEnglish => HasTimedSubtitles && HasJapaneseContent && !HasBilingualContent && !IsTranslating;
    public string TimingOffsetLabel => $"{(TimingOffsetSeconds >= 0 ? "+" : "")}{TimingOffsetSeconds:0.0}s";

    public IReadOnlyList<BilingualSubtitleCue> Cues { get; private set; } = Array.Empty<BilingualSubtitleCue>();
    public IReadOnlyList<SubtitleTrackCandidate> AvailableTracks { get; private set; } = Array.Empty<SubtitleTrackCandidate>();

    public event EventHandler? CuesReloaded;
    public event EventHandler<int>? ActiveCueChanged;

    public SubtitleService(
        AudioService audioService,
        ExtrasService extrasService,
        LibraryCacheService cacheService,
        ITranslationService translationService,
        ILogger<SubtitleService> logger)
    {
        _audioService = audioService;
        _extrasService = extrasService;
        _cacheService = cacheService;
        _translationService = translationService;
        _logger = logger;
        _translationCacheDir = Path.Combine(FileSystem.CacheDirectory, "subtitle_translations");

        var savedMode = Preferences.Get(DisplayModePrefKey, (int)SubtitleDisplayMode.Dual);
        if (Enum.IsDefined(typeof(SubtitleDisplayMode), savedMode))
            _displayMode = (SubtitleDisplayMode)savedMode;

        _audioService.PropertyChanged += OnAudioServicePropertyChanged;
        _cacheService.LibraryChanged += OnLibraryChanged;

        if (_audioService.CurrentTrack != null)
            _ = LoadForTrackAsync(_audioService.CurrentTrack);
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        InvalidateWorkCache();
        if (_audioService.CurrentTrack is { } activeTrack)
            _ = LoadForTrackAsync(activeTrack);
    }

    public void InvalidateWorkCache(string? workFolderPath = null)
    {
        if (string.IsNullOrEmpty(workFolderPath))
            _workTextCache.Clear();
        else
            _workTextCache.TryRemove(ScanListing.NormalizePath(workFolderPath), out _);
    }

    public void SetDisplayMode(SubtitleDisplayMode mode)
    {
        if (DisplayMode == mode) return;
        DisplayMode = mode;
        Preferences.Set(DisplayModePrefKey, (int)mode);
        RefreshActiveCaptions();
        CuesReloaded?.Invoke(this, EventArgs.Empty);
    }

    public void AdjustTimingOffset(double deltaSeconds)
    {
        TimingOffsetSeconds = Math.Clamp(Math.Round(TimingOffsetSeconds + deltaSeconds, 1), -30.0, 30.0);
        UpdateActiveCue(_audioService.Position);
    }

    public void ResetTimingOffset()
    {
        TimingOffsetSeconds = 0;
        UpdateActiveCue(_audioService.Position);
    }

    private void OnAudioServicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
        {
            var track = _audioService.CurrentTrack;
            if (track == null)
                ClearState();
            else if (!string.Equals(track.FilePath, _activeTrackPath, StringComparison.OrdinalIgnoreCase))
                _ = LoadForTrackAsync(track);
        }
        else if (e.PropertyName == nameof(AudioService.Position) && HasTimedSubtitles)
        {
            UpdateActiveCue(_audioService.Position);
        }
    }

    private void ClearState()
    {
        _loadCts?.Cancel();
        _activeTrackPath = string.Empty;
        _activeSourceKey = string.Empty;
        Cues = Array.Empty<BilingualSubtitleCue>();
        AvailableTracks = Array.Empty<SubtitleTrackCandidate>();

        MainThread.BeginInvokeOnMainThread(() =>
        {
            HasTimedSubtitles = false;
            HasPlainScript = false;
            HasBilingualContent = false;
            HasJapaneseContent = false;
            SelectedTrackLabel = string.Empty;
            DetectedEncoding = string.Empty;
            PlainScriptText = string.Empty;
            ActiveCueIndex = -1;
            CurrentPrimaryCaption = string.Empty;
            CurrentSecondaryCaption = string.Empty;
            TimingOffsetSeconds = 0;
            CuesReloaded?.Invoke(this, EventArgs.Empty);
        });
    }

    private async Task LoadForTrackAsync(Track track)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var token = cts.Token;
        _activeTrackPath = track.FilePath;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsLoading = true;
            TimingOffsetSeconds = 0;
        });

        try
        {
            var workPath = !string.IsNullOrEmpty(track.WorkFolderPath)
                ? track.WorkFolderPath
                : _audioService.CurrentAlbumFolderPath;
            if (string.IsNullOrEmpty(workPath))
                workPath = WorkGrouper.GetRemoteDirectory(track.FilePath);

            var work = _cacheService.FindWorkForPath(workPath)
                    ?? _cacheService.FindWorkForPath(track.FilePath)
                    ?? new WorkMetadata { FolderPath = workPath };
            var normWork = ScanListing.NormalizePath(work.FolderPath);

            if (!_workTextCache.TryGetValue(normWork, out var textExtras))
            {
                var allExtras = await _extrasService.DiscoverExtrasAsync(work, token).ConfigureAwait(false);
                textExtras = allExtras.Where(e => e.Kind == ExtraFileKind.Text).ToList();
                _workTextCache[normWork] = textExtras;
            }

            if (token.IsCancellationRequested) return;

            var byPath = textExtras.ToDictionary(e => e.FilePath, StringComparer.OrdinalIgnoreCase);
            var candidates = SubtitleMatcher.MatchForTrack(
                track.FilePath,
                textExtras.Select(e => (e.FilePath, e.RelativePath)));

            AvailableTracks = candidates;

            var exactTimed = candidates
                .Where(c => c.IsExactStemMatch && c.Format is SubtitleFormat.Lrc or SubtitleFormat.Vtt or SubtitleFormat.Srt)
                .ToList();

            if (exactTimed.Count > 0)
            {
                await LoadBestTimedTracksAsync(exactTimed, byPath, token).ConfigureAwait(false);
                return;
            }

            var textFallback = candidates.FirstOrDefault(c => c.Format == SubtitleFormat.PlainText);
            if (textFallback != null && byPath.TryGetValue(textFallback.FilePath, out var scriptExtra))
            {
                await LoadPlainScriptAsync(scriptExtra, textFallback.RelativePath, token).ConfigureAwait(false);
                return;
            }

            ClearLoadedContentKeepCandidates();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Loading subtitles failed for {File}", LogRedactor.FileName(track.FilePath));
            ClearLoadedContentKeepCandidates();
        }
        finally
        {
            MainThread.BeginInvokeOnMainThread(() => IsLoading = false);
        }
    }

    /// <summary>
    /// Handles all bilingual cases: paired separate JP + EN files (by path hint OR content inspection),
    /// single bilingual file, or single-language file with optional cached translation hydration.
    /// </summary>
    private async Task LoadBestTimedTracksAsync(
        List<SubtitleTrackCandidate> exactTimed,
        Dictionary<string, ExtraFileItem> byPath,
        CancellationToken token)
    {
        var loaded = new List<(SubtitleTrackCandidate Candidate, IReadOnlyList<SubtitleCue> Raw, IReadOnlyList<BilingualSubtitleCue> Bilingual, SubtitleLanguage DetectedLang, string Encoding)>();

        // Read up to 4 exact timed candidates (e.g., JP + EN + alternate format) to accurately pair languages.
        foreach (var candidate in exactTimed.Take(4))
        {
            if (!byPath.TryGetValue(candidate.FilePath, out var extra)) continue;
            var decoded = await _extrasService.ReadTextAsync(extra, token).ConfigureAwait(false);
            var raw = SubtitleParser.Parse(decoded.Text, candidate.Format);
            if (raw.Count == 0) continue;

            var bilingual = SubtitleParser.ToBilingualCues(raw, candidate.Language == SubtitleLanguage.Bilingual ? SubtitleLanguage.Unknown : candidate.Language);
            var detectedLang = candidate.Language != SubtitleLanguage.Unknown
                ? candidate.Language
                : SubtitleParser.DetectContentLanguage(bilingual);

            loaded.Add((candidate, raw, bilingual, detectedLang, decoded.EncodingName));
        }

        if (loaded.Count == 0)
        {
            ClearLoadedContentKeepCandidates();
            return;
        }

        var jpTrack = loaded.FirstOrDefault(x => x.DetectedLang == SubtitleLanguage.Japanese);
        var enTrack = loaded.FirstOrDefault(x => x.DetectedLang == SubtitleLanguage.English);

        IReadOnlyList<BilingualSubtitleCue> finalCues;
        string label;
        string encoding;
        string sourceKey;

        if (jpTrack.Candidate != null && enTrack.Candidate != null &&
            !string.Equals(jpTrack.Candidate.FilePath, enTrack.Candidate.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            finalCues = SubtitleMatcher.MergeTracks(jpTrack.Raw, enTrack.Raw);
            label = $"Dual: {WorkGrouper.GetRemoteFileName(jpTrack.Candidate.RelativePath)} + {WorkGrouper.GetRemoteFileName(enTrack.Candidate.RelativePath)}";
            encoding = jpTrack.Encoding == enTrack.Encoding ? jpTrack.Encoding : $"{jpTrack.Encoding} / {enTrack.Encoding}";
            sourceKey = jpTrack.Candidate.FilePath + "|" + enTrack.Candidate.FilePath;
        }
        else
        {
            var primary = loaded.FirstOrDefault(x => x.DetectedLang == SubtitleLanguage.Bilingual);
            if (primary.Candidate == null) primary = loaded[0];

            finalCues = primary.Bilingual;
            label = primary.Candidate.RelativePath;
            encoding = primary.Encoding;
            sourceKey = primary.Candidate.FilePath;

            // Hydrate previously cached JA->EN translation if this track is Japanese-only.
            if (SubtitleParser.DetectContentLanguage(finalCues) == SubtitleLanguage.Japanese)
            {
                var cachedEn = await TryLoadCachedTranslationAsync(sourceKey, finalCues.Count, token).ConfigureAwait(false);
                if (cachedEn != null)
                {
                    finalCues = finalCues.Select((c, idx) =>
                        new BilingualSubtitleCue(c.Start, c.End, c.JapaneseText, cachedEn[idx])).ToList();
                }
            }
        }

        ApplyTimedCues(finalCues, label, encoding, sourceKey);
    }

    public async Task SelectCandidateAsync(SubtitleTrackCandidate candidate)
    {
        if (candidate == null) return;

        var workPath = !string.IsNullOrEmpty(_audioService.CurrentTrack?.WorkFolderPath)
            ? _audioService.CurrentTrack.WorkFolderPath
            : _audioService.CurrentAlbumFolderPath;
        var normWork = ScanListing.NormalizePath(workPath);

        ExtraFileItem? extra = null;
        if (_workTextCache.TryGetValue(normWork, out var list))
            extra = list.FirstOrDefault(e => string.Equals(e.FilePath, candidate.FilePath, StringComparison.OrdinalIgnoreCase));

        extra ??= new ExtraFileItem
        {
            FilePath = candidate.FilePath,
            LocalPath = candidate.FilePath,
            FileName = WorkGrouper.GetRemoteFileName(candidate.FilePath),
            RelativePath = candidate.RelativePath,
            Kind = ExtraFileKind.Text,
            IsCloud = !File.Exists(candidate.FilePath)
        };

        IsLoading = true;
        try
        {
            if (candidate.Format == SubtitleFormat.PlainText)
            {
                await LoadPlainScriptAsync(extra, candidate.RelativePath, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            var decoded = await _extrasService.ReadTextAsync(extra).ConfigureAwait(false);
            var raw = SubtitleParser.Parse(decoded.Text, candidate.Format);
            var cues = SubtitleParser.ToBilingualCues(raw, candidate.Language == SubtitleLanguage.Bilingual ? SubtitleLanguage.Unknown : candidate.Language);

            if (SubtitleParser.DetectContentLanguage(cues) == SubtitleLanguage.Japanese)
            {
                var cachedEn = await TryLoadCachedTranslationAsync(candidate.FilePath, cues.Count, CancellationToken.None).ConfigureAwait(false);
                if (cachedEn != null)
                {
                    cues = cues.Select((c, idx) => new BilingualSubtitleCue(c.Start, c.End, c.JapaneseText, cachedEn[idx])).ToList();
                }
            }

            ApplyTimedCues(cues, candidate.RelativePath, decoded.EncodingName, candidate.FilePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Selecting subtitle candidate failed");
        }
        finally
        {
            MainThread.BeginInvokeOnMainThread(() => IsLoading = false);
        }
    }

    private async Task LoadPlainScriptAsync(ExtraFileItem extra, string label, CancellationToken token)
    {
        var decoded = await _extrasService.ReadTextAsync(extra, token).ConfigureAwait(false);
        Cues = Array.Empty<BilingualSubtitleCue>();
        _activeSourceKey = extra.FilePath;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            HasTimedSubtitles = false;
            HasPlainScript = !string.IsNullOrWhiteSpace(decoded.Text);
            HasBilingualContent = false;
            HasJapaneseContent = SubtitleParser.ContainsJapanese(decoded.Text);
            SelectedTrackLabel = label;
            DetectedEncoding = decoded.EncodingName;
            PlainScriptText = decoded.Text;
            ActiveCueIndex = -1;
            CurrentPrimaryCaption = string.Empty;
            CurrentSecondaryCaption = string.Empty;
            CuesReloaded?.Invoke(this, EventArgs.Empty);
        });
    }

    private void ApplyTimedCues(IReadOnlyList<BilingualSubtitleCue> cues, string label, string encoding, string sourceKey)
    {
        Cues = cues;
        _activeSourceKey = sourceKey;
        var hasJp = cues.Any(c => c.HasJapanese);
        var hasEn = cues.Any(c => c.HasEnglish);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            HasTimedSubtitles = cues.Count > 0;
            HasPlainScript = false;
            PlainScriptText = string.Empty;
            HasJapaneseContent = hasJp;
            HasBilingualContent = hasJp && hasEn;
            SelectedTrackLabel = label;
            DetectedEncoding = encoding;
            ActiveCueIndex = -1;
            UpdateActiveCue(_audioService.Position);
            CuesReloaded?.Invoke(this, EventArgs.Empty);
        });
    }

    private void ClearLoadedContentKeepCandidates()
    {
        Cues = Array.Empty<BilingualSubtitleCue>();
        _activeSourceKey = string.Empty;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            HasTimedSubtitles = false;
            HasPlainScript = false;
            HasBilingualContent = false;
            HasJapaneseContent = false;
            SelectedTrackLabel = string.Empty;
            DetectedEncoding = string.Empty;
            PlainScriptText = string.Empty;
            ActiveCueIndex = -1;
            CurrentPrimaryCaption = string.Empty;
            CurrentSecondaryCaption = string.Empty;
            CuesReloaded?.Invoke(this, EventArgs.Empty);
        });
    }

    public async Task<(bool Success, string? ErrorMessage)> TranslateCuesAsync(CancellationToken cancellationToken = default)
    {
        if (!HasTimedSubtitles || Cues.Count == 0 || IsTranslating)
            return (false, null);

        if (_translationService.RateLimitRemaining is { } wait)
            return (false, $"Translation services are busy. Try again in {(int)Math.Ceiling(wait.TotalSeconds)} seconds.");

        MainThread.BeginInvokeOnMainThread(() => IsTranslating = true);
        try
        {
            var currentCues = Cues.ToList();
            var indices = new List<int>();
            var texts = new List<string>();
            for (var i = 0; i < currentCues.Count; i++)
            {
                if (currentCues[i].HasJapanese && !currentCues[i].HasEnglish)
                {
                    indices.Add(i);
                    texts.Add(currentCues[i].JapaneseText);
                }
            }

            if (texts.Count == 0)
                return (true, null);

            var translated = await _translationService.TranslateJaToEnBatchAsync(texts, cancellationToken: cancellationToken).ConfigureAwait(false);
            var updated = new List<BilingualSubtitleCue>(currentCues);
            var count = Math.Min(indices.Count, translated.Count);
            for (var i = 0; i < count; i++)
            {
                var idx = indices[i];
                var en = translated[i] ?? string.Empty;
                updated[idx] = updated[idx] with { EnglishText = en };
            }

            if (!string.IsNullOrEmpty(_activeSourceKey))
                await SaveCachedTranslationAsync(_activeSourceKey, updated.Select(c => c.EnglishText).ToList()).ConfigureAwait(false);

            ApplyTimedCues(updated, SelectedTrackLabel, DetectedEncoding, _activeSourceKey);
            return (true, null);
        }
        catch (OperationCanceledException)
        {
            return (false, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Translating synced subtitle cues failed");
            return (false, ex.Message);
        }
        finally
        {
            MainThread.BeginInvokeOnMainThread(() => IsTranslating = false);
        }
    }

    private void UpdateActiveCue(TimeSpan rawPosition)
    {
        if (!HasTimedSubtitles || Cues.Count == 0) return;

        var adjusted = rawPosition + TimeSpan.FromSeconds(TimingOffsetSeconds);
        if (adjusted < TimeSpan.Zero) adjusted = TimeSpan.Zero;

        var idx = SubtitleParser.FindActiveCueIndex(Cues, adjusted);
        if (idx == ActiveCueIndex) return;

        ActiveCueIndex = idx;
        RefreshActiveCaptions();
        ActiveCueChanged?.Invoke(this, idx);
    }

    private void RefreshActiveCaptions()
    {
        if (ActiveCueIndex >= 0 && ActiveCueIndex < Cues.Count)
        {
            var cue = Cues[ActiveCueIndex];
            CurrentPrimaryCaption = cue.GetPrimary(DisplayMode);
            CurrentSecondaryCaption = cue.GetSecondary(DisplayMode);
        }
        else
        {
            CurrentPrimaryCaption = string.Empty;
            CurrentSecondaryCaption = string.Empty;
        }
    }

    private string GetTranslationCachePath(string sourceKey)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sourceKey)))[..24];
        return Path.Combine(_translationCacheDir, $"{hash}.json");
    }

    private async Task<List<string>?> TryLoadCachedTranslationAsync(string sourceKey, int expectedCount, CancellationToken ct)
    {
        try
        {
            var path = GetTranslationCachePath(sourceKey);
            if (!File.Exists(path)) return null;
            var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            var lines = JsonSerializer.Deserialize<List<string>>(json);
            return lines != null && lines.Count == expectedCount ? lines : null;
        }
        catch
        {
            return null;
        }
    }

    private async Task SaveCachedTranslationAsync(string sourceKey, List<string> englishLines)
    {
        try
        {
            Directory.CreateDirectory(_translationCacheDir);
            var path = GetTranslationCachePath(sourceKey);
            var json = JsonSerializer.Serialize(englishLines);
            await File.WriteAllTextAsync(path, json).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Saving cached subtitle translation failed");
        }
    }
}
