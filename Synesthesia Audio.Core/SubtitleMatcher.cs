using System.Text.RegularExpressions;

namespace Synesthesia_Audio.Core;

/// <summary>
/// Matches audio tracks to local/cloud subtitle & script files across flat or subfolder layouts (including separate
/// JP/ and EN/ trees) and aligns independent Japanese & English subtitle tracks onto one bilingual timeline.
/// </summary>
public static partial class SubtitleMatcher
{
    private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".flac", ".m4a", ".mp4", ".ogg", ".opus" };

    [GeneratedRegex(@"[\s._\-]*(\[(?:ja|jp|jpn|en|eng|日本語|英語)\]|\((?:ja|jp|jpn|en|eng|日本語|英語)\)|[._\-](?:ja|jp|jpn|en|eng|ja-jp|en-us|en-gb))$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TrailingLanguageTagRegex();

    [GeneratedRegex(@"(?:^|[._\-\s\[\(\/\\])(en|eng|english|en-us|en-gb|英語)(?:$|[._\-\s\]\)\/\\])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex EnglishHintRegex();

    [GeneratedRegex(@"(?:^|[._\-\s\[\(\/\\])(ja|jp|jpn|japanese|ja-jp|日本語)(?:$|[._\-\s\]\)\/\\])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex JapaneseHintRegex();

    public static SubtitleLanguage InferLanguageFromPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return SubtitleLanguage.Unknown;

        var norm = relativePath.Replace('\\', '/');
        var hasEn = EnglishHintRegex().IsMatch(norm);
        var hasJp = JapaneseHintRegex().IsMatch(norm);

        if (hasEn && hasJp) return SubtitleLanguage.Bilingual;
        if (hasEn) return SubtitleLanguage.English;
        if (hasJp) return SubtitleLanguage.Japanese;
        return SubtitleLanguage.Unknown;
    }

    /// <summary>
    /// Strips subtitle extension, optional Whisper/yt-dlp embedded audio extension (e.g. <c>01.mp3.vtt</c>), and
    /// trailing language markers (<c>.en</c>, <c>_ja</c>, <c>[EN]</c>) so paired tracks share the same stem.
    /// </summary>
    public static string NormalizeBaseStem(string? filePathOrName)
    {
        if (string.IsNullOrWhiteSpace(filePathOrName)) return string.Empty;

        var fileName = WorkGrouper.GetRemoteFileName(filePathOrName.Replace('\\', '/'));
        var stem = Path.GetFileNameWithoutExtension(fileName);

        // Strip trailing language tags before and after checking an embedded audio extension
        // (covers both "01.mp3.en.vtt" and "01.en.mp3.vtt").
        stem = StripTrailingLanguageTags(stem);

        foreach (var ext in AudioExtensions)
        {
            if (stem.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                stem = stem[..^ext.Length];
                break;
            }
        }

        stem = StripTrailingLanguageTags(stem);
        return stem.Trim();
    }

    private static string StripTrailingLanguageTags(string stem)
    {
        while (true)
        {
            var next = TrailingLanguageTagRegex().Replace(stem, string.Empty).Trim();
            if (next.Length == stem.Length) break;
            stem = next;
        }
        return stem;
    }

    public static IReadOnlyList<SubtitleTrackCandidate> MatchForTrack(
        string? trackFilePath,
        IEnumerable<(string FilePath, string RelativePath)> availableFiles)
    {
        if (string.IsNullOrWhiteSpace(trackFilePath)) return Array.Empty<SubtitleTrackCandidate>();

        var audioStem = NormalizeBaseStem(trackFilePath);
        var audioDir = WorkGrouper.GetRemoteDirectory(trackFilePath);
        var matched = new List<(SubtitleTrackCandidate Candidate, int Priority)>();

        foreach (var (filePath, relativePath) in availableFiles)
        {
            var format = SubtitleParser.DetectFormat(filePath);
            if (format == SubtitleFormat.Unknown) continue;

            var candidateStem = NormalizeBaseStem(filePath);
            var isExact = !string.IsNullOrEmpty(audioStem) &&
                          string.Equals(candidateStem, audioStem, StringComparison.OrdinalIgnoreCase);

            // Include exact stem matches (any folder in the work) plus .txt scripts in the work as unsynced fallbacks.
            if (!isExact && format != SubtitleFormat.PlainText) continue;

            var sameDir = string.Equals(WorkGrouper.GetRemoteDirectory(filePath), audioDir, StringComparison.OrdinalIgnoreCase);
            var language = InferLanguageFromPath(relativePath);

            var formatRank = format switch
            {
                SubtitleFormat.Vtt => 1,
                SubtitleFormat.Srt => 2,
                SubtitleFormat.Lrc => 3,
                SubtitleFormat.PlainText => 10,
                _ => 99
            };

            var priority = (isExact ? 0 : 100) + (sameDir ? 0 : 10) + formatRank;
            matched.Add((new SubtitleTrackCandidate(filePath, relativePath, format, language, isExact), priority));
        }

        return matched
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.Candidate.RelativePath, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Candidate)
            .ToList();
    }

    /// <summary>
    /// Chronologically aligns an independent Japanese track and English track into unified bilingual cues.
    /// Pairs cues whose start times overlap or fall within <paramref name="toleranceSeconds"/>, and preserves any
    /// unmatched cues so neither language loses lines.
    /// </summary>
    public static IReadOnlyList<BilingualSubtitleCue> MergeTracks(
        IReadOnlyList<SubtitleCue> japaneseCues,
        IReadOnlyList<SubtitleCue> englishCues,
        double toleranceSeconds = 1.5)
    {
        if (japaneseCues.Count == 0 && englishCues.Count == 0)
            return Array.Empty<BilingualSubtitleCue>();
        if (japaneseCues.Count == 0)
            return englishCues.OrderBy(c => c.Start).Select(c => new BilingualSubtitleCue(c.Start, c.End, string.Empty, c.Text)).ToList();
        if (englishCues.Count == 0)
            return japaneseCues.OrderBy(c => c.Start).Select(c => new BilingualSubtitleCue(c.Start, c.End, c.Text, string.Empty)).ToList();

        var jpSorted = japaneseCues.OrderBy(c => c.Start).ToList();
        var enSorted = englishCues.OrderBy(c => c.Start).ToList();
        var enUsed = new bool[enSorted.Count];
        var merged = new List<BilingualSubtitleCue>(jpSorted.Count + enSorted.Count);

        foreach (var jp in jpSorted)
        {
            var bestIdx = -1;
            var bestDiff = double.MaxValue;

            for (var j = 0; j < enSorted.Count; j++)
            {
                if (enUsed[j]) continue;
                var en = enSorted[j];
                var diff = Math.Abs((en.Start - jp.Start).TotalSeconds);

                var overlaps = jp.End is { } jpEnd && en.Start < jpEnd && (en.End == null || en.End > jp.Start);
                if (diff <= toleranceSeconds || overlaps)
                {
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        bestIdx = j;
                    }
                }
            }

            if (bestIdx >= 0)
            {
                enUsed[bestIdx] = true;
                var en = enSorted[bestIdx];
                var end = jp.End ?? en.End;
                merged.Add(new BilingualSubtitleCue(jp.Start, end, jp.Text, en.Text));
            }
            else
            {
                merged.Add(new BilingualSubtitleCue(jp.Start, jp.End, jp.Text, string.Empty));
            }
        }

        for (var j = 0; j < enSorted.Count; j++)
        {
            if (!enUsed[j])
            {
                var en = enSorted[j];
                merged.Add(new BilingualSubtitleCue(en.Start, en.End, string.Empty, en.Text));
            }
        }

        return merged.OrderBy(c => c.Start).ToList();
    }
}
