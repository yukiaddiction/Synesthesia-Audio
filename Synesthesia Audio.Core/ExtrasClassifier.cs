namespace Synesthesia_Audio.Core;

public enum ExtraFileKind
{
    None = 0,
    Image = 1,
    Text = 2,
    Pdf = 3
}

/// <summary>
/// Pure file classification and display-label rules for bundled extras (bonus art, scripts, PDF booklets).
/// </summary>
public static class ExtrasClassifier
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".lrc", ".vtt", ".srt", ".log"
    };

    private static readonly HashSet<string> ExcludedFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        SidecarMetadata.PrimaryFileName,
        SidecarMetadata.FallbackFileName
    };

    public static ExtraFileKind Classify(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return ExtraFileKind.None;

        var normalized = path.Replace('\\', '/');
        var fileName = WorkGrouper.GetRemoteFileName(normalized);
        if (string.IsNullOrEmpty(fileName) || fileName.StartsWith('.') || ExcludedFileNames.Contains(fileName))
            return ExtraFileKind.None;

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext)) return ExtraFileKind.None;

        if (ImageExtensions.Contains(ext)) return ExtraFileKind.Image;
        if (TextExtensions.Contains(ext)) return ExtraFileKind.Text;
        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return ExtraFileKind.Pdf;

        return ExtraFileKind.None;
    }

    public static string GetRelativeDisplayName(string? filePath, string? workFolderPath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return string.Empty;

        var normFile = filePath.Replace('\\', '/');
        var normWork = (workFolderPath ?? string.Empty).Replace('\\', '/').TrimEnd('/');

        if (!string.IsNullOrEmpty(normWork) &&
            normFile.StartsWith(normWork + "/", StringComparison.OrdinalIgnoreCase))
        {
            return normFile[(normWork.Length + 1)..];
        }

        return WorkGrouper.GetRemoteFileName(normFile);
    }

    public static int CompareDisplayOrder(string? a, string? b) =>
        WorkGrouper.CompareNatural(a, b);
}
