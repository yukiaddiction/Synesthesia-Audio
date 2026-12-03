using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Services.Translation;

/// <summary>
/// Loads the bundled EDRDG JMnedict name table and curated overrides. The snapshot is refreshed in CI for app
/// releases so no runtime download, signing pipeline, or 50 MB MeCab dictionary is needed on user devices.
/// </summary>
public sealed class NameRomanizationService
{
    private readonly ILogger<NameRomanizationService> _logger;
    private readonly ITranslationService _translationService;
    private readonly object _gate = new();

    private Task<NameRomanizer>? _loadTask;

    public NameRomanizationService(ILogger<NameRomanizationService> logger, ITranslationService translationService)
    {
        _logger = logger;
        _translationService = translationService;
    }

    public string? BundledDataCreated { get; private set; }

    public async Task<string?> GetBundledDataCreatedAsync()
    {
        await GetRomanizerAsync().ConfigureAwait(false);
        return BundledDataCreated;
    }

    public async Task<string> RomanizeCastAsync(string rawCast)
    {
        var romanizer = await GetRomanizerAsync().ConfigureAwait(false);
        return romanizer.RomanizeCastList(rawCast);
    }

    public async Task<string> RomanizeNameAsync(string rawName)
    {
        var romanizer = await GetRomanizerAsync().ConfigureAwait(false);
        return romanizer.RomanizeName(rawName);
    }

    private Task<NameRomanizer> GetRomanizerAsync()
    {
        lock (_gate)
        {
            _loadTask ??= LoadAsync();
            return _loadTask;
        }
    }

    private async Task<NameRomanizer> LoadAsync()
    {
        // Gzip decompression is synchronous, so keep it off the calling thread.
        var table = await Task.Run(LoadBundledTableAsync).ConfigureAwait(false);

        var meta = await ReadMetaAsync().ConfigureAwait(false);
        if (meta is { } bundledMeta && bundledMeta.TryGetProperty("created", out var created))
            BundledDataCreated = created.GetString();

        try
        {
            var overrides = await ReadLinesAsync("name_overrides.tsv").ConfigureAwait(false);
            table = NameReadingTable.FromLines(overrides, table);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load name overrides");
        }

        // Unknown kanji stay verbatim (NameRomanizer handles null fallback cleanly).
        return new NameRomanizer(table, _translationService.ToRomaji, unknownKanjiFallback: null);
    }

    private async Task<NameReadingTable> LoadBundledTableAsync()
    {
        try
        {
            var lines = await ReadLinesAsync("name_readings.tsv.gz").ConfigureAwait(false);
            var table = NameReadingTable.FromLines(lines);
            _logger.LogInformation("Bundled name data loaded — {Count} readings", table.Count);
            return table;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load the bundled name table; names fall back to kana only");
            return NameReadingTable.Empty;
        }
    }

    private async Task<List<string>> ReadLinesAsync(string assetName)
    {
        await using var stream = await FileSystem.OpenAppPackageFileAsync(assetName).ConfigureAwait(false);

        if (assetName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            await using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            return ReadLines(gzip);
        }

        return ReadLines(stream);
    }

    private static List<string> ReadLines(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return lines;
    }

    private async Task<JsonElement?> ReadMetaAsync()
    {
        try
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync("name_readings.meta.json").ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            using var document = JsonDocument.Parse(await reader.ReadToEndAsync().ConfigureAwait(false));
            return document.RootElement.Clone();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not read name data metadata");
            return null;
        }
    }
}
