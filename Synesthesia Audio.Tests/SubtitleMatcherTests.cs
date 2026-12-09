using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class SubtitleMatcherTests
{
    [Theory]
    [InlineData("01_intro.ja.lrc", "01_intro")]
    [InlineData("01_intro.en.vtt", "01_intro")]
    [InlineData("01_intro.mp3.vtt", "01_intro")]
    [InlineData("01_intro.mp3.en.srt", "01_intro")]
    [InlineData("01_intro [EN].lrc", "01_intro")]
    [InlineData("01_intro_jp.srt", "01_intro")]
    public void NormalizeBaseStem_strips_language_tags_and_embedded_audio_extensions(string file, string expected)
    {
        Assert.Equal(expected, SubtitleMatcher.NormalizeBaseStem(file));
    }

    [Fact]
    public void Matches_both_jp_and_en_subtitles_across_subfolders()
    {
        var available = new[]
        {
            (@"/work/Subtitles/JP/01_rain.lrc", "Subtitles/JP/01_rain.lrc"),
            (@"/work/Subtitles/EN/01_rain.lrc", "Subtitles/EN/01_rain.lrc"),
            (@"/work/Subtitles/EN/02_sleep.lrc", "Subtitles/EN/02_sleep.lrc"),
            (@"/work/script.txt", "script.txt")
        };

        var matches = SubtitleMatcher.MatchForTrack(@"/work/WAV/01_rain.wav", available);

        Assert.Equal(3, matches.Count);
        Assert.Contains(matches, m => m.IsExactStemMatch && m.Language == SubtitleLanguage.Japanese);
        Assert.Contains(matches, m => m.IsExactStemMatch && m.Language == SubtitleLanguage.English);
        Assert.Contains(matches, m => !m.IsExactStemMatch && m.Format == SubtitleFormat.PlainText);
        Assert.DoesNotContain(matches, m => m.RelativePath.Contains("02_sleep"));
    }

    [Fact]
    public void MergeTracks_aligns_independent_jp_and_en_cues_with_tolerance_and_keeps_unmatched()
    {
        var jp = new[]
        {
            new SubtitleCue(TimeSpan.FromSeconds(10.0), TimeSpan.FromSeconds(14.0), "こんばんは"),
            new SubtitleCue(TimeSpan.FromSeconds(20.0), TimeSpan.FromSeconds(24.0), "耳かきしようね")
        };

        var en = new[]
        {
            new SubtitleCue(TimeSpan.FromSeconds(10.6), TimeSpan.FromSeconds(14.2), "Good evening"),
            new SubtitleCue(TimeSpan.FromSeconds(30.0), TimeSpan.FromSeconds(33.0), "Sweet dreams")
        };

        var merged = SubtitleMatcher.MergeTracks(jp, en, toleranceSeconds: 1.5);

        Assert.Equal(3, merged.Count);
        Assert.Equal("こんばんは", merged[0].JapaneseText);
        Assert.Equal("Good evening", merged[0].EnglishText);

        Assert.Equal("耳かきしようね", merged[1].JapaneseText);
        Assert.Equal(string.Empty, merged[1].EnglishText);

        Assert.Equal(string.Empty, merged[2].JapaneseText);
        Assert.Equal("Sweet dreams", merged[2].EnglishText);
    }
}
