using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;

namespace Synesthesia_Audio.Views.Components;

public enum AlbumRowKind
{
    SectionHeader,
    Track,
    ExtrasSectionHeader,
    ExtraFile
}

/// <summary>
/// A folder header, audio scene, or additional-material row in the album's flat list. Flat rather than a grouped
/// CollectionView, which dropped folders on Android; a template selector picks per row so the list still virtualises.
/// </summary>
public sealed class AlbumRow
{
    private AlbumRow() { }

    public AlbumRowKind Kind { get; private init; }

    public bool IsHeader => Kind == AlbumRowKind.SectionHeader;

    public string Title { get; private init; } = string.Empty;

    public string TranslatedTitle { get; private init; } = string.Empty;

    public bool HasTranslation => !string.IsNullOrEmpty(TranslatedTitle);

    public Track? Track { get; private init; }

    public SubAlbum? SubAlbum { get; private init; }

    public ExtraFileItem? ExtraItem { get; private init; }

    public bool IsExpanded { get; private init; }

    public string Arrow => IsExpanded ? "\u25BE" : "\u25B8";

    /// <summary>Scene number inside its folder, printed on the row's chapter badge.</summary>
    public string SceneNumber { get; private init; } = string.Empty;

    /// <summary>Shown so a collapsed folder still says what it contains.</summary>
    public string TrackCount { get; private init; } = string.Empty;

    public string BadgeText { get; private init; } = string.Empty;

    public string DetailText { get; private init; } = string.Empty;

    public bool HasDetailText => !string.IsNullOrEmpty(DetailText);

    public static AlbumRow ForHeader(SubAlbum subAlbum)
    {
        var count = subAlbum.Tracks.Count;
        return new AlbumRow
        {
            Kind = AlbumRowKind.SectionHeader,
            SubAlbum = subAlbum,
            Title = subAlbum.Title,
            IsExpanded = subAlbum.IsExpanded,
            TrackCount = count == 1 ? "1 scene" : $"{count} scenes"
        };
    }

    public static AlbumRow ForTrack(Track track, int sceneNumber) => new()
    {
        Kind = AlbumRowKind.Track,
        Track = track,
        Title = track.Title,
        TranslatedTitle = track.TranslatedTitle,
        SceneNumber = sceneNumber.ToString("00")
    };

    public static AlbumRow ForExtrasHeader(int count, bool isExpanded) => new()
    {
        Kind = AlbumRowKind.ExtrasSectionHeader,
        Title = "ADDITIONAL MATERIALS",
        IsExpanded = isExpanded,
        TrackCount = count == 1 ? "1 item" : $"{count} items"
    };

    public static AlbumRow ForExtraItem(ExtraFileItem item)
    {
        var dir = WorkGrouper.GetRemoteDirectory(item.RelativePath);
        return new AlbumRow
        {
            Kind = AlbumRowKind.ExtraFile,
            ExtraItem = item,
            Title = item.FileName,
            DetailText = dir,
            BadgeText = item.BadgeText
        };
    }
}
