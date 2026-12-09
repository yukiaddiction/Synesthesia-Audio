using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class DiscreetPolicyTests
{
    [Fact]
    public void Disabled_discreet_mode_never_redacts()
    {
        Assert.False(DiscreetPolicy.ShouldRedact(false, DiscreetScopes.NsfwOnly, isNsfw: true));
        Assert.False(DiscreetPolicy.ShouldRedact(false, DiscreetScopes.AllWorks, isNsfw: true));
        Assert.False(DiscreetPolicy.ShouldRedact(false, DiscreetScopes.AllWorks, isNsfw: false));
    }

    [Fact]
    public void Nsfw_only_scope_redacts_only_nsfw_tracks()
    {
        Assert.True(DiscreetPolicy.ShouldRedact(true, DiscreetScopes.NsfwOnly, isNsfw: true));
        Assert.False(DiscreetPolicy.ShouldRedact(true, DiscreetScopes.NsfwOnly, isNsfw: false));
    }

    [Fact]
    public void All_works_scope_redacts_both_sfw_and_nsfw()
    {
        Assert.True(DiscreetPolicy.ShouldRedact(true, DiscreetScopes.AllWorks, isNsfw: true));
        Assert.True(DiscreetPolicy.ShouldRedact(true, DiscreetScopes.AllWorks, isNsfw: false));
    }

    [Theory]
    [InlineData(null, DiscreetScopes.NsfwOnly)]
    [InlineData("", DiscreetScopes.NsfwOnly)]
    [InlineData("unknown", DiscreetScopes.NsfwOnly)]
    [InlineData("allworks", DiscreetScopes.AllWorks)]
    public void Scope_normalization_defaults_safely(string? raw, string expected)
    {
        Assert.Equal(expected, DiscreetScopes.Normalize(raw));
    }

    [Fact]
    public void Apply_replaces_title_artist_and_clears_cover_when_redacted()
    {
        var result = DiscreetPolicy.Apply(
            title: "Sensitive Track",
            artist: "Voice Actor",
            coverPath: @"C:\covers\r18.jpg",
            isDiscreetEnabled: true,
            scope: DiscreetScopes.NsfwOnly,
            isNsfw: true);

        Assert.True(result.IsRedacted);
        Assert.Equal(DiscreetPolicy.RedactedTitle, result.Title);
        Assert.Equal(DiscreetPolicy.RedactedArtist, result.Artist);
        Assert.Null(result.CoverPath);
    }

    [Fact]
    public void Apply_preserves_metadata_when_not_redacted()
    {
        var result = DiscreetPolicy.Apply(
            title: "Peaceful Rain",
            artist: "Yuki",
            coverPath: @"C:\covers\sfw.jpg",
            isDiscreetEnabled: true,
            scope: DiscreetScopes.NsfwOnly,
            isNsfw: false);

        Assert.False(result.IsRedacted);
        Assert.Equal("Peaceful Rain", result.Title);
        Assert.Equal("Yuki", result.Artist);
        Assert.Equal(@"C:\covers\sfw.jpg", result.CoverPath);
    }

    [Fact]
    public void Cover_masking_requires_both_discreet_mode_and_mask_flag()
    {
        Assert.False(DiscreetPolicy.ShouldMaskCover(false, true, DiscreetScopes.AllWorks, true));
        Assert.False(DiscreetPolicy.ShouldMaskCover(true, false, DiscreetScopes.AllWorks, true));
        Assert.True(DiscreetPolicy.ShouldMaskCover(true, true, DiscreetScopes.NsfwOnly, true));
        Assert.False(DiscreetPolicy.ShouldMaskCover(true, true, DiscreetScopes.NsfwOnly, false));
        Assert.True(DiscreetPolicy.ShouldMaskCover(true, true, DiscreetScopes.AllWorks, false));
    }
}
