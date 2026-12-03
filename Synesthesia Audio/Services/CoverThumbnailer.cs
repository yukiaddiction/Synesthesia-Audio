using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Writes the downscaled cover copies described by <see cref="CoverThumbnails"/>. Best effort: an undecodable
/// cover just gets no thumbnail and views fall back to the original, so it never disappears.
/// </summary>
public sealed class CoverThumbnailer
{
    private readonly ILogger<CoverThumbnailer> _logger;

    public CoverThumbnailer(ILogger<CoverThumbnailer> logger) => _logger = logger;

    public IReadOnlyList<string> EnsureThumbnails(string? coverPath)
    {
        if (string.IsNullOrWhiteSpace(coverPath) || !File.Exists(coverPath))
            return Array.Empty<string>();

        if (coverPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            coverPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Array.Empty<string>();

        var written = new List<string>(CoverThumbnails.Sizes.Count);
        var missing = new List<(int Edge, string Target)>();

        foreach (var edge in CoverThumbnails.Sizes)
        {
            var target = CoverThumbnails.For(coverPath, edge);
            if (File.Exists(target)) written.Add(target);
            else missing.Add((edge, target));
        }

        if (missing.Count == 0) return written;

        try
        {
            // Decode the source image once and dispose it cleanly after writing all missing thumbnail sizes.
            using var input = File.OpenRead(coverPath);
            using var original = Microsoft.Maui.Graphics.Platform.PlatformImage.FromStream(input);
            if (original is null) return written;

            foreach (var (edge, target) in missing)
            {
                if (TryWriteFromImage(original, target, edge)) written.Add(target);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Cover decode failed for {Cover}", LogRedactor.FileName(coverPath));
        }

        return written;
    }

    private bool TryWriteFromImage(Microsoft.Maui.Graphics.IImage original, string targetPath, int edge)
    {
        string? tempPath = null;

        try
        {
            // Fit the longer side to `edge`, capped at 1 so a small cover is never upscaled.
            var scale = Math.Min(1f, edge / Math.Max(original.Width, original.Height));
            if (scale >= 1f) return false;

            using var resized = original.Downsize(original.Width * scale, original.Height * scale);

            // Unique temp file + move so concurrent writers cannot race and views never see half-written thumbnails.
            tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
            using (var output = File.Create(tempPath))
            {
                resized.Save(output);
            }

            File.Move(tempPath, targetPath, overwrite: true);
            tempPath = null;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Thumbnail write failed for {Target}", LogRedactor.FileName(targetPath));
            return false;
        }
        finally
        {
            if (tempPath != null)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }
    }
}
