using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Where a work's cover lives on disk and which local file is the best candidate. The ranking rule itself is
/// <see cref="LocalCoverFinder"/> in Core, where it can be tested.
/// </summary>
public static class CoverResolver
{
    /// <summary>
    /// Under AppData rather than Cache: the OS may clear the cache at any time, leaving a cached work with a dead
    /// cover path and no reason to fetch it again.
    /// </summary>
    public static string GetCachePath(string workPath, string? productId)
    {
        var coversDirectory = Path.Combine(FileSystem.AppDataDirectory, "covers");
        Directory.CreateDirectory(coversDirectory);

        if (!string.IsNullOrEmpty(productId))
        {
            var safeId = SanitizeFileToken(productId);
            if (!string.IsNullOrEmpty(safeId))
                return Path.Combine(coversDirectory, $"{safeId}_cover.jpg");
        }

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(workPath ?? string.Empty)))[..16].ToLowerInvariant();
        return Path.Combine(coversDirectory, $"cover_{hash}.jpg");
    }

    private static string SanitizeFileToken(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = string.Concat(raw.Where(c => c != '/' && c != '\\' && c != '.' && !invalid.Contains(c)));
        return cleaned;
    }

    public static string? ChooseBestLocal(string folderPath)
    {
        try
        {
            var candidates = Directory.GetFiles(folderPath, "*.*", SearchOption.TopDirectoryOnly)
                .Select(f =>
                {
                    long size = 0;
                    try { size = new FileInfo(f).Length; } catch { /* size is only a tie-break */ }
                    return (Path: f, Length: size);
                });

            return LocalCoverFinder.SelectBest(candidates);
        }
        catch
        {
            return null;
        }
    }
}
