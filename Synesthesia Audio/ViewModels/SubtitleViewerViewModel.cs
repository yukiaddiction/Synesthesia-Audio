using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;

namespace Synesthesia_Audio.ViewModels;

public sealed partial class SubtitleCueRow : ObservableObject
{
    public SubtitleCueRow(int index, BilingualSubtitleCue cue, SubtitleDisplayMode mode)
    {
        Index = index;
        Cue = cue;
        TimestampText = cue.Start.TotalHours >= 1
            ? $"{(int)cue.Start.TotalHours}:{cue.Start.Minutes:D2}:{cue.Start.Seconds:D2}"
            : cue.Start.ToString(@"mm\:ss");
        PrimaryText = cue.GetPrimary(mode);
        SecondaryText = cue.GetSecondary(mode);
    }

    public int Index { get; }
    public BilingualSubtitleCue Cue { get; }
    public string TimestampText { get; }
    public string PrimaryText { get; }
    public string SecondaryText { get; }
    public bool HasSecondary => !string.IsNullOrWhiteSpace(SecondaryText);

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class SubtitleViewerViewModel : BaseViewModel
{
    public SubtitleService Subtitles { get; }
    public AudioService AudioService { get; }
    private readonly IDialogService _dialog;

    private int _highlightedIndex = -1;

    public ObservableCollection<SubtitleCueRow> CueRows { get; } = new();

    public event EventHandler<SubtitleCueRow>? ScrollToCueRequested;

    [ObservableProperty]
    private double _primaryFontSize = 16;

    public double SecondaryFontSize => Math.Max(12, PrimaryFontSize - 2);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoScrollButtonText))]
    private bool _autoScrollEnabled = true;

    public string AutoScrollButtonText => AutoScrollEnabled ? "Auto-scroll: ON" : "Auto-scroll: OFF";

    public bool HasMultipleTrackOptions => Subtitles.AvailableTracks.Count > 1;
    public bool ShowEmptyState => !Subtitles.IsLoading && !Subtitles.HasTimedSubtitles && !Subtitles.HasPlainScript;

    public string PageTitle =>
        !string.IsNullOrWhiteSpace(AudioService.CurrentTrack?.TranslatedTitle)
            ? AudioService.CurrentTrack.TranslatedTitle
            : (AudioService.CurrentTrack?.Title ?? "Subtitles & Script");

    public SubtitleViewerViewModel(SubtitleService subtitles, AudioService audioService, IDialogService dialog)
    {
        Subtitles = subtitles;
        AudioService = audioService;
        _dialog = dialog;
        Title = "Subtitles & Script";
    }

    public void Attach()
    {
        Subtitles.CuesReloaded -= OnCuesReloaded;
        Subtitles.CuesReloaded += OnCuesReloaded;
        Subtitles.ActiveCueChanged -= OnActiveCueChanged;
        Subtitles.ActiveCueChanged += OnActiveCueChanged;
        Subtitles.PropertyChanged -= OnSubtitlesPropertyChanged;
        Subtitles.PropertyChanged += OnSubtitlesPropertyChanged;
        AudioService.PropertyChanged -= OnAudioPropertyChanged;
        AudioService.PropertyChanged += OnAudioPropertyChanged;

        RebuildCueRows();
    }

    public void Detach()
    {
        Subtitles.CuesReloaded -= OnCuesReloaded;
        Subtitles.ActiveCueChanged -= OnActiveCueChanged;
        Subtitles.PropertyChanged -= OnSubtitlesPropertyChanged;
        AudioService.PropertyChanged -= OnAudioPropertyChanged;
    }

    private void OnCuesReloaded(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(RebuildCueRows);

    private void OnActiveCueChanged(object? sender, int index) =>
        MainThread.BeginInvokeOnMainThread(() => ApplyActiveIndex(index));

    private void OnSubtitlesPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SubtitleService.IsLoading) or nameof(SubtitleService.HasTimedSubtitles) or nameof(SubtitleService.HasPlainScript))
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(HasMultipleTrackOptions));
            });
        }
    }

    private void OnAudioPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioService.CurrentTrack))
            MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(PageTitle)));
    }

    private void RebuildCueRows()
    {
        CueRows.Clear();
        _highlightedIndex = -1;

        var mode = Subtitles.DisplayMode;
        for (var i = 0; i < Subtitles.Cues.Count; i++)
            CueRows.Add(new SubtitleCueRow(i, Subtitles.Cues[i], mode));

        OnPropertyChanged(nameof(HasMultipleTrackOptions));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(PageTitle));

        ApplyActiveIndex(Subtitles.ActiveCueIndex);
    }

    private void ApplyActiveIndex(int newIndex)
    {
        if (_highlightedIndex >= 0 && _highlightedIndex < CueRows.Count)
            CueRows[_highlightedIndex].IsActive = false;

        _highlightedIndex = newIndex;

        if (newIndex >= 0 && newIndex < CueRows.Count)
        {
            var row = CueRows[newIndex];
            row.IsActive = true;
            if (AutoScrollEnabled)
                ScrollToCueRequested?.Invoke(this, row);
        }
    }

    [RelayCommand]
    private void SetDualMode() => Subtitles.SetDisplayMode(SubtitleDisplayMode.Dual);

    [RelayCommand]
    private void SetEnglishMode() => Subtitles.SetDisplayMode(SubtitleDisplayMode.EnglishOnly);

    [RelayCommand]
    private void SetJapaneseMode() => Subtitles.SetDisplayMode(SubtitleDisplayMode.JapaneseOnly);

    [RelayCommand]
    private void DecreaseOffset() => Subtitles.AdjustTimingOffset(-0.5);

    [RelayCommand]
    private void ResetOffset() => Subtitles.ResetTimingOffset();

    [RelayCommand]
    private void IncreaseOffset() => Subtitles.AdjustTimingOffset(0.5);

    [RelayCommand]
    private void IncreaseFontSize()
    {
        PrimaryFontSize = Math.Min(26, PrimaryFontSize + 2);
        OnPropertyChanged(nameof(SecondaryFontSize));
    }

    [RelayCommand]
    private void DecreaseFontSize()
    {
        PrimaryFontSize = Math.Max(12, PrimaryFontSize - 2);
        OnPropertyChanged(nameof(SecondaryFontSize));
    }

    [RelayCommand]
    private void ToggleAutoScroll() => AutoScrollEnabled = !AutoScrollEnabled;

    [RelayCommand]
    private void SeekToCue(SubtitleCueRow? row)
    {
        if (row == null) return;
        var target = row.Cue.Start - TimeSpan.FromSeconds(Subtitles.TimingOffsetSeconds);
        if (target < TimeSpan.Zero) target = TimeSpan.Zero;
        AudioService.SeekTo(target);
    }

    [RelayCommand]
    private async Task ChooseTrackAsync()
    {
        var tracks = Subtitles.AvailableTracks;
        if (tracks.Count == 0) return;

        var options = tracks.Select(t =>
        {
            var langTag = t.Language == SubtitleLanguage.Unknown ? string.Empty : $" [{t.Language}]";
            return $"{t.RelativePath}{langTag}";
        }).ToArray();

        var choice = await _dialog.ChooseAsync("Select Subtitle / Script File", "Cancel", options);
        if (string.IsNullOrEmpty(choice) || choice == "Cancel") return;

        var idx = Array.IndexOf(options, choice);
        if (idx >= 0 && idx < tracks.Count)
            await Subtitles.SelectCandidateAsync(tracks[idx]);
    }

    [RelayCommand]
    private async Task TranslateCuesAsync()
    {
        var (success, error) = await Subtitles.TranslateCuesAsync();
        if (!success && !string.IsNullOrEmpty(error))
            await _dialog.AlertAsync("Translation", error, "OK");
    }
}
