using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Persists audiobook-style per-work resume positions and play status (<see cref="WorkPlayStatus"/>) separately
/// from the active queue session so switching works never loses where you left off.
/// </summary>
public sealed class WorkProgressService : IDisposable
{
    private readonly JsonFileStore<Dictionary<string, WorkPlaybackProgress>> _store;
    private readonly ILogger<WorkProgressService> _logger;
    private readonly object _loadLock = new();
    private readonly ConcurrentDictionary<string, WorkPlaybackProgress> _items = new(StringComparer.OrdinalIgnoreCase);
    private Task? _loaded;

    public event EventHandler<string>? ProgressChanged;

    public WorkProgressService(ILogger<WorkProgressService> logger)
    {
        _logger = logger;
        var appDataDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _store = new JsonFileStore<Dictionary<string, WorkPlaybackProgress>>(
            Path.Combine(appDataDir, "SynesthesiaAudio_WorkProgress.json"),
            saveDebounceMs: 500);
        _store.LoadFailed += ex => _logger.LogWarning(ex, "WorkProgress: unreadable file kept as .bak");
        _store.SaveFailed += ex => _logger.LogWarning(ex, "WorkProgress: save failed");
    }

    public Task Loaded
    {
        get
        {
            lock (_loadLock)
            {
                return _loaded ??= LoadIntoMemoryAsync();
            }
        }
    }

    private async Task LoadIntoMemoryAsync()
    {
        try
        {
            var data = await _store.Loaded.ConfigureAwait(false);
            foreach (var kvp in data)
            {
                var key = NormalizeKey(kvp.Key);
                if (string.IsNullOrEmpty(key) || kvp.Value == null) continue;
                kvp.Value.WorkFolderPath = string.IsNullOrEmpty(kvp.Value.WorkFolderPath) ? kvp.Key : kvp.Value.WorkFolderPath;
                kvp.Value.CompletedTrackPaths ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _items.TryAdd(key, kvp.Value);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "WorkProgress: load failed");
        }
    }

    public WorkPlaybackProgress? GetProgress(string? workFolderPath)
    {
        var key = NormalizeKey(workFolderPath);
        if (string.IsNullOrEmpty(key)) return null;
        return _items.TryGetValue(key, out var progress) ? progress : null;
    }

    public WorkPlayStatus GetStatus(string? workFolderPath) =>
        GetProgress(workFolderPath)?.Status ?? WorkPlayStatus.Unplayed;

    public DateTime GetLastPlayedUtc(string? workFolderPath) =>
        GetProgress(workFolderPath)?.LastPlayedUtc ?? DateTime.MinValue;

    public IReadOnlyList<WorkPlaybackProgress> GetRecentlyPlayed(int max = 12) =>
        _items.Values
            .Where(p => p.LastPlayedUtc > DateTime.MinValue)
            .OrderByDescending(p => p.LastPlayedUtc)
            .Take(max)
            .ToList();

    public void RecordProgress(
        string? workFolderPath,
        string? trackFilePath,
        string? trackTitle,
        double positionSeconds,
        double durationSeconds,
        bool trackCompleted = false,
        int totalTracksInWork = 0)
    {
        var key = NormalizeKey(workFolderPath);
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(trackFilePath)) return;

        var clampedPos = Math.Max(0, positionSeconds);
        var clampedDur = Math.Max(0, durationSeconds);
        var reachedEnd = trackCompleted || (clampedDur > 5 && clampedPos >= clampedDur * 0.92);

        var entry = _items.AddOrUpdate(
            key,
            _ => BuildNew(workFolderPath!, trackFilePath, trackTitle, clampedPos, clampedDur, reachedEnd, totalTracksInWork),
            (_, existing) => UpdateExisting(existing, trackFilePath, trackTitle, clampedPos, clampedDur, reachedEnd, totalTracksInWork));

        PersistSnapshot();
        ProgressChanged?.Invoke(this, entry.WorkFolderPath);
    }

    public void SetStatus(string? workFolderPath, WorkPlayStatus status)
    {
        var key = NormalizeKey(workFolderPath);
        if (string.IsNullOrEmpty(key)) return;

        var entry = _items.AddOrUpdate(
            key,
            _ => new WorkPlaybackProgress
            {
                WorkFolderPath = workFolderPath!,
                Status = status,
                LastPlayedUtc = status == WorkPlayStatus.Unplayed ? DateTime.MinValue : DateTime.UtcNow
            },
            (_, existing) =>
            {
                existing.Status = status;
                if (status == WorkPlayStatus.Unplayed)
                {
                    existing.PositionSeconds = 0;
                    existing.LastTrackFilePath = string.Empty;
                    existing.LastTrackTitle = string.Empty;
                    existing.CompletedTrackPaths.Clear();
                }
                else if (existing.LastPlayedUtc == DateTime.MinValue)
                {
                    existing.LastPlayedUtc = DateTime.UtcNow;
                }
                return existing;
            });

        PersistSnapshot();
        ProgressChanged?.Invoke(this, entry.WorkFolderPath);
    }

    public void FlushPendingSave()
    {
        try { _store.FlushAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { _logger.LogDebug(ex, "WorkProgress flush failed"); }
    }

    private static WorkPlaybackProgress BuildNew(
        string workFolderPath,
        string trackFilePath,
        string? trackTitle,
        double pos,
        double dur,
        bool reachedEnd,
        int totalTracks)
    {
        var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (reachedEnd) completed.Add(trackFilePath);

        var status = (reachedEnd && totalTracks > 0 && completed.Count >= totalTracks)
            ? WorkPlayStatus.Completed
            : WorkPlayStatus.InProgress;

        return new WorkPlaybackProgress
        {
            WorkFolderPath = workFolderPath,
            LastTrackFilePath = trackFilePath,
            LastTrackTitle = trackTitle ?? string.Empty,
            PositionSeconds = reachedEnd ? 0 : pos,
            DurationSeconds = dur,
            LastPlayedUtc = DateTime.UtcNow,
            Status = status,
            CompletedTrackPaths = completed
        };
    }

    private static WorkPlaybackProgress UpdateExisting(
        WorkPlaybackProgress existing,
        string trackFilePath,
        string? trackTitle,
        double pos,
        double dur,
        bool reachedEnd,
        int totalTracks)
    {
        existing.LastTrackFilePath = trackFilePath;
        existing.LastTrackTitle = trackTitle ?? existing.LastTrackTitle;
        existing.PositionSeconds = reachedEnd ? 0 : pos;
        if (dur > 0) existing.DurationSeconds = dur;
        existing.LastPlayedUtc = DateTime.UtcNow;
        existing.CompletedTrackPaths ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (reachedEnd)
            existing.CompletedTrackPaths.Add(trackFilePath);

        if (reachedEnd && totalTracks > 0 && existing.CompletedTrackPaths.Count >= totalTracks)
            existing.Status = WorkPlayStatus.Completed;
        else if (existing.Status != WorkPlayStatus.Completed || pos >= 5)
            existing.Status = WorkPlayStatus.InProgress;

        return existing;
    }

    private void PersistSnapshot()
    {
        var snapshot = new Dictionary<string, WorkPlaybackProgress>(_items.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in _items)
            snapshot[kvp.Key] = kvp.Value;
        _store.Replace(snapshot);
    }

    private static string NormalizeKey(string? path) => ScanListing.NormalizePath(path);

    public void Dispose()
    {
        try { _store.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
        catch (Exception ex) { _logger.LogDebug(ex, "WorkProgress dispose failed"); }
    }
}
