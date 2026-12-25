using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services;

namespace Synesthesia_Audio.ViewModels;

public sealed partial class PlaylistsViewModel : BaseViewModel
{
    private readonly PlaylistService _playlistService;
    private readonly AudioService _audioService;
    private readonly DiscreetModeService _discreetMode;
    private readonly IDialogService _dialog;
    private readonly ILogger<PlaylistsViewModel> _logger;

    public DiscreetModeService DiscreetMode => _discreetMode;

    public ObservableCollection<UserPlaylist> Playlists { get; } = new();
    public ObservableCollection<PlaylistTrackItem> SelectedItems { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPlaylist))]
    [NotifyPropertyChangedFor(nameof(SelectedPlaylistTitle))]
    [NotifyPropertyChangedFor(nameof(SelectedPlaylistSummary))]
    [NotifyPropertyChangedFor(nameof(SelectedPlaylistContainsNsfw))]
    private UserPlaylist? _selectedPlaylist;

    public bool HasSelectedPlaylist => SelectedPlaylist != null;
    public bool HasPlaylists => Playlists.Count > 0;
    public string SelectedPlaylistTitle => SelectedPlaylist?.Name ?? "Pick a playlist";
    public string SelectedPlaylistSummary => SelectedPlaylist?.SummaryText ?? string.Empty;
    public bool SelectedPlaylistContainsNsfw => SelectedPlaylist?.ContainsNsfw == true;

    public PlaylistsViewModel(
        PlaylistService playlistService,
        AudioService audioService,
        DiscreetModeService discreetMode,
        IDialogService dialog,
        ILogger<PlaylistsViewModel> logger)
    {
        Title = "Playlists";
        _playlistService = playlistService;
        _audioService = audioService;
        _discreetMode = discreetMode;
        _dialog = dialog;
        _logger = logger;

        _playlistsChangedHandler = (_, _) => MainThread.BeginInvokeOnMainThread(Reload);
        _playlistService.PlaylistsChanged += _playlistsChangedHandler;
    }

    private readonly EventHandler _playlistsChangedHandler;

    public async Task InitializeAsync()
    {
        await _playlistService.Loaded;
        MainThread.BeginInvokeOnMainThread(Reload);
    }

    public void Cleanup()
    {
        _playlistService.PlaylistsChanged -= _playlistsChangedHandler;
    }

    private void Reload()
    {
        var previousId = SelectedPlaylist?.Id;
        var all = _playlistService.GetAll();
        Playlists.Clear();
        foreach (var p in all) Playlists.Add(p);

        OnPropertyChanged(nameof(HasPlaylists));

        SelectedPlaylist = (!string.IsNullOrEmpty(previousId)
            ? Playlists.FirstOrDefault(p => p.Id == previousId)
            : null) ?? Playlists.FirstOrDefault();

        SyncSelectedItems();
    }

    partial void OnSelectedPlaylistChanged(UserPlaylist? value) => SyncSelectedItems();

    private void SyncSelectedItems()
    {
        SelectedItems.Clear();
        if (SelectedPlaylist?.Items != null)
        {
            foreach (var item in SelectedPlaylist.Items)
                SelectedItems.Add(item);
        }
        OnPropertyChanged(nameof(SelectedPlaylistTitle));
        OnPropertyChanged(nameof(SelectedPlaylistSummary));
        OnPropertyChanged(nameof(SelectedPlaylistContainsNsfw));
    }

    [RelayCommand]
    private void SelectPlaylist(UserPlaylist? playlist)
    {
        if (playlist == null) return;
        SelectedPlaylist = playlist;
    }

    [RelayCommand]
    private async Task CreatePlaylistAsync()
    {
        var name = await _dialog.PromptAsync("New Playlist", "Enter a name for this cross-work playlist:", "Create", "Cancel", "e.g. Sleep & Rain");
        if (string.IsNullOrWhiteSpace(name)) return;
        var created = _playlistService.CreatePlaylist(name);
        SelectedPlaylist = Playlists.FirstOrDefault(p => p.Id == created.Id) ?? created;
    }

    [RelayCommand]
    private async Task RenamePlaylistAsync()
    {
        if (SelectedPlaylist == null) return;
        var name = await _dialog.PromptAsync("Rename Playlist", "Enter a new playlist name:", "Save", "Cancel", initialValue: SelectedPlaylist.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        _playlistService.RenamePlaylist(SelectedPlaylist.Id, name);
    }

    [RelayCommand]
    private async Task DeletePlaylistAsync()
    {
        if (SelectedPlaylist == null) return;
        var confirmed = await _dialog.ConfirmAsync("Delete Playlist?", $"Delete \"{SelectedPlaylist.Name}\"? Your audio files will not be affected.", "Delete", "Cancel");
        if (!confirmed) return;
        _playlistService.DeletePlaylist(SelectedPlaylist.Id);
    }

    [RelayCommand]
    private async Task PlayPlaylistAsync()
    {
        if (SelectedPlaylist == null || SelectedPlaylist.Items.Count == 0) return;
        await PlayFromIndexAsync(0);
    }

    [RelayCommand]
    private async Task PlayItemAsync(PlaylistTrackItem? item)
    {
        if (item == null || SelectedPlaylist == null) return;
        var index = SelectedItems.IndexOf(item);
        if (index < 0) return;
        await PlayFromIndexAsync(index);
    }

    private async Task PlayFromIndexAsync(int index)
    {
        if (SelectedPlaylist == null || SelectedPlaylist.Items.Count == 0) return;

        var items = SelectedPlaylist.Items;
        var hasNsfw = items.Any(i => i.IsNsfw);
        if (hasNsfw && _discreetMode.IsR18LockedNow)
        {
            if (!await _discreetMode.EnsureR18UnlockedAsync("Authenticate to play a playlist containing R-18 scenes"))
                return;
        }

        var tracks = items.Select(i => new Track
        {
            Title = i.Title,
            TranslatedTitle = i.TranslatedTitle,
            FilePath = i.TrackFilePath,
            CoverImagePath = i.CoverImagePath,
            VoiceActors = i.VoiceActors,
            IsNsfw = i.IsNsfw,
            WorkFolderPath = i.WorkFolderPath
        }).ToList();

        _audioService.PlayPlaylist(tracks, index);
    }

    [RelayCommand]
    private void RemoveItem(PlaylistTrackItem? item)
    {
        if (item == null || SelectedPlaylist == null) return;
        var idx = SelectedItems.IndexOf(item);
        if (idx >= 0) _playlistService.RemoveTrackAt(SelectedPlaylist.Id, idx);
    }

    [RelayCommand]
    private void MoveItemUp(PlaylistTrackItem? item)
    {
        if (item == null || SelectedPlaylist == null) return;
        var idx = SelectedItems.IndexOf(item);
        if (idx > 0) _playlistService.MoveTrack(SelectedPlaylist.Id, idx, idx - 1);
    }

    [RelayCommand]
    private void MoveItemDown(PlaylistTrackItem? item)
    {
        if (item == null || SelectedPlaylist == null) return;
        var idx = SelectedItems.IndexOf(item);
        if (idx >= 0 && idx < SelectedItems.Count - 1)
            _playlistService.MoveTrack(SelectedPlaylist.Id, idx, idx + 1);
    }
}
