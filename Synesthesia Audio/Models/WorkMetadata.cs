using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Synesthesia_Audio.Models;

public class WorkMetadata
{
    public string ProductId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string TranslatedTitle { get; set; } = string.Empty;
    public string Circle { get; set; } = string.Empty;
    public string VA { get; set; } = string.Empty;
    public string CoverImagePath { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string AgeRating { get; set; } = Synesthesia_Audio.Core.AgeRatings.Sfw;
    public string SourceType { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string Series { get; set; } = string.Empty;
    public string ReleaseDate { get; set; } = string.Empty;

    [JsonIgnore]
    public string EffectiveSourceType => Synesthesia_Audio.Core.WorkSources.Infer(SourceType, ProductId);

    [JsonIgnore]
    public string SourceDisplayName => Synesthesia_Audio.Core.WorkSources.DisplayName(EffectiveSourceType);

    [JsonIgnore]
    public bool IsDlsiteWork => string.Equals(EffectiveSourceType, Synesthesia_Audio.Core.WorkSources.DLsite, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ProductId);

    [JsonIgnore]
    public bool IsBoothWork => string.Equals(EffectiveSourceType, Synesthesia_Audio.Core.WorkSources.Booth, StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool HasProductBadge => !string.IsNullOrEmpty(ProductId) || EffectiveSourceType != Synesthesia_Audio.Core.WorkSources.Local;

    [JsonIgnore]
    public string ProductBadgeText => !string.IsNullOrEmpty(ProductId) ? ProductId : SourceDisplayName;

    // Goes through AgeRatings because older cache files can hold a null AgeRating.
    public bool IsNsfw => Synesthesia_Audio.Core.AgeRatings.IsNsfw(AgeRating);
    public bool IsSfw => Synesthesia_Audio.Core.AgeRatings.IsSfw(AgeRating);

    public bool IsAgeRatingUnknown => Synesthesia_Audio.Core.AgeRatings.IsUnknown(AgeRating);
    public string FolderPath { get; set; } = string.Empty;
    public ObservableCollection<SubAlbum> SubAlbums { get; set; } = new();

    /// <summary>Set when the last fetch failed, so the next scan retries instead of keeping a folder-name-only work forever.</summary>
    public bool NeedsMetadataRefresh { get; set; }

    /// <summary>Persisted so a lost cover can be re-downloaded without scraping the page again.</summary>
    public string CoverUrl { get; set; } = string.Empty;

    /// <summary>
    /// The folder's cloud ETag at the last scan; if unchanged, the next scan reuses <see cref="SourceFiles"/> instead of listing again.
    /// </summary>
    public string SourceETag { get; set; } = string.Empty;

    /// <summary>
    /// Every audio file at the last scan, including other-format duplicates, which the deduplicated tracks can't stand in for.
    /// </summary>
    public List<string> SourceFiles { get; set; } = new();

    /// <summary>
    /// Scan-indexed bundled additional materials (images, scripts/subtitles, PDFs) belonging to this work.
    /// </summary>
    public List<string> ExtraFiles { get; set; } = new();

    /// <summary>
    /// True once a scan has indexed extras for this work; false on legacy caches so <c>ExtrasService</c> falls back to live discovery.
    /// </summary>
    public bool ExtrasScanned { get; set; }

    /// <summary>
    /// Every extra file beneath this folder at the last scan, replayed alongside <see cref="SourceFiles"/> during WebDAV ETag reuse.
    /// </summary>
    public List<string> SourceExtraFiles { get; set; } = new();

    [JsonIgnore]
    public int ExtrasCount => ExtraFiles?.Count ?? 0;

    [JsonIgnore]
    public bool HasExtras => ExtrasCount > 0;

    [JsonIgnore]
    public string ExtrasSummaryText => ExtrasCount switch
    {
        0 => string.Empty,
        1 => "1 item",
        _ => $"{ExtrasCount} items"
    };
}
