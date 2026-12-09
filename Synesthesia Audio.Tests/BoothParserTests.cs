using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class BoothParserTests
{
    [Theory]
    [InlineData("https://booth.pm/en/items/5432109", "5432109")]
    [InlineData("https://booth.pm/ja/items/5432109", "5432109")]
    [InlineData("https://mycircle.booth.pm/items/5432109", "5432109")]
    [InlineData("booth_5432109 Summer Voice Pack", "5432109")]
    [InlineData("[BOOTH 5432109] Rainy Day", "5432109")]
    [InlineData("BOOTH-5432109", "5432109")]
    [InlineData("RJ01234567", null)]
    [InlineData("Random Voice Pack 2025", null)]
    public void ExtractItemId_recognizes_booth_urls_and_folder_names(string input, string? expected)
    {
        Assert.Equal(expected, BoothParser.ExtractItemId(input));
    }

    [Fact]
    public void ParseItemJson_extracts_title_shop_tags_rating_and_cover()
    {
        const string json = """
        {
          "name": "Winter Whispers Voice Pack",
          "url": "https://shop.booth.pm/items/5432109",
          "is_adult": false,
          "shop": { "name": "Starlight Studio" },
          "tags": [
            { "name": "ASMR" },
            { "name": "VTuber" }
          ],
          "images": [
            { "original": "https://booth.pximg.net/abc/item_original.png", "resized": "https://booth.pximg.net/abc/item_resized.png" }
          ]
        }
        """;

        var parsed = BoothParser.ParseItemJson(json, "5432109");

        Assert.True(parsed.TitleFound);
        Assert.Equal("Winter Whispers Voice Pack", parsed.Title);
        Assert.Equal("Starlight Studio", parsed.ShopName);
        Assert.Equal("ASMR, VTuber", parsed.Genre);
        Assert.Equal(AgeRatings.Sfw, parsed.AgeRating);
        Assert.Equal("https://booth.pximg.net/abc/item_original.png", parsed.CoverUrl);
        Assert.Equal("https://shop.booth.pm/items/5432109", parsed.SourceUrl);
    }

    [Fact]
    public void ParseItemJson_maps_adult_flag_and_handles_invalid_json()
    {
        var adult = BoothParser.ParseItemJson("""{"name":"Adult Work","is_adult":true}""", "999999");
        Assert.Equal(AgeRatings.Nsfw, adult.AgeRating);

        var invalid = BoothParser.ParseItemJson("not-json", "999999");
        Assert.False(invalid.TitleFound);
        Assert.Equal(AgeRatings.Unknown, invalid.AgeRating);
    }
}
