using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Services.Cloud;

public class WebDavCloudProvider : ICloudProvider, IDisposable
{
    private readonly SocketsHttpHandler _handler;
    private readonly HttpClient _httpClient;

    // Same connection pool, longer timeout: a whole-library listing can outlast the default 100 s on a slow server
    // and is still far cheaper than one request per folder.
    private readonly HttpClient _treeClient;

    private readonly SettingsService _settingsService;
    private readonly ILogger<WebDavCloudProvider> _logger;

    // Servers that refused or silently shortened a Depth: infinity listing this session.
    private readonly HashSet<string> _treeRefusedFor = new(StringComparer.OrdinalIgnoreCase);
    // Servers that advertised ownCloud/Nextcloud folder ETag propagation this session.
    private readonly HashSet<string> _etagServers = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _treeLock = new();

    public static readonly TimeSpan TreeListingTimeout = TimeSpan.FromMinutes(5);

    public WebDavCloudProvider(SettingsService settingsService, ILogger<WebDavCloudProvider> logger)
    {
        _settingsService = settingsService;
        _logger = logger;

        _handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        _httpClient = new HttpClient(_handler, disposeHandler: false);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(DLsiteService.DefaultUserAgent);

        _treeClient = new HttpClient(_handler, disposeHandler: false) { Timeout = TreeListingTimeout };
        _treeClient.DefaultRequestHeaders.UserAgent.ParseAdd(DLsiteService.DefaultUserAgent);
    }

    public bool PropagatesFolderETags
    {
        get
        {
            var settings = _settingsService.GetSettingsSnapshot();
            if (string.IsNullOrWhiteSpace(settings.CloudServerUrl)) return false;
            var normalized = WebDavUrl.NormalizeBase(settings.CloudServerUrl);
            lock (_treeLock) return _etagServers.Contains(normalized);
        }
    }

    public bool IsConfigured
    {
        get
        {
            var settings = _settingsService.GetSettingsSnapshot();
            return StorageTypes.IsWebDav(settings.StorageType) &&
                   !string.IsNullOrWhiteSpace(settings.CloudServerUrl) &&
                   !string.IsNullOrWhiteSpace(settings.CloudUsername);
        }
    }

    private bool _insecureUrlWarned;

    private void WarnIfInsecure(string serverUrl)
    {
        if (serverUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
        if (_insecureUrlWarned) return;
        _insecureUrlWarned = true;
        _logger.LogWarning("WebDAV cloud server URL is not using HTTPS — credentials will be sent in plain text");
    }

    /// <summary>
    /// Prefers the caller's explicit (possibly unsaved) connection; otherwise waits for saved credentials to finish
    /// loading from secure storage before returning the active WebDAV connection.
    /// </summary>
    private async Task<WebDavConnection?> ResolveConnectionAsync(WebDavConnection? explicitConnection)
    {
        if (explicitConnection != null)
        {
            if (!explicitConnection.IsComplete) return null;
            WarnIfInsecure(explicitConnection.ServerUrl);
            return explicitConnection;
        }

        if (!IsConfigured) return null;

        await _settingsService.EnsurePasswordLoadedAsync().ConfigureAwait(false);
        var settings = _settingsService.GetSettingsSnapshot();
        WarnIfInsecure(settings.CloudServerUrl);
        return WebDavConnection.FromSettings(settings);
    }

    private static AuthenticationHeaderValue BuildAuthHeader(WebDavConnection connection)
    {
        var authString = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{connection.Username}:{connection.Password}"));
        return new AuthenticationHeaderValue("Basic", authString);
    }

    private static string BuildRelativeUrlPath(string? path) => RemotePath.NormalizeRelative(path);

    private static string BuildFileUrl(string baseUrl, string? path, bool trailingSlash = false)
    {
        var normalizedBase = WebDavUrl.NormalizeBase(baseUrl);
        var relative = BuildRelativeUrlPath(path);
        var url = relative.Length > 0
            ? normalizedBase + Uri.EscapeDataString(relative).Replace("%2F", "/")
            : normalizedBase;

        if (trailingSlash && !url.EndsWith('/')) url += "/";

        // Defence in depth: after resolution the URL must still sit under the configured base folder.
        if (Uri.TryCreate(url, UriKind.Absolute, out var resolved) &&
            Uri.TryCreate(normalizedBase, UriKind.Absolute, out var baseUri))
        {
            var basePrefix = baseUri.AbsolutePath.TrimEnd('/') + "/";
            var resolvedPath = resolved.AbsolutePath.EndsWith('/') ? resolved.AbsolutePath : resolved.AbsolutePath + "/";
            if (!resolvedPath.StartsWith(basePrefix, StringComparison.Ordinal))
                throw new ArgumentException($"WebDAV path escapes the configured base folder: {path}", nameof(path));
        }

        return url;
    }

    public async Task<(bool Success, string ErrorMessage)> TestConnectionAsync(WebDavConnection? connection = null, CancellationToken cancellationToken = default)
    {
        var conn = await ResolveConnectionAsync(connection).ConfigureAwait(false);
        if (conn == null) return (false, "Storage credentials not fully configured in settings.");
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), conn.NormalizedServerUrl)
            {
                Content = new StringContent(GetPropFindRequestBody(), Encoding.UTF8, "text/xml")
            };
            request.Headers.Authorization = BuildAuthHeader(conn);
            request.Headers.Add("Depth", "0");

            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return (true, string.Empty);
            }

            var message = CloudStatusClassifier.Describe((int)response.StatusCode, response.ReasonPhrase);
            return (false, message);
        }
        catch (Exception ex)
        {
            return (false, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    public async Task<List<CloudFileInfo>> ListFilesAsync(string path, WebDavConnection? connection = null, CancellationToken cancellationToken = default)
    {
        var fileList = new List<CloudFileInfo>();
        var conn = await ResolveConnectionAsync(connection).ConfigureAwait(false);
        if (conn == null) return fileList;

        try
        {
            var baseUrl = conn.NormalizedServerUrl;
            var targetUrl = BuildFileUrl(baseUrl, path, trailingSlash: true);

            using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), targetUrl)
            {
                Content = new StringContent(GetPropFindRequestBody(), Encoding.UTF8, "text/xml")
            };
            request.Headers.Authorization = BuildAuthHeader(conn);
            request.Headers.Add("Depth", "1");

            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

            var statusCode = (int)response.StatusCode;

            if (CloudStatusClassifier.IsAccessDenied(statusCode))
            {
                var message = CloudStatusClassifier.Describe(statusCode, response.ReasonPhrase);
                _logger.LogWarning("WebDAV listing refused: {Message}", message);
                throw new CloudAccessDeniedException(message);
            }

            if (!response.IsSuccessStatusCode)
            {
                var message = CloudStatusClassifier.Describe(statusCode, response.ReasonPhrase);
                _logger.LogWarning("WebDAV listing failed: {Message}", message);
                throw new CloudRequestFailedException(message);
            }

            var xmlContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            fileList.AddRange(ToCloudFiles(xmlContent, baseUrl, path));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (CloudAccessDeniedException) { throw; }
        catch (CloudRequestFailedException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ListFilesAsync failed for path: {Path}", LogRedactor.FileName(path));
            throw new CloudRequestFailedException($"The folder could not be read: {ex.Message}", ex);
        }

        return fileList;
    }

    public async Task<Stream> GetFileStreamAsync(string path, WebDavConnection? connection = null, CancellationToken cancellationToken = default)
    {
        var conn = await ResolveConnectionAsync(connection).ConfigureAwait(false);
        if (conn == null) throw new InvalidOperationException("WebDAV is not configured.");

        var targetUrl = BuildFileUrl(conn.NormalizedServerUrl, path);

        using var request = new HttpRequestMessage(HttpMethod.Get, targetUrl);
        request.Headers.Authorization = BuildAuthHeader(conn);

        var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

        try
        {
            response.EnsureSuccessStatusCode();
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return new ResponseWrappingStream(stream, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private sealed class ResponseWrappingStream : Stream
    {
        private readonly Stream _inner;
        private readonly IDisposable _owner;
        private bool _disposed;

        public ResponseWrappingStream(Stream inner, IDisposable owner)
        {
            _inner = inner;
            _owner = owner;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => _inner.CanWrite;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(buffer, cancellationToken);
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            _inner.CopyToAsync(destination, bufferSize, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => _inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _inner.WriteAsync(buffer, offset, count, cancellationToken);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.WriteAsync(buffer, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _inner.Dispose();
                    _owner.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                await _inner.DisposeAsync().ConfigureAwait(false);
                _owner.Dispose();
                _disposed = true;
            }
            await base.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task<HttpResponseMessage> GetFileResponseAsync(string path, string? rangeHeader, WebDavConnection? connection = null, CancellationToken cancellationToken = default)
    {
        var conn = await ResolveConnectionAsync(connection).ConfigureAwait(false);
        if (conn == null) throw new InvalidOperationException("WebDAV is not configured.");

        var targetUrl = BuildFileUrl(conn.NormalizedServerUrl, path);

        using var request = new HttpRequestMessage(HttpMethod.Get, targetUrl);
        request.Headers.Authorization = BuildAuthHeader(conn);
        if (!string.IsNullOrEmpty(rangeHeader))
        {
            request.Headers.TryAddWithoutValidation("Range", rangeHeader);
        }

        return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> FileExistsAsync(string path, WebDavConnection? connection = null, CancellationToken cancellationToken = default)
    {
        var conn = await ResolveConnectionAsync(connection).ConfigureAwait(false);
        if (conn == null) return false;

        try
        {
            var targetUrl = BuildFileUrl(conn.NormalizedServerUrl, path);

            using var request = new HttpRequestMessage(HttpMethod.Head, targetUrl);
            request.Headers.Authorization = BuildAuthHeader(conn);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "FileExistsAsync failed for path: {Path}", LogRedactor.FileName(path));
            return false;
        }
    }

    public async Task<List<CloudFileInfo>?> TryListTreeAsync(string path, CancellationToken cancellationToken = default)
    {
        var conn = await ResolveConnectionAsync(null).ConfigureAwait(false);
        if (conn == null) return null;

        var baseUrl = conn.NormalizedServerUrl;
        lock (_treeLock)
        {
            if (_treeRefusedFor.Contains(baseUrl)) return null;
        }

        var targetUrl = BuildFileUrl(baseUrl, path, trailingSlash: true);

        try
        {
            using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), targetUrl)
            {
                Content = new StringContent(GetPropFindRequestBody(), Encoding.UTF8, "text/xml")
            };
            request.Headers.Authorization = BuildAuthHeader(conn);
            request.Headers.Add("Depth", "infinity");

            using var response = await _treeClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var statusCode = (int)response.StatusCode;

            // 403 is excluded: it is also the standard "propfind-finite-depth" refusal.
            if (CloudStatusClassifier.IsAccessDenied(statusCode) && statusCode != 403)
            {
                throw new CloudAccessDeniedException(CloudStatusClassifier.Describe(statusCode, response.ReasonPhrase));
            }

            if (!response.IsSuccessStatusCode)
            {
                RememberTreeRefused(baseUrl, $"HTTP {statusCode}");
                return null;
            }

            var xmlContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var files = ToCloudFiles(xmlContent, baseUrl, path);

            if (files.Count == 0) return null;

            if (WebDavMultistatus.LooksShallow(files.Select(f => new WebDavEntry(f.Path, f.Name, f.IsDirectory, f.Size, f.ETag)).ToList(), path))
            {
                RememberTreeRefused(baseUrl, "answered one level only");
                return null;
            }

            _logger.LogInformation("WebDAV tree listing returned {Count} entries in one request", files.Count);
            return files;
        }
        catch (CloudAccessDeniedException) { throw; }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "WebDAV tree listing failed; falling back to folder-by-folder listing");
            return null;
        }
    }

    private void RememberTreeRefused(string baseUrl, string reason)
    {
        lock (_treeLock)
        {
            _treeRefusedFor.Add(baseUrl);
        }
        _logger.LogInformation("WebDAV server declined a one-request listing ({Reason}) - this is normal for pCloud and many servers, not an error; listing folder by folder", reason);
    }

    private List<CloudFileInfo> ToCloudFiles(string xmlContent, string baseUrl, string? requestedPath)
    {
        var listing = WebDavMultistatus.Parse(xmlContent, baseUrl, requestedPath);
        if (listing.HasOwnCloudFileIds)
        {
            lock (_treeLock) _etagServers.Add(WebDavUrl.NormalizeBase(baseUrl));
        }

        return listing.Entries.Select(e => new CloudFileInfo
        {
            Path = e.Path,
            Name = e.Name,
            IsDirectory = e.IsDirectory,
            Size = e.Size,
            ETag = e.ETag
        }).ToList();
    }

    private static string GetPropFindRequestBody() => WebDavMultistatus.RequestBody;

    public void Dispose()
    {
        _httpClient.Dispose();
        _treeClient.Dispose();
        _handler.Dispose();
        GC.SuppressFinalize(this);
    }
}
