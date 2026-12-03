namespace Synesthesia_Audio.Core;

/// <summary>
/// Pure path and naming rules for grouping audio files into works, sub-albums and tracks, kept here so they are testable
/// without scanning a real library.
/// </summary>
public static class WorkGrouper
{
    /// <summary>Empty for a path with no directory, so callers can tell "the work folder itself" from "unparseable".</summary>
    public static string GetRemoteDirectory(string? path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;

        var cleanPath = path.Replace('\\', '/').TrimEnd('/');
        var lastSlash = cleanPath.LastIndexOf('/');
        return lastSlash >= 0 ? cleanPath[..lastSlash] : string.Empty;
    }

    public static string GetRemoteFileName(string? path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;

        var cleanPath = path.Replace('\\', '/');
        var lastSlash = cleanPath.LastIndexOf('/');
        return lastSlash >= 0 ? cleanPath[(lastSlash + 1)..] : cleanPath;
    }

    /// <summary>
    /// Null for files directly in the work folder (the caller's "Main" group) and for directories outside the work,
    /// which must not invent a sub-album.
    /// </summary>
    public static string? GetSubAlbumName(string? fileDirectory, string workPath)
    {
        if (string.IsNullOrEmpty(fileDirectory)) return null;
        if (string.Equals(fileDirectory, workPath, StringComparison.OrdinalIgnoreCase)) return null;

        var normalizedFileDir = fileDirectory.Replace('\\', '/').TrimEnd('/');
        var normalizedWork = workPath.Replace('\\', '/').TrimEnd('/');

        // Require an exact path-segment boundary so "/lib/RJ1234567" never matches "/lib/RJ123456".
        if (normalizedFileDir.Length <= normalizedWork.Length ||
            !normalizedFileDir.StartsWith(normalizedWork, StringComparison.OrdinalIgnoreCase) ||
            normalizedFileDir[normalizedWork.Length] != '/')
        {
            return null;
        }

        var relative = normalizedFileDir[(normalizedWork.Length + 1)..];
        return string.IsNullOrEmpty(relative) ? null : relative;
    }

    /// <summary>Natural numeric comparison so "Track 2" sorts before "Track 10".</summary>
    public static int CompareNatural(string? a, string? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a is null) return -1;
        if (b is null) return 1;

        int ia = 0, ib = 0;
        while (ia < a.Length && ib < b.Length)
        {
            if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
            {
                int startA = ia, startB = ib;
                while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                while (ib < b.Length && char.IsDigit(b[ib])) ib++;

                var spanA = a.AsSpan(startA, ia - startA).TrimStart('0');
                var spanB = b.AsSpan(startB, ib - startB).TrimStart('0');

                if (spanA.Length != spanB.Length) return spanA.Length.CompareTo(spanB.Length);
                var numCmp = spanA.CompareTo(spanB, StringComparison.Ordinal);
                if (numCmp != 0) return numCmp;

                // Tie-break by raw digit length ("01" vs "1") for deterministic ordering.
                var rawLenCmp = (ia - startA).CompareTo(ib - startB);
                if (rawLenCmp != 0) return rawLenCmp;
            }
            else
            {
                var ca = char.ToUpperInvariant(a[ia]);
                var cb = char.ToUpperInvariant(b[ib]);
                if (ca != cb) return ca.CompareTo(cb);
                ia++;
                ib++;
            }
        }

        return (a.Length - ia).CompareTo(b.Length - ib);
    }

    /// <summary>Lossless before lossy, so a track present in several formats keeps its best copy.</summary>
    public static int GetExtensionPriority(string? extension) =>
        extension?.ToLowerInvariant() switch
        {
            ".flac" => 1,
            ".wav" => 2,
            ".mp3" => 3,
            ".m4a" => 4,
            ".mp4" => 5,
            _ => 99
        };

    public static string GetTrackTitle(string? pathOrFileName) =>
        Path.GetFileNameWithoutExtension(GetRemoteFileName(pathOrFileName));
}
