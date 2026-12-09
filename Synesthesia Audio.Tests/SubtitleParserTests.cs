using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class SubtitleParserTests
{
    [Fact]
    public void Parses_lrc_multi_timestamps_and_offset_tag()
    {
        const string lrc = """
        [ti:Scene 01]
        [offset:500]
        [00:01.00][00:10.50]おかえりなさい
        [00:05.25]ゆっくり休んでね
        """;

        var cues = SubtitleParser.Parse(lrc, SubtitleFormat.Lrc);

        Assert.Equal(3, cues.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(1500), cues[0].Start);
        Assert.Equal("おかえりなさい", cues[0].Text);
        Assert.Equal(TimeSpan.FromMilliseconds(5750), cues[1].Start);
        Assert.Equal(TimeSpan.FromMilliseconds(11000), cues[2].Start);
    }

    [Fact]
    public void Parses_vtt_and_strips_inline_tags()
    {
        const string vtt = """
        WEBVTT

        00:00:02.000 --> 00:00:05.500
        <v Yuki><i>雨の音が聞こえる？</i></v>

        00:06.000 --> 00:09.250
        Can you hear the rain?
        """;

        var cues = SubtitleParser.Parse(vtt, SubtitleFormat.Vtt);

        Assert.Equal(2, cues.Count);
        Assert.Equal(TimeSpan.FromSeconds(2), cues[0].Start);
        Assert.Equal(TimeSpan.FromMilliseconds(5500), cues[0].End);
        Assert.Equal("雨の音が聞こえる？", cues[0].Text);
        Assert.Equal("Can you hear the rain?", cues[1].Text);
    }

    [Fact]
    public void Splits_single_file_bilingual_srt_and_duplicate_timestamp_lrc()
    {
        const string bilingualSrt = """
        1
        00:00:10,000 --> 00:00:14,000
        今日も頑張ったね。
        You worked hard today.
        """;

        var srtBilingual = SubtitleParser.ToBilingualCues(SubtitleParser.Parse(bilingualSrt, SubtitleFormat.Srt));
        Assert.Single(srtBilingual);
        Assert.Equal("今日も頑張ったね。", srtBilingual[0].JapaneseText);
        Assert.Equal("You worked hard today.", srtBilingual[0].EnglishText);
        Assert.Equal(SubtitleLanguage.Bilingual, SubtitleParser.DetectContentLanguage(srtBilingual));

        Assert.Equal("今日も頑張ったね。", srtBilingual[0].GetPrimary(SubtitleDisplayMode.Dual));
        Assert.Equal("You worked hard today.", srtBilingual[0].GetSecondary(SubtitleDisplayMode.Dual));
        Assert.Equal("You worked hard today.", srtBilingual[0].GetPrimary(SubtitleDisplayMode.EnglishOnly));
        Assert.Equal(string.Empty, srtBilingual[0].GetSecondary(SubtitleDisplayMode.EnglishOnly));
        Assert.Equal("今日も頑張ったね。", srtBilingual[0].GetPrimary(SubtitleDisplayMode.JapaneseOnly));

        const string bilingualLrc = """
        [00:12.00]おやすみ
        [00:12.00]Good night
        """;

        var lrcBilingual = SubtitleParser.ToBilingualCues(SubtitleParser.Parse(bilingualLrc, SubtitleFormat.Lrc));
        Assert.Single(lrcBilingual);
        Assert.Equal("おやすみ", lrcBilingual[0].JapaneseText);
        Assert.Equal("Good night", lrcBilingual[0].EnglishText);
    }

    [Fact]
    public void FindActiveCueIndex_uses_binary_search_and_respects_end_time()
    {
        var cues = new List<BilingualSubtitleCue>
        {
            new(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8), "A", "A"),
            new(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15), "B", "B"),
            new(TimeSpan.FromSeconds(20), null, "C", "C")
        };

        Assert.Equal(-1, SubtitleParser.FindActiveCueIndex(cues, TimeSpan.FromSeconds(2)));
        Assert.Equal(0, SubtitleParser.FindActiveCueIndex(cues, TimeSpan.FromSeconds(6)));
        Assert.Equal(-1, SubtitleParser.FindActiveCueIndex(cues, TimeSpan.FromSeconds(9)));
        Assert.Equal(1, SubtitleParser.FindActiveCueIndex(cues, TimeSpan.FromSeconds(12)));
        Assert.Equal(2, SubtitleParser.FindActiveCueIndex(cues, TimeSpan.FromSeconds(45)));
    }
}
