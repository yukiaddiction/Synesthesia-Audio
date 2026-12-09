using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class SidecarMetadataTests
{
    [Fact]
    public void Round_trip_serializes_and_normalizes_sidecar_metadata()
    {
        var original = new SidecarMetadata
        {
            Title = "Birthday Voice 2025",
            TranslatedTitle = "Birthday Voice 2025 (EN)",
            Circle = "Hololive Production",
            VA = "Hoshimachi",
            Series = "Birthday 2025",
            ReleaseDate = "2025-03-22",
            Genre = "VTuber, Comfort",
            AgeRating = "All Age",
            SourceType = "VTuber Voice Pack",
            CoverFile = "cover.png"
        };

        var json = original.Serialize();
        var parsed = SidecarMetadata.TryParse(json);

        Assert.NotNull(parsed);
        Assert.Equal("Birthday Voice 2025", parsed!.Title);
        Assert.Equal("Hololive Production", parsed.Circle);
        Assert.Equal("Hoshimachi", parsed.VA);
        Assert.Equal("Birthday 2025", parsed.Series);
        Assert.Equal(AgeRatings.Sfw, parsed.AgeRating);
        Assert.Equal(WorkSources.VTuber, parsed.SourceType);
        Assert.Equal("cover.png", parsed.CoverFile);
    }

    [Theory]
    [InlineData("R-18", AgeRatings.Nsfw)]
    [InlineData("NSFW", AgeRatings.Nsfw)]
    [InlineData("Adult", AgeRatings.Nsfw)]
    [InlineData("SFW", AgeRatings.Sfw)]
    [InlineData("unknown-rating", AgeRatings.Unknown)]
    public void Age_rating_values_normalize_consistently(string raw, string expected)
    {
        var parsed = SidecarMetadata.TryParse($"{{\"title\":\"X\",\"ageRating\":\"{raw}\"}}");
        Assert.NotNull(parsed);
        Assert.Equal(expected, parsed!.AgeRating);
    }

    [Fact]
    public void Invalid_json_returns_null()
    {
        Assert.Null(SidecarMetadata.TryParse("{invalid"));
        Assert.Null(SidecarMetadata.TryParse(""));
    }
}
