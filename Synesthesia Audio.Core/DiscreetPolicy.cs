namespace Synesthesia_Audio.Core;

public static class DiscreetScopes
{
    public const string NsfwOnly = "NsfwOnly";
    public const string AllWorks = "AllWorks";

    public static readonly string[] All = { NsfwOnly, AllWorks };

    public static string Normalize(string? scope) =>
        string.Equals(scope, AllWorks, StringComparison.OrdinalIgnoreCase) ? AllWorks : NsfwOnly;

    public static string DisplayName(string? scope) =>
        Normalize(scope) == AllWorks ? "All works" : "R-18 works only";

    public static string FromDisplayName(string? displayName) =>
        string.Equals(displayName, "All works", StringComparison.OrdinalIgnoreCase) ? AllWorks : NsfwOnly;
}

public readonly record struct RedactedMediaMetadata(
    string Title,
    string Artist,
    string? CoverPath,
    bool IsRedacted);

/// <summary>
/// Pure redaction policy for OS media controls, lock screens and notifications, kept in Core so it is testable
/// without platform services.
/// </summary>
public static class DiscreetPolicy
{
    public const string RedactedTitle = "Audio Track";
    public const string RedactedArtist = "Synesthesia Audio";

    public static bool ShouldRedact(bool isDiscreetEnabled, string? scope, bool isNsfw)
    {
        if (!isDiscreetEnabled) return false;
        return DiscreetScopes.Normalize(scope) == DiscreetScopes.AllWorks || isNsfw;
    }

    public static bool ShouldMaskCover(bool isDiscreetEnabled, bool maskNsfwCoversInApp, string? scope, bool isNsfw)
    {
        if (!isDiscreetEnabled || !maskNsfwCoversInApp) return false;
        return DiscreetScopes.Normalize(scope) == DiscreetScopes.AllWorks || isNsfw;
    }

    public static RedactedMediaMetadata Apply(
        string? title,
        string? artist,
        string? coverPath,
        bool isDiscreetEnabled,
        string? scope,
        bool isNsfw,
        string defaultArtist = "Unknown Artist")
    {
        if (ShouldRedact(isDiscreetEnabled, scope, isNsfw))
            return new RedactedMediaMetadata(RedactedTitle, RedactedArtist, null, IsRedacted: true);

        return new RedactedMediaMetadata(
            string.IsNullOrWhiteSpace(title) ? RedactedArtist : title,
            string.IsNullOrWhiteSpace(artist) ? defaultArtist : artist,
            coverPath,
            IsRedacted: false);
    }
}
