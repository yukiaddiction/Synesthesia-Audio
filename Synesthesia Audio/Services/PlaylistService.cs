using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Manages user-created cross-work playlists persisted via <see cref="JsonFileStore{T}"/>.
/// </summary>
public sealed class PlaylistService : IDisposable
{
    private readonly JsonFileStore<List<UserPlaylist>> _store;
    private readonly ILogger<PlaylistService> _logger;
    private readonly object _lock = new();
    private List<UserPlaylist> _playlists = new();
    private Task? _loaded;

    public event EventHandler? PlaylistsChanged;

    public PlaylistService(ILogger<PlaylistService> logger)
    {
        _logger = logger;
        var appDataDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _store = new JsonFileStore<List<UserPlaylist>>(
            Path.Combine(appDataDir, "SynesthesiaAudio_Playlists.json"),
            saveDebounceMs: 300);
        _store.LoadFailed += ex => _logger.LogWarning(ex, "Playlists: unreadable file kept as .bak");
        _store.SaveFailed += ex => _logger.LogWarning(ex, "Playlists: save failed");
    }

    public Task Loaded
    {
        get
        {
            lock (_lock)
            {
                return _loaded ??= LoadIntoMemoryAsync();
            }
        }
    }

    private async Task LoadIntoMemoryAsync()
    {
        try
        {
            var list = await _store.Loaded.ConfigureAwait(false);
            lock (_lock)
            {
                if (_playlists.Count == 0 && list.Count > 0)
                    _playlists = list;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Playlists: load failed");
        }
    }

    public IReadOnlyList<UserPlaylist> GetAll()
    {
        lock (_lock)
            return _playlists.Select(Clone).ToList();
    }

    public UserPlaylist? GetById(string id)
    {
        lock (_lock)
        {
            var found = _playlists.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            return found != null ? Clone(found) : null;
        }
    }

    public UserPlaylist CreatePlaylist(string name)
    {
        var trimmed = string.IsNullOrWhiteSpace(name) ? "Untitled Playlist" : name.Trim();
        var playlist = new UserPlaylist
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = trimmed,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };

        lock (_lock)
        {
            _playlists.Add(playlist);
            PersistLocked();
        }

        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return Clone(playlist);
    }

    public bool RenamePlaylist(string id, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return false;
        lock (_lock)
        {
            var target = _playlists.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (target == null) return false;
            target.Name = newName.Trim();
            target.UpdatedUtc = DateTime.UtcNow;
            PersistLocked();
        }
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool DeletePlaylist(string id)
    {
        lock (_lock)
        {
            var removed = _playlists.RemoveAll(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (removed == 0) return false;
            PersistLocked();
        }
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool AddTrack(string playlistId, PlaylistTrackItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.TrackFilePath)) return false;
        lock (_lock)
        {
            var target = _playlists.FirstOrDefault(p => string.Equals(p.Id, playlistId, StringComparison.Ordinal));
            if (target == null) return false;

            target.Items.Add(item);
            target.UpdatedUtc = DateTime.UtcNow;
            PersistLocked();
        }
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool RemoveTrackAt(string playlistId, int index)
    {
        lock (_lock)
        {
            var target = _playlists.FirstOrDefault(p => string.Equals(p.Id, playlistId, StringComparison.Ordinal));
            if (target == null || index < 0 || index >= target.Items.Count) return false;
            target.Items.RemoveAt(index);
            target.UpdatedUtc = DateTime.UtcNow;
            PersistLocked();
        }
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool MoveTrack(string playlistId, int fromIndex, int toIndex)
    {
        lock (_lock)
        {
            var target = _playlists.FirstOrDefault(p => string.Equals(p.Id, playlistId, StringComparison.Ordinal));
            if (target == null) return false;
            if (fromIndex < 0 || fromIndex >= target.Items.Count || toIndex < 0 || toIndex >= target.Items.Count || fromIndex == toIndex)
                return false;

            var item = target.Items[fromIndex];
            target.Items.RemoveAt(fromIndex);
            target.Items.Insert(toIndex, item);
            target.UpdatedUtc = DateTime.UtcNow;
            PersistLocked();
        }
        PlaylistsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void FlushPendingSave()
    {
        try { _store.FlushAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { _logger.LogDebug(ex, "Playlists flush failed"); }
    }

    private void PersistLocked()
    {
        _store.Replace(_playlists.Select(Clone).ToList());
    }

    private static UserPlaylist Clone(UserPlaylist p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        CreatedUtc = p.CreatedUtc,
        UpdatedUtc = p.UpdatedUtc,
        Items = p.Items.Select(i => new PlaylistTrackItem
        {
            WorkFolderPath = i.WorkFolderPath,
            WorkTitle = i.WorkTitle,
            TrackFilePath = i.TrackFilePath,
            Title = i.Title,
            TranslatedTitle = i.TranslatedTitle,
            VoiceActors = i.VoiceActors,
            CoverImagePath = i.CoverImagePath,
            IsNsfw = i.IsNsfw
        }).ToList()
    };

    public void Dispose()
    {
        try { _store.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
        catch (Exception ex) { _logger.LogDebug(ex, "Playlists dispose failed"); }
    }
}
