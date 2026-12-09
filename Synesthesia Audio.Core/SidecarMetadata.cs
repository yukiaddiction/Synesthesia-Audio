using System.Text.Json;
using System.Text.Json.Serialization;

namespace Synesthesia_Audio.Core;

/// <summary>
/// Portable sidecar metadata stored inside a work folder (<c>synesthesia.json</c>, with read-only fallback
/// <c>metadata.json</c>) so VTuber voice packs, Booth purchases and manual edits survive moving drives or rescans.
/// </summary>
public sealed class SidecarMetadata
{
    public const string PrimaryFileName = "synesthesia.json";
    public const string FallbackFileName = "metadata.json";
    public const long MaxSidecarBytes = 256 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string? Title { get; set; }
    public string? TranslatedTitle { get; set; }
    public string? Circle { get; set; }
    public string? VA { get; set; }
    public string? Genre { get; set; }
    public string? AgeRating { get; set; }
    public string? SourceType { get; set; }
    public string? ProductId { get; set; }
    public string? SourceUrl { get; set; }
    public string? Series { get; set; }
    public string? ReleaseDate { get; set; }
    public string? CoverFile { get; set; }

    public static SidecarMetadata? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var data = JsonSerializer.Deserialize<SidecarMetadata>(json, SerializerOptions);
            if (data == null) return null;

            // Normalize rating only when supplied so an omitted field doesn't clobber an existing rating.
            if (!string.IsNullOrWhiteSpace(data.AgeRating))
            {
                var r = data.AgeRating.Trim();
                data.AgeRating = r.Equals("NSFW", StringComparison.OrdinalIgnoreCase) ||
                                 r.Equals("R-18", StringComparison.OrdinalIgnoreCase) ||
                                 r.Equals("R18", StringComparison.OrdinalIgnoreCase) ||
                                 r.Equals("Adult", StringComparison.OrdinalIgnoreCase)
                    ? AgeRatings.Nsfw
                    : (r.Equals("SFW", StringComparison.OrdinalIgnoreCase) ||
                       r.Equals("AllAge", StringComparison.OrdinalIgnoreCase) ||
                       r.Equals("All Age", StringComparison.OrdinalIgnoreCase)
                        ? AgeRatings.Sfw
                        : AgeRatings.Unknown);
            }

            if (!string.IsNullOrWhiteSpace(data.SourceType))
                data.SourceType = WorkSources.Normalize(data.SourceType);

            return data;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string Serialize() => JsonSerializer.Serialize(this, SerializerOptions);
}
