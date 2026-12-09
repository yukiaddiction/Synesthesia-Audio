using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Fetches public metadata for Booth.pm items via Booth's JSON product endpoint (<c>https://booth.pm/en/items/{id}.json</c>).
/// </summary>
public sealed class BoothService
{
    private readonly HttpClient _httpClient;
    private readonly TagMappingService _tagMappingService;
    private readonly ILogger<BoothService> _logger;
    private readonly RateLimiter _rateLimiter = new(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(120));

    public BoothService(IHttpClientFactory httpClientFactory, TagMappingService tagMappingService, ILogger<BoothService> logger)
    {
        _httpClient = httpClientFactory.CreateClient(HttpClients.Booth);
        _tagMappingService = tagMappingService;
        _logger = logger;
    }

    public async Task<BoothWorkData?> GetWorkMetadataAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return null;
        if (_rateLimiter.IsBlocked(DateTimeOffset.UtcNow))
        {
            _logger.LogDebug("Booth metadata for {ItemId} skipped — cooling down", itemId);
            return null;
        }

        string[] urls =
        {
            $"https://booth.pm/en/items/{itemId}.json",
            $"https://booth.pm/ja/items/{itemId}.json"
        };

        foreach (var url in urls)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(AppConstants.DlsiteApiTimeoutSeconds));
                using var response = await _httpClient.GetAsync(url, cts.Token).ConfigureAwait(false);

                var status = (int)response.StatusCode;
                if (status is 429 or 503)
                {
                    TimeSpan? retryAfter = response.Headers.RetryAfter is { } header
                        ? RetryAfterParser.TryParse(header.Delta, header.Date, DateTimeOffset.UtcNow)
                        : null;
                    _rateLimiter.RecordRateLimit(DateTimeOffset.UtcNow, retryAfter);
                    return null;
                }

                if (!response.IsSuccessStatusCode) continue;

                var json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                var parsed = BoothParser.ParseItemJson(json, itemId);
                if (!parsed.TitleFound) continue;

                var mappedGenre = string.IsNullOrWhiteSpace(parsed.Genre)
                    ? string.Empty
                    : _tagMappingService.MapGenres(parsed.Genre);

                return parsed with { Genre = mappedGenre };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Booth metadata fetch failed for {Url}", url);
            }
        }

        return null;
    }
}
