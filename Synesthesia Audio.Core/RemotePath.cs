namespace Synesthesia_Audio.Core;

/// <summary>
/// Validates library-relative WebDAV paths: a <c>..</c> segment, even percent-escaped or double-encoded,
/// would let a caller read any file the account can see.
/// </summary>
public static class RemotePath
{
    /// <exception cref="ArgumentException">A segment is, or decodes to, <c>.</c> or <c>..</c>.</exception>
    public static string NormalizeRelative(string? path)
    {
        var current = (path ?? string.Empty).Replace('\\', '/');

        // Unescape iteratively (bounded) so encoded slashes (..%2f..) and double-encoded dots (%252e%252e)
        // cannot smuggle separators or traversal segments past segment splitting.
        for (int i = 0; i < 3; i++)
        {
            string unescaped;
            try
            {
                unescaped = Uri.UnescapeDataString(current);
            }
            catch (UriFormatException)
            {
                throw new ArgumentException($"Remote path contains an invalid escape sequence: {path}", nameof(path));
            }

            if (string.Equals(unescaped, current, StringComparison.Ordinal)) break;
            current = unescaped;
        }

        var cleanPath = current.Replace('\\', '/').TrimStart('/');
        var segments = cleanPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return string.Empty;

        foreach (var segment in segments)
        {
            if (IsDotSegment(segment))
                throw new ArgumentException($"Remote path may not contain '{segment}' segments: {path}", nameof(path));
        }

        return string.Join("/", segments);
    }

    public static bool IsInsideBase(string? path, string? baseFolder)
    {
        try
        {
            var candidate = "/" + NormalizeRelative(path);
            var parent = "/" + NormalizeRelative(baseFolder);
            return ScanListing.IsUnderOrEqual(candidate, parent);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsDotSegment(string? segment) => segment is "." or "..";
}
