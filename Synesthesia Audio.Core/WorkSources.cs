namespace Synesthesia_Audio.Core;

/// <summary>
/// Canonical storefront/origin identifiers for voice works, replacing the older DLsite-only assumption.
/// </summary>
public static class WorkSources
{
    public const string DLsite = "DLsite";
    public const string Booth = "Booth";
    public const string VTuber = "VTuber";
    public const string DramaCd = "DramaCD";
    public const string Local = "Local";

    public static readonly string[] All = { DLsite, Booth, VTuber, DramaCd, Local };

    public static string Normalize(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return string.Empty;
        var s = source.Trim();
        if (s.Equals(DLsite, StringComparison.OrdinalIgnoreCase)) return DLsite;
        if (s.Equals(Booth, StringComparison.OrdinalIgnoreCase)) return Booth;
        if (s.Equals(VTuber, StringComparison.OrdinalIgnoreCase) || s.Equals("VTuber Voice Pack", StringComparison.OrdinalIgnoreCase)) return VTuber;
        if (s.Equals(DramaCd, StringComparison.OrdinalIgnoreCase) || s.Equals("Drama CD", StringComparison.OrdinalIgnoreCase)) return DramaCd;
        if (s.Equals(Local, StringComparison.OrdinalIgnoreCase) || s.Equals("Other", StringComparison.OrdinalIgnoreCase)) return Local;
        return Local;
    }

    public static string Infer(string? explicitSource, string? productId)
    {
        var normalized = Normalize(explicitSource);
        if (!string.IsNullOrEmpty(normalized)) return normalized;

        if (!string.IsNullOrWhiteSpace(productId))
        {
            var id = productId.Trim();
            if (id.StartsWith("RJ", StringComparison.OrdinalIgnoreCase)) return DLsite;
            if (id.StartsWith("BOOTH", StringComparison.OrdinalIgnoreCase)) return Booth;
        }

        return Local;
    }

    public static string DisplayName(string? source) => Normalize(source) switch
    {
        DLsite => "DLsite",
        Booth => "Booth",
        VTuber => "VTuber Voice Pack",
        DramaCd => "Drama CD",
        _ => "Local / Other"
    };

    public static string FromDisplayName(string? displayName) => Normalize(displayName) switch
    {
        "" => Local,
        var s => s
    };
}
