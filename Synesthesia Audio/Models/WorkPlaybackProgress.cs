namespace Synesthesia_Audio.Models;

public enum WorkPlayStatus
{
    Unplayed = 0,
    InProgress = 1,
    Completed = 2
}

public sealed class WorkPlaybackProgress
{
    public string WorkFolderPath { get; set; } = string.Empty;
    public string LastTrackFilePath { get; set; } = string.Empty;
    public string LastTrackTitle { get; set; } = string.Empty;
    public double PositionSeconds { get; set; }
    public double DurationSeconds { get; set; }
    public DateTime LastPlayedUtc { get; set; }
    public WorkPlayStatus Status { get; set; } = WorkPlayStatus.Unplayed;
    public HashSet<string> CompletedTrackPaths { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public double ProgressRatio => DurationSeconds > 1 ? Math.Clamp(PositionSeconds / DurationSeconds, 0, 1) : 0;

    public bool HasResumePoint =>
        !string.IsNullOrEmpty(LastTrackFilePath) &&
        Status != WorkPlayStatus.Completed &&
        PositionSeconds >= 3;
}

/// <summary>
/// Presentation wrapper for the "Continue Listening" horizontal strip on the library shelf.
/// Implements INotifyPropertyChanged so periodic playback ticks update items in-place without rebuilding views.
/// </summary>
public sealed class ContinueListeningItem : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private WorkMetadata _work = null!;
    private WorkPlaybackProgress _progress = null!;

    public WorkMetadata Work
    {
        get => _work;
        init => _work = value;
    }

    public WorkPlaybackProgress Progress
    {
        get => _progress;
        init => _progress = value;
    }

    public string CoverImagePath => _work.CoverImagePath;
    public bool IsNsfw => _work.IsNsfw;
    public string Title => !string.IsNullOrWhiteSpace(_work.TranslatedTitle) ? _work.TranslatedTitle : _work.Title;
    public double ProgressRatio => _progress.ProgressRatio;

    public string SubtitleText
    {
        get
        {
            var pos = TimeSpan.FromSeconds(Math.Max(0, _progress.PositionSeconds));
            var timeText = pos.TotalHours >= 1
                ? $"{(int)pos.TotalHours}:{pos.Minutes:D2}:{pos.Seconds:D2}"
                : pos.ToString(@"mm\:ss");
            return string.IsNullOrWhiteSpace(_progress.LastTrackTitle)
                ? $"Resume at {timeText}"
                : $"{_progress.LastTrackTitle} \u00B7 {timeText}";
        }
    }

    public void Update(WorkMetadata work, WorkPlaybackProgress progress)
    {
        var workChanged = !ReferenceEquals(_work, work);
        _work = work;
        _progress = progress;

        if (workChanged)
        {
            OnPropertyChanged(nameof(Work));
            OnPropertyChanged(nameof(CoverImagePath));
            OnPropertyChanged(nameof(IsNsfw));
            OnPropertyChanged(nameof(Title));
        }

        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ProgressRatio));
        OnPropertyChanged(nameof(SubtitleText));
    }
}
