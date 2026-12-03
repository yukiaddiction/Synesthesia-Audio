namespace Synesthesia_Audio.Core;

/// <summary>
/// Converts the SAF tree URI the Android folder picker returns (<c>/tree/primary:Music/document/...</c> or
/// external SD card <c>/tree/1A2B-3C4D:Audio</c>) into a real filesystem path; a stored raw URI makes later scans
/// report the folder missing.
/// </summary>
public static class AndroidStoragePath
{
    private const string TreeMarker = "tree/";
    private const string DocumentMarker = "/document/";
    private const string PrimaryVolume = "primary";
    private const string PrimaryRoot = "/storage/emulated/0";

    /// <summary>Anything other than a SAF tree URI passes through unchanged, so this is safe on every platform.</summary>
    public static string ToFileSystemPath(string? pickedPath)
    {
        if (string.IsNullOrWhiteSpace(pickedPath)) return string.Empty;

        var path = pickedPath.Trim();

        // SAF URIs can arrive percent-encoded (…/tree/primary%3AMusic), so decode before looking for the marker.
        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(path);
        }
        catch (UriFormatException)
        {
            decoded = path;
        }

        var markerIndex = decoded.IndexOf(TreeMarker, StringComparison.Ordinal);
        if (markerIndex < 0) return path;

        var afterTree = decoded[(markerIndex + TreeMarker.Length)..];
        var colonIndex = afterTree.IndexOf(':');
        if (colonIndex <= 0) return path;

        var volume = afterTree[..colonIndex];
        var remainder = afterTree[(colonIndex + 1)..];

        // The document id repeats the tree id after "/document/"; drop it and keep the relative folder.
        var documentIndex = remainder.IndexOf(DocumentMarker, StringComparison.Ordinal);
        if (documentIndex >= 0) remainder = remainder[..documentIndex];

        remainder = remainder.Trim('/');

        var volumeRoot = string.Equals(volume, PrimaryVolume, StringComparison.OrdinalIgnoreCase)
            ? PrimaryRoot
            : $"/storage/{volume}";

        if (remainder.Length == 0) return volumeRoot;

        return volumeRoot + "/" + remainder;
    }
}
