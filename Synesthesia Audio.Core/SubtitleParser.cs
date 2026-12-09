using System.Globalization;
using System.Text.RegularExpressions;

namespace Synesthesia_Audio.Core;

/// <summary>
/// Pure parsers for .lrc, .vtt, and .srt subtitles with single-file bilingual JP/EN splitting and O(log N) cue lookup.
/// </summary>
public static partial class SubtitleParser
{
    [GeneratedRegex(@"[\u3040-\u30ff\u3400-\u4dbf\u4e00-\u9fff]", RegexOptions.Compiled)]
    private static partial Regex JapaneseCharRegex();

    [GeneratedRegex(@"[A-Za-z]", RegexOptions.Compiled)]
    private static partial Regex LatinCharRegex();

    [GeneratedRegex(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled)]
    private static partial Regex LrcTimestampRegex();

    [GeneratedRegex(@"^\[offset:\s*([+-]?\d+)\s*\]$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LrcOffsetRegex();

    [GeneratedRegex(@"^(?:(\d{1,2}):)?(\d{2}):(\d{2})[.,](\d{1,3})\s*-->\s*(?:(\d{1,2}):)?(\d{2}):(\d{2})[.,](\d{1,3})", RegexOptions.Compiled)]
    private static partial Regex TimedRangeRegex();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex InlineTagRegex();

    public static SubtitleFormat DetectFormat(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return SubtitleFormat.Unknown;
        return Path.GetExtension(path.Replace('\\', '/')).ToLowerInvariant() switch
        {
            ".lrc" => SubtitleFormat.Lrc,
            ".vtt" => SubtitleFormat.Vtt,
            ".srt" => SubtitleFormat.Srt,
            ".txt" => SubtitleFormat.PlainText,
            _ => SubtitleFormat.Unknown
        };
    }

    public static bool ContainsJapanese(string? text) =>
        !string.IsNullOrEmpty(text) && JapaneseCharRegex().IsMatch(text);

    public static bool IsLikelyEnglish(string? text) =>
        !string.IsNullOrEmpty(text) && !ContainsJapanese(text) && LatinCharRegex().IsMatch(text);

    public static IReadOnlyList<SubtitleCue> Parse(string? content, SubtitleFormat format)
    {
        if (string.IsNullOrWhiteSpace(content)) return Array.Empty<SubtitleCue>();

        return format switch
        {
            SubtitleFormat.Lrc => ParseLrc(content),
            SubtitleFormat.Vtt => ParseVttOrSrt(content, isVtt: true),
            SubtitleFormat.Srt => ParseVttOrSrt(content, isVtt: false),
            _ => Array.Empty<SubtitleCue>()
        };
    }

    public static IReadOnlyList<SubtitleCue> ParseLrc(string content)
    {
        var cues = new List<SubtitleCue>();
        var offsetMs = 0;
        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;

            var offsetMatch = LrcOffsetRegex().Match(line);
            if (offsetMatch.Success && int.TryParse(offsetMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedOffset))
            {
                offsetMs = parsedOffset;
                continue;
            }

            var matches = LrcTimestampRegex().Matches(line);
            if (matches.Count == 0) continue;

            var text = LrcTimestampRegex().Replace(line, string.Empty).Trim();
            if (text.Length == 0) continue;

            foreach (Match m in matches)
            {
                var minutes = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                var seconds = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                var fracRaw = m.Groups[3].Value;
                var ms = ParseMilliseconds(fracRaw);

                var totalMs = (minutes * 60L + seconds) * 1000L + ms + offsetMs;
                if (totalMs < 0) totalMs = 0;

                cues.Add(new SubtitleCue(TimeSpan.FromMilliseconds(totalMs), null, text));
            }
        }

        return cues.OrderBy(c => c.Start).ToList();
    }

    public static IReadOnlyList<SubtitleCue> ParseVttOrSrt(string content, bool isVtt)
    {
        var cues = new List<SubtitleCue>();
        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var i = 0;

        while (i < lines.Length)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 ||
                (isVtt && (line.StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase) ||
                           line.StartsWith("NOTE", StringComparison.OrdinalIgnoreCase) ||
                           line.StartsWith("STYLE", StringComparison.OrdinalIgnoreCase))))
            {
                i++;
                continue;
            }

            var match = TimedRangeRegex().Match(line);
            if (!match.Success)
            {
                i++;
                continue;
            }

            var start = ParseRangeTime(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, match.Groups[4].Value);
            var end = ParseRangeTime(match.Groups[5].Value, match.Groups[6].Value, match.Groups[7].Value, match.Groups[8].Value);
            i++;

            var textLines = new List<string>();
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
            {
                var cleaned = InlineTagRegex().Replace(lines[i], string.Empty).Trim();
                if (cleaned.Length > 0) textLines.Add(cleaned);
                i++;
            }

            if (textLines.Count > 0)
            {
                cues.Add(new SubtitleCue(start, end > start ? end : null, string.Join("\n", textLines)));
            }
        }

        return cues.OrderBy(c => c.Start).ToList();
    }

    /// <summary>
    /// Converts a single parsed subtitle track into <see cref="BilingualSubtitleCue"/> items, automatically handling
    /// both duplicate-timestamp bilingual .lrc lines and stacked multi-line bilingual .vtt/.srt cues.
    /// </summary>
    public static IReadOnlyList<BilingualSubtitleCue> ToBilingualCues(
        IReadOnlyList<SubtitleCue> rawCues,
        SubtitleLanguage hint = SubtitleLanguage.Unknown)
    {
        if (rawCues.Count == 0) return Array.Empty<BilingualSubtitleCue>();

        // First collapse cues that share nearly identical timestamps (common in bilingual .lrc files:
        // [00:12.00]日本語 + [00:12.00]English).
        var grouped = new List<SubtitleCue>();
        foreach (var cue in rawCues.OrderBy(c => c.Start))
        {
            if (grouped.Count > 0 && Math.Abs((cue.Start - grouped[^1].Start).TotalMilliseconds) <= 50)
            {
                var prev = grouped[^1];
                var mergedEnd = prev.End ?? cue.End;
                grouped[^1] = new SubtitleCue(prev.Start, mergedEnd, prev.Text + "\n" + cue.Text);
            }
            else
            {
                grouped.Add(cue);
            }
        }

        var result = new List<BilingualSubtitleCue>(grouped.Count);
        foreach (var cue in grouped)
        {
            var lines = cue.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length == 0) continue;

            if (hint == SubtitleLanguage.English)
            {
                result.Add(new BilingualSubtitleCue(cue.Start, cue.End, string.Empty, string.Join("\n", lines)));
                continue;
            }

            if (hint == SubtitleLanguage.Japanese)
            {
                result.Add(new BilingualSubtitleCue(cue.Start, cue.End, string.Join("\n", lines), string.Empty));
                continue;
            }

            var jpLines = new List<string>();
            var enLines = new List<string>();

            foreach (var line in lines)
            {
                if (ContainsJapanese(line))
                    jpLines.Add(line);
                else if (IsLikelyEnglish(line))
                    enLines.Add(line);
                else if (jpLines.Count > 0 && enLines.Count == 0)
                    jpLines.Add(line);
                else if (enLines.Count > 0)
                    enLines.Add(line);
                else
                    jpLines.Add(line);
            }

            result.Add(new BilingualSubtitleCue(
                cue.Start,
                cue.End,
                string.Join("\n", jpLines),
                string.Join("\n", enLines)));
        }

        return result;
    }

    public static SubtitleLanguage DetectContentLanguage(IReadOnlyList<BilingualSubtitleCue> cues)
    {
        if (cues.Count == 0) return SubtitleLanguage.Unknown;
        var hasJp = cues.Any(c => c.HasJapanese);
        var hasEn = cues.Any(c => c.HasEnglish);
        if (hasJp && hasEn) return SubtitleLanguage.Bilingual;
        if (hasJp) return SubtitleLanguage.Japanese;
        if (hasEn) return SubtitleLanguage.English;
        return SubtitleLanguage.Unknown;
    }

    /// <summary>O(log N) lookup for the active cue at <paramref name="position"/>, returning -1 before the first cue or after an explicit end time.</summary>
    public static int FindActiveCueIndex(IReadOnlyList<BilingualSubtitleCue> cues, TimeSpan position)
    {
        if (cues.Count == 0) return -1;

        int lo = 0, hi = cues.Count - 1, best = -1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) / 2);
            if (cues[mid].Start <= position)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        if (best >= 0 && cues[best].End is { } end && position > end)
            return -1;

        return best;
    }

    private static int ParseMilliseconds(string frac)
    {
        if (string.IsNullOrEmpty(frac)) return 0;
        var val = int.Parse(frac, CultureInfo.InvariantCulture);
        return frac.Length switch
        {
            1 => val * 100,
            2 => val * 10,
            _ => val
        };
    }

    private static TimeSpan ParseRangeTime(string hoursRaw, string minsRaw, string secsRaw, string fracRaw)
    {
        var hours = string.IsNullOrEmpty(hoursRaw) ? 0 : int.Parse(hoursRaw, CultureInfo.InvariantCulture);
        var mins = int.Parse(minsRaw, CultureInfo.InvariantCulture);
        var secs = int.Parse(secsRaw, CultureInfo.InvariantCulture);
        var ms = ParseMilliseconds(fracRaw);
        return new TimeSpan(0, hours, mins, secs, ms);
    }
}
