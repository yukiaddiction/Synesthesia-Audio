using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Services.Cloud;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Lazily discovers and loads bundled work extras (bonus art, scripts/liner notes, PDF booklets) from both local
/// folders and WebDAV storage with strict size caps and bounded temp caching.
/// </summary>
public sealed class ExtrasService
{
    public const long MaxTextBytes = 2 * 1024 * 1024;      // 2 MB
    public const long MaxImageBytes = 15 * 1024 * 1024;    // 15 MB
    public const long MaxPdfBytes = 50 * 1024 * 1024;      // 50 MB
    private const long MaxCacheBytes = 150 * 1024 * 1024;  // 150 MB
    private const int MaxCloudFoldersPerWork = 40;

    private readonly SettingsService _settingsService;
    private readonly ICloudProvider _cloudProvider;
    private readonly ILogger<ExtrasService> _logger;
    private readonly string _cacheDir;

    public ExtrasService(SettingsService settingsService, ICloudProvider cloudProvider, ILogger<ExtrasService> logger)
    {
        _settingsService = settingsService;
        _cloudProvider = cloudProvider;
        _logger = logger;
        _cacheDir = Path.Combine(FileSystem.CacheDirectory, "extras_cache");
    }

    /// <summary>
    /// Builds <see cref="ExtraFileItem"/> entries synchronously from scan-indexed <see cref="WorkMetadata.ExtraFiles"/>
    /// without disk or WebDAV I/O.
    /// </summary>
    public List<ExtraFileItem> GetIndexedExtras(WorkMetadata? work)
    {
        if (work == null || !work.ExtrasScanned || work.ExtraFiles == null || work.ExtraFiles.Count == 0)
            return new List<ExtraFileItem>();

        var isCloud = StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType);
        var items = new List<ExtraFileItem>(work.ExtraFiles.Count);

        foreach (var path in work.ExtraFiles)
        {
            if (AppConstants.IsSystemFileOrDir(path)) continue;
            var kind = ExtrasClassifier.Classify(path);
            if (kind == ExtraFileKind.None) continue;

            var fileName = isCloud ? WorkGrouper.GetRemoteFileName(path) : Path.GetFileName(path);
            var localPath = !isCloud ? path : TryGetExistingCachedPath(path, fileName, kind);

            items.Add(new ExtraFileItem
            {
                FilePath = path,
                LocalPath = localPath,
                FileName = fileName,
                RelativePath = ExtrasClassifier.GetRelativeDisplayName(path, work.FolderPath),
                Kind = kind,
                IsCloud = isCloud,
                IsNsfw = work.IsNsfw
            });
        }

        items.Sort((a, b) => ExtrasClassifier.CompareDisplayOrder(a.RelativePath, b.RelativePath));
        return items;
    }

    public async Task<List<ExtraFileItem>> DiscoverExtrasAsync(WorkMetadata work, CancellationToken cancellationToken = default, bool forceRefresh = false)
    {
        if (work == null || string.IsNullOrEmpty(work.FolderPath))
            return new List<ExtraFileItem>();

        if (!forceRefresh && work.ExtrasScanned)
            return GetIndexedExtras(work);

        var isCloud = StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType);
        var items = isCloud
            ? await DiscoverCloudAsync(work, cancellationToken).ConfigureAwait(false)
            : await Task.Run(() => DiscoverLocal(work, cancellationToken), cancellationToken).ConfigureAwait(false);

        items.Sort((a, b) => ExtrasClassifier.CompareDisplayOrder(a.RelativePath, b.RelativePath));
        work.ExtraFiles = items.Select(i => i.FilePath).ToList();
        work.ExtrasScanned = true;
        return items;
    }

    private List<ExtraFileItem> DiscoverLocal(WorkMetadata work, CancellationToken cancellationToken)
    {
        var results = new List<ExtraFileItem>();
        if (!Directory.Exists(work.FolderPath)) return results;

        var pending = new Queue<string>();
        pending.Enqueue(work.FolderPath);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dir = pending.Dequeue();

            try
            {
                foreach (var sub in Directory.EnumerateDirectories(dir))
                {
                    if (!AppConstants.IsSystemFileOrDir(sub))
                        pending.Enqueue(sub);
                }

                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    if (AppConstants.IsSystemFileOrDir(file)) continue;
                    var kind = ExtrasClassifier.Classify(file);
                    if (kind == ExtraFileKind.None) continue;

                    results.Add(new ExtraFileItem
                    {
                        FilePath = file,
                        LocalPath = file,
                        FileName = Path.GetFileName(file),
                        RelativePath = ExtrasClassifier.GetRelativeDisplayName(file, work.FolderPath),
                        Kind = kind,
                        IsCloud = false,
                        IsNsfw = work.IsNsfw
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Extras local listing skipped {Dir}", LogRedactor.FileName(dir));
            }
        }

        return results;
    }

    private async Task<List<ExtraFileItem>> DiscoverCloudAsync(WorkMetadata work, CancellationToken cancellationToken)
    {
        var results = new List<ExtraFileItem>();
        if (!_cloudProvider.IsConfigured) return results;

        var pending = new Queue<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var root = work.FolderPath.Replace('\\', '/').TrimEnd('/');
        pending.Enqueue(root);
        visited.Add(root);

        var foldersListed = 0;
        while (pending.Count > 0 && foldersListed < MaxCloudFoldersPerWork)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Dequeue();
            foldersListed++;

            try
            {
                var entries = await _cloudProvider.ListFilesAsync(current, cancellationToken: cancellationToken).ConfigureAwait(false);
                foreach (var entry in entries)
                {
                    if (AppConstants.IsSystemFileOrDir(entry.Path)) continue;

                    if (entry.IsDirectory)
                    {
                        var norm = entry.Path.Replace('\\', '/').TrimEnd('/');
                        if (visited.Add(norm)) pending.Enqueue(norm);
                        continue;
                    }

                    var kind = ExtrasClassifier.Classify(entry.Path);
                    if (kind == ExtraFileKind.None) continue;

                    var fileName = WorkGrouper.GetRemoteFileName(entry.Path);
                    results.Add(new ExtraFileItem
                    {
                        FilePath = entry.Path,
                        LocalPath = TryGetExistingCachedPath(entry.Path, fileName, kind),
                        FileName = fileName,
                        RelativePath = ExtrasClassifier.GetRelativeDisplayName(entry.Path, work.FolderPath),
                        Kind = kind,
                        IsCloud = true,
                        IsNsfw = work.IsNsfw
                    });
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Extras cloud listing failed for {Dir}", LogRedactor.FileName(current));
            }
        }

        return results;
    }

    /// <summary>
    /// Reads and decodes a text/script extra using per-file encoding auto-detection (UTF-8 / UTF-16 / Shift-JIS).
    /// </summary>
    public async Task<TextDecodeResult> ReadTextAsync(ExtraFileItem item, CancellationToken cancellationToken = default)
    {
        if (item == null) return new TextDecodeResult(string.Empty, "UTF-8");

        byte[] bytes;
        if (!item.IsCloud)
        {
            var info = new FileInfo(item.FilePath);
            if (!info.Exists) throw new FileNotFoundException("Script file not found.", item.FilePath);
            if (info.Length > MaxTextBytes)
                throw new InvalidOperationException($"File exceeds the {MaxTextBytes / (1024 * 1024)} MB in-app text limit.");
            bytes = await File.ReadAllBytesAsync(item.FilePath, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            using var stream = await _cloudProvider.GetFileStreamAsync(item.FilePath, cancellationToken: cancellationToken).ConfigureAwait(false);
            bytes = await ReadBoundedBytesAsync(stream, MaxTextBytes, cancellationToken).ConfigureAwait(false);
        }

        return TextEncodingDetector.Decode(bytes);
    }

    /// <summary>
    /// Ensures a local file exists for an image or PDF extra (returning immediately for local libraries, or downloading
    /// into a bounded temp cache for WebDAV libraries).
    /// </summary>
    public async Task<string?> EnsureLocalFileAsync(ExtraFileItem item, CancellationToken cancellationToken = default)
    {
        if (item == null) return null;

        if (!item.IsCloud)
            return File.Exists(item.FilePath) ? item.FilePath : null;

        if (!string.IsNullOrEmpty(item.LocalPath) && File.Exists(item.LocalPath))
            return item.LocalPath;

        var maxBytes = item.Kind == ExtraFileKind.Pdf ? MaxPdfBytes : MaxImageBytes;
        Directory.CreateDirectory(_cacheDir);
        PruneCacheIfNeeded();

        var cachedPath = GetCacheFilePath(item.FilePath, item.FileName, item.Kind);

        if (File.Exists(cachedPath) && new FileInfo(cachedPath).Length > 0)
        {
            SetLocalPathOnUiThread(item, cachedPath);
            return cachedPath;
        }

        var tempPath = $"{cachedPath}.{Guid.NewGuid():N}.part";
        try
        {
            using var stream = await _cloudProvider.GetFileStreamAsync(item.FilePath, cancellationToken: cancellationToken).ConfigureAwait(false);
            await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
            {
                var buffer = new byte[16384];
                long total = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                        throw new InvalidOperationException($"File exceeds the {maxBytes / (1024 * 1024)} MB download cap.");
                    await fs.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }

            File.Move(tempPath, cachedPath, overwrite: true);
            SetLocalPathOnUiThread(item, cachedPath);
            return cachedPath;
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    private static void SetLocalPathOnUiThread(ExtraFileItem item, string path)
    {
        if (string.Equals(item.LocalPath, path, StringComparison.Ordinal)) return;
        if (MainThread.IsMainThread)
            item.LocalPath = path;
        else
            MainThread.BeginInvokeOnMainThread(() => item.LocalPath = path);
    }

    private string GetCacheFilePath(string remotePath, string fileName, ExtraFileKind kind)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext)) ext = kind == ExtraFileKind.Pdf ? ".pdf" : ".bin";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(remotePath)))[..24];
        return Path.Combine(_cacheDir, $"{hash}{ext}");
    }

    private string TryGetExistingCachedPath(string remotePath, string fileName, ExtraFileKind kind)
    {
        try
        {
            var cachedPath = GetCacheFilePath(remotePath, fileName, kind);
            if (File.Exists(cachedPath) && new FileInfo(cachedPath).Length > 0)
                return cachedPath;
        }
        catch { }
        return string.Empty;
    }

    private static async Task<byte[]> ReadBoundedBytesAsync(Stream stream, long maxBytes, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (ms.Length + read > maxBytes)
                throw new InvalidOperationException($"File exceeds the {maxBytes / (1024 * 1024)} MB limit.");
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    private void PruneCacheIfNeeded()
    {
        try
        {
            if (!Directory.Exists(_cacheDir)) return;
            var files = new DirectoryInfo(_cacheDir).GetFiles().OrderBy(f => f.LastAccessTimeUtc).ToList();
            var total = files.Sum(f => f.Length);
            if (total <= MaxCacheBytes) return;

            foreach (var file in files)
            {
                if (total <= MaxCacheBytes * 3 / 4) break;
                try
                {
                    total -= file.Length;
                    file.Delete();
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Extras cache pruning failed");
        }
    }
}
