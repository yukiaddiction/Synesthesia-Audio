using System.Collections.ObjectModel;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Services;

namespace Synesthesia_Audio.ViewModels;

public sealed record TagMappingRow(string Key, string Value);

/// <summary>
/// Holds the tag mapping logic outside the page so filtering, remapping and cleanup can be tested without a UI.
/// </summary>
public class TagMappingViewModel
{
    private readonly TagMappingService _tagService;
    private readonly LibraryCacheService _cacheService;
    private readonly MainViewModel _mainViewModel;
    private readonly ILogger<TagMappingViewModel> _logger;
    private readonly SemaphoreSlim _remapGate = new(1, 1);

    private Dictionary<string, string> _allMappings = new(StringComparer.OrdinalIgnoreCase);
    private string _searchText = string.Empty;

    public TagMappingViewModel(
        TagMappingService tagService,
        LibraryCacheService cacheService,
        MainViewModel mainViewModel,
        ILogger<TagMappingViewModel> logger)
    {
        _tagService = tagService;
        _cacheService = cacheService;
        _mainViewModel = mainViewModel;
        _logger = logger;
    }

    public ObservableCollection<TagMappingRow> Rows { get; } = new();

    public bool IsEmpty => Rows.Count == 0;

    public string SearchText
    {
        get => _searchText;
        set
        {
            var trimmed = value?.Trim() ?? string.Empty;
            if (string.Equals(_searchText, trimmed, StringComparison.Ordinal)) return;

            _searchText = trimmed;
            ApplyFilter();
        }
    }

    public void Load() => ApplyFilter(forceReload: true);

    public void AddMapping(string jpKey, string engValue)
    {
        _tagService.AddOrUpdateMapping(jpKey, engValue);
        Load();
    }

    public void RemoveMapping(string jpKey)
    {
        _tagService.RemoveMapping(jpKey);
        Load();
    }

    /// <summary>Updates the row in place and remaps the library off the UI thread without resetting built-in edits.</summary>
    public async Task SaveMappingAsync(string jpKey, string engValue)
    {
        _tagService.AddOrUpdateMapping(jpKey, engValue);
        var updatedValue = _tagService.MapTag(jpKey);
        _allMappings[jpKey.Trim()] = updatedValue;

        // Update the visible row immediately so scrolling/recycling never reverts the saved value.
        MainThread.BeginInvokeOnMainThread(() =>
        {
            for (int i = 0; i < Rows.Count; i++)
            {
                if (string.Equals(Rows[i].Key, jpKey, StringComparison.OrdinalIgnoreCase))
                {
                    Rows[i] = new TagMappingRow(Rows[i].Key, updatedValue);
                    break;
                }
            }
        });

        await _remapGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() => _cacheService.ReMapAllWorkGenres(_tagService)).ConfigureAwait(false);
            await MainThread.InvokeOnMainThreadAsync(() => _mainViewModel.RefreshFromCache()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Library refresh after tag update failed");
        }
        finally
        {
            _remapGate.Release();
        }
    }

    public async Task CleanAndResetAsync()
    {
        await _remapGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() => _cacheService.CleanAndReMapAllWorkGenres(_tagService)).ConfigureAwait(false);
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                _mainViewModel.RefreshFromCache();
                Load();
            }).ConfigureAwait(false);
        }
        finally
        {
            _remapGate.Release();
        }
    }

    private void ApplyFilter(bool forceReload = false)
    {
        if (forceReload) _allMappings = _tagService.GetAllMappings();

        IEnumerable<KeyValuePair<string, string>> filtered = _allMappings;
        if (_searchText.Length > 0)
        {
            filtered = filtered.Where(kvp =>
                kvp.Key.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                kvp.Value.Contains(_searchText, StringComparison.OrdinalIgnoreCase));
        }

        Rows.Clear();
        foreach (var kvp in filtered.OrderBy(k => k.Key))
            Rows.Add(new TagMappingRow(kvp.Key, kvp.Value));
    }
}
