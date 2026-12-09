using System.Text.RegularExpressions;

namespace Synesthesia_Audio.Core;

public sealed record SectionVariantInfo(
    string SectionTitle,
    string? Format,
    string? Edition,
    bool IsBonus);

public sealed record VariantPlan(
    IReadOnlyList<SectionVariantInfo> Sections,
    IReadOnlyList<string> Formats,
    IReadOnlyList<string> Editions,
    string? DefaultFormat,
    string? DefaultEdition)
{
    public bool HasFormatVariants => Formats.Count >= 2;
    public bool HasEditionVariants => Editions.Count >= 2;
    public bool HasMultipleVariants => HasFormatVariants || HasEditionVariants;

    /// <summary>
    /// Filters section titles to those matching the selected format/edition. Sections that do not specify an axis
    /// (for example a shared bonus or main folder) remain visible unless excluded by the other axis.
    /// </summary>
    public IReadOnlyList<string> SelectSections(string? format, string? edition, bool showAll)
    {
        if (showAll || !HasMultipleVariants)
            return Sections.Select(s => s.SectionTitle).ToList();

        var filtered = Sections.Where(s =>
            (string.IsNullOrEmpty(format) || s.Format == null || string.Equals(s.Format, format, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrEmpty(edition) || s.Edition == null || string.Equals(s.Edition, edition, StringComparison.OrdinalIgnoreCase)))
            .Select(s => s.SectionTitle)
            .ToList();

        return filtered.Count > 0 ? filtered : Sections.Select(s => s.SectionTitle).ToList();
    }
}

/// <summary>
/// Classifies sub-album folder paths along Format (FLAC/WAV/MP3/M4A/OGG) and Edition (With SE/No SE/Binaural/Stereo/Loop)
/// axes so works shipping duplicate copies can present clean variant pills instead of repeating every scene.
/// </summary>
public static partial class VariantClassifier
{
    private static readonly (string Label, int Priority, Regex Pattern)[] FormatRules =
    {
        ("FLAC", 1, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])flac(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("WAV",  2, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])wav(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("MP3",  3, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])mp3(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("M4A",  4, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])m4a(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("OGG",  5, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])(?:ogg|opus)(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("AAC",  6, new Regex(@"(?:^|[\s_\-/\\\[\(\u3010])aac(?:$|[\s_\-/\\\]\)\u3011\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled))
    };

    // Order matters: check "No SE" before "With SE" so "no sfx" / "SEなし" doesn't trip the positive SE matcher.
    private static readonly (string Label, int Priority, Regex Pattern)[] EditionRules =
    {
        ("No SE",    2, new Regex(@"(?:SE\s*(?:なし|無し|無|OFF)|効果音\s*(?:なし|無し|無)|ボイスのみ|音声のみ|no[\s_\-]*(?:se|sfx)|without[\s_\-]*(?:se|sfx)|voice[\s_\-]*only)", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("With SE",  1, new Regex(@"(?:SE\s*(?:あり|有り|有|ON)|効果音\s*(?:あり|有り|有)|with[\s_\-]*(?:se|sfx)|(?:^|[\s_\-/\\\[\(])sfx(?:$|[\s_\-/\\\]\)]))", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("Binaural", 3, new Regex(@"(?:バイノーラル|立体音響|ku[\s_\-]*100|3dio|binaural)", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("Stereo",   4, new Regex(@"(?:ステレオ|通常版|stereo)", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
        ("Loop",     5, new Regex(@"(?:ループ|loop)", RegexOptions.IgnoreCase | RegexOptions.Compiled))
    };

    [GeneratedRegex(@"(?:特典|おまけ|オマケ|bonus|extra|ex\b)", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 200)]
    private static partial Regex BonusRegex();

    public static SectionVariantInfo Classify(string? sectionTitle)
    {
        if (string.IsNullOrWhiteSpace(sectionTitle))
            return new SectionVariantInfo(sectionTitle ?? string.Empty, null, null, false);

        string? format = null;
        foreach (var (label, _, pattern) in FormatRules)
        {
            if (pattern.IsMatch(sectionTitle))
            {
                format = label;
                break;
            }
        }

        string? edition = null;
        foreach (var (label, _, pattern) in EditionRules)
        {
            if (pattern.IsMatch(sectionTitle))
            {
                edition = label;
                break;
            }
        }

        var isBonus = BonusRegex().IsMatch(sectionTitle);
        return new SectionVariantInfo(sectionTitle, format, edition, isBonus);
    }

    public static VariantPlan Build(IEnumerable<string> sectionTitles)
    {
        var sections = sectionTitles.Select(Classify).ToList();

        var formats = sections
            .Where(s => s.Format != null)
            .Select(s => s.Format!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(FormatPriority)
            .ToList();

        var editions = sections
            .Where(s => s.Edition != null)
            .Select(s => s.Edition!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(EditionPriority)
            .ToList();

        return new VariantPlan(
            sections,
            formats,
            editions,
            formats.Count >= 2 ? formats[0] : null,
            editions.Count >= 2 ? editions[0] : null);
    }

    private static int FormatPriority(string format) =>
        FormatRules.FirstOrDefault(r => r.Label.Equals(format, StringComparison.OrdinalIgnoreCase)).Priority is > 0 and var p ? p : 99;

    private static int EditionPriority(string edition) =>
        EditionRules.FirstOrDefault(r => r.Label.Equals(edition, StringComparison.OrdinalIgnoreCase)).Priority is > 0 and var p ? p : 99;
}
