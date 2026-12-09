using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class ExtrasClassifierTests
{
    [Theory]
    [InlineData("cover.jpg", ExtraFileKind.Image)]
    [InlineData("bonus/wallpaper.PNG", ExtraFileKind.Image)]
    [InlineData("art/page01.webp", ExtraFileKind.Image)]
    [InlineData("台本.txt", ExtraFileKind.Text)]
    [InlineData("README.md", ExtraFileKind.Text)]
    [InlineData("01_scene.lrc", ExtraFileKind.Text)]
    [InlineData("01_scene.vtt", ExtraFileKind.Text)]
    [InlineData("01_scene.srt", ExtraFileKind.Text)]
    [InlineData("booklet.pdf", ExtraFileKind.Pdf)]
    [InlineData("01_track.wav", ExtraFileKind.None)]
    [InlineData("01_track.mp3", ExtraFileKind.None)]
    [InlineData("synesthesia.json", ExtraFileKind.None)]
    [InlineData("metadata.json", ExtraFileKind.None)]
    [InlineData(".DS_Store", ExtraFileKind.None)]
    public void Classifies_bundled_extra_file_kinds(string path, ExtraFileKind expected)
    {
        Assert.Equal(expected, ExtrasClassifier.Classify(path));
    }

    [Fact]
    public void Relative_display_name_strips_work_folder_prefix()
    {
        Assert.Equal("Bonus/art_01.png", ExtrasClassifier.GetRelativeDisplayName(@"D:\Lib\RJ123456\Bonus\art_01.png", @"D:\Lib\RJ123456"));
        Assert.Equal("script.txt", ExtrasClassifier.GetRelativeDisplayName("/cloud/work/script.txt", "/cloud/work/"));
    }

    [Fact]
    public void Display_order_uses_natural_numeric_sorting()
    {
        var items = new[] { "page10.png", "page2.png", "page1.png" };
        Array.Sort(items, ExtrasClassifier.CompareDisplayOrder);
        Assert.Equal(new[] { "page1.png", "page2.png", "page10.png" }, items);
    }
}
