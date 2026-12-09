namespace Synesthesia_Audio.Core;

public enum SubtitleFormat
{
    Unknown = 0,
    Lrc = 1,
    Vtt = 2,
    Srt = 3,
    PlainText = 4
}

public enum SubtitleLanguage
{
    Unknown = 0,
    Japanese = 1,
    English = 2,
    Bilingual = 3
}

public enum SubtitleDisplayMode
{
    Dual = 0,
    EnglishOnly = 1,
    JapaneseOnly = 2
}

public sealed record SubtitleCue(TimeSpan Start, TimeSpan? End, string Text);

public sealed record BilingualSubtitleCue(
    TimeSpan Start,
    TimeSpan? End,
    string JapaneseText,
    string EnglishText)
{
    public bool HasJapanese => !string.IsNullOrWhiteSpace(JapaneseText);
    public bool HasEnglish => !string.IsNullOrWhiteSpace(EnglishText);

    public string GetPrimary(SubtitleDisplayMode mode) => mode switch
    {
        SubtitleDisplayMode.EnglishOnly => HasEnglish ? EnglishText : JapaneseText,
        SubtitleDisplayMode.JapaneseOnly => HasJapanese ? JapaneseText : EnglishText,
        _ => HasJapanese ? JapaneseText : EnglishText
    };

    public string GetSecondary(SubtitleDisplayMode mode) => mode switch
    {
        SubtitleDisplayMode.Dual when HasJapanese && HasEnglish => EnglishText,
        _ => string.Empty
    };
}

public sealed record SubtitleTrackCandidate(
    string FilePath,
    string RelativePath,
    SubtitleFormat Format,
    SubtitleLanguage Language,
    bool IsExactStemMatch);
