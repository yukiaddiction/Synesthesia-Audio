namespace Synesthesia_Audio.Models;

public sealed class UserPlaylist
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public List<PlaylistTrackItem> Items { get; set; } = new();

    public string SummaryText => Items.Count == 1 ? "1 scene" : $"{Items.Count} scenes";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool ContainsNsfw => Items.Any(i => i.IsNsfw);
}

public sealed class PlaylistTrackItem
{
    public string WorkFolderPath { get; set; } = string.Empty;
    public string WorkTitle { get; set; } = string.Empty;
    public string TrackFilePath { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string TranslatedTitle { get; set; } = string.Empty;
    public string VoiceActors { get; set; } = string.Empty;
    public string CoverImagePath { get; set; } = string.Empty;
    public bool IsNsfw { get; set; }

    public string DisplayTitle => !string.IsNullOrWhiteSpace(TranslatedTitle) ? TranslatedTitle : Title;
}
