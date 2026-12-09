using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class VariantClassifierTests
{
    [Fact]
    public void Detects_format_and_edition_axes_and_defaults_to_lossless_with_se()
    {
        var sections = new[]
        {
            "MP3/SEあり",
            "MP3/SEなし",
            "WAV/SEあり",
            "WAV/SEなし",
            "特典おまけ"
        };

        var plan = VariantClassifier.Build(sections);

        Assert.True(plan.HasMultipleVariants);
        Assert.True(plan.HasFormatVariants);
        Assert.True(plan.HasEditionVariants);
        Assert.Equal(new[] { "WAV", "MP3" }, plan.Formats);
        Assert.Equal(new[] { "With SE", "No SE" }, plan.Editions);
        Assert.Equal("WAV", plan.DefaultFormat);
        Assert.Equal("With SE", plan.DefaultEdition);

        // Shared bonus folder without format/edition tags remains visible alongside the active variant.
        var active = plan.SelectSections("WAV", "With SE", showAll: false);
        Assert.Equal(new[] { "WAV/SEあり", "特典おまけ" }, active);

        var voiceOnlyMp3 = plan.SelectSections("MP3", "No SE", showAll: false);
        Assert.Equal(new[] { "MP3/SEなし", "特典おまけ" }, voiceOnlyMp3);

        var all = plan.SelectSections("WAV", "With SE", showAll: true);
        Assert.Equal(sections.Length, all.Count);
    }

    [Fact]
    public void Single_variant_album_reports_no_multiple_variants()
    {
        var plan = VariantClassifier.Build(new[] { "Main folder", "CD1", "CD2" });

        Assert.False(plan.HasMultipleVariants);
        Assert.Empty(plan.Formats);
        Assert.Empty(plan.Editions);
    }

    [Fact]
    public void No_se_is_not_misclassified_as_with_se()
    {
        var noSe = VariantClassifier.Classify("Voice Only (No SFX)");
        var withSe = VariantClassifier.Classify("With SFX");
        var jpNoSe = VariantClassifier.Classify("効果音なし");

        Assert.Equal("No SE", noSe.Edition);
        Assert.Equal("With SE", withSe.Edition);
        Assert.Equal("No SE", jpNoSe.Edition);
    }
}
