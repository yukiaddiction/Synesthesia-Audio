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
/// </summary>
public sealed class ContinueListeningItem
{
    public WorkMetadata Work { get; init; } = null!;
    public WorkPlaybackProgress Progress { get; init; } = null!;
    public string CoverImagePath => Work.CoverImagePath;
    public bool IsNsfw => Work.IsNsfw;
    public string Title => !string.IsNullOrWhiteSpace(Work.TranslatedTitle) ? Work.TranslatedTitle : Work.Title;
    public double ProgressRatio => Progress.ProgressRatio;

    public string SubtitleText
    {
        get
        {
            var pos = TimeSpan.FromSeconds(Math.Max(0, Progress.PositionSeconds));
            var timeText = pos.TotalHours >= 1
                ? $"{(int)pos.TotalHours}:{pos.Minutes:D2}:{pos.Seconds:D2}"
                : pos.ToString(@"mm\:ss");
            return string.IsNullOrWhiteSpace(Progress.LastTrackTitle)
                ? $"Resume at {timeText}"
                : $"{Progress.LastTrackTitle} \u00B7 {timeText}";
        }
    }
}
