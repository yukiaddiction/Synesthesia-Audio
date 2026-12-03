using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services.Translation;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Owns provider selection and per-provider rate-limit cooldowns so switching providers (e.g. from free GTranslate
/// to DeepL/Custom) works immediately without inheriting another provider's cooldown.
/// </summary>
public sealed class TranslationService : ITranslationService
{
    private readonly SettingsService _settingsService;
    private readonly ILogger<TranslationService> _logger;
    private readonly RetryAfterState _retryAfterState;
    private readonly HttpClient _httpClient;

    private readonly ConcurrentDictionary<string, RateLimiter> _limiters = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _providerLock = new();

    private GTranslateProvider? _gTranslateProvider;
    private string? _lastError;

    public string? LastError => Volatile.Read(ref _lastError);

    public void ClearError() => Volatile.Write(ref _lastError, null);

    public TranslationService(SettingsService settingsService, IHttpClientFactory httpClientFactory, RetryAfterState retryAfterState, ILogger<TranslationService> logger)
    {
        _settingsService = settingsService;
        _logger = logger;
        _retryAfterState = retryAfterState;
        _httpClient = httpClientFactory.CreateClient(HttpClients.Translation);
    }

    private RateLimiter GetLimiter(string providerKind) =>
        _limiters.GetOrAdd(providerKind, _ => new RateLimiter(
            TimeSpan.FromSeconds(AppConstants.TranslationRateLimitBaseCooldownSeconds),
            TimeSpan.FromSeconds(AppConstants.TranslationRateLimitMaxCooldownSeconds)));

    public bool ContainsJapanese(string text) =>
        !string.IsNullOrEmpty(text) && AppConstants.JapaneseTextRegex.IsMatch(text);

    public string ToRomaji(string japaneseText) => RomajiTransliterator.ToRomaji(japaneseText);

    public string ActiveProviderName =>
        ResolveProviderKind(_settingsService.CurrentSettings.TranslationProvider);

    public TimeSpan? RateLimitRemaining
    {
        get
        {
            var remaining = GetLimiter(ActiveProviderName).Remaining(DateTimeOffset.UtcNow);
            return remaining > TimeSpan.Zero ? remaining : null;
        }
    }

    public async Task<string> TranslateJaToEnAsync(string japaneseText, TranslationConfig? config = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(japaneseText)) return string.Empty;
        if (!ContainsJapanese(japaneseText)) return string.Empty;

        var translated = await TranslateJaToEnBatchAsync(new[] { japaneseText }, config, cancellationToken).ConfigureAwait(false);
        return translated.Count > 0 ? translated[0] ?? string.Empty : string.Empty;
    }

    public async Task<IReadOnlyList<string>> TranslateJaToEnBatchAsync(IReadOnlyList<string> japaneseTexts, TranslationConfig? config = null, CancellationToken cancellationToken = default)
    {
        var results = new string[japaneseTexts.Count];
        Array.Fill(results, string.Empty);

        var indices = new List<int>();
        var texts = new List<string>();
        for (var i = 0; i < japaneseTexts.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(japaneseTexts[i]) && ContainsJapanese(japaneseTexts[i]))
            {
                indices.Add(i);
                texts.Add(japaneseTexts[i]);
            }
        }

        if (texts.Count == 0) return results;

        var settings = config ?? TranslationConfig.FromSettings(_settingsService.CurrentSettings);
        var kind = ResolveProviderKind(settings.Provider);
        var limiter = GetLimiter(kind);

        // Spend no request while this provider is cooling down rather than provoke another 429.
        if (limiter.IsBlocked(DateTimeOffset.UtcNow))
        {
            _logger.LogDebug("{Provider} translation skipped — cooling down for another {Seconds:0}s",
                kind, limiter.Remaining(DateTimeOffset.UtcNow).TotalSeconds);
            return results;
        }

        var provider = CreateProvider(kind, settings);

        IReadOnlyList<string>? translated;
        try
        {
            translated = await provider.TranslateBatchAsync(texts, cancellationToken).ConfigureAwait(false);
        }
        catch (TranslationRateLimitedException limited)
        {
            EnterCooldown(limiter, limited);
            return results;
        }

        if (translated == null || translated.Count != texts.Count)
        {
            Volatile.Write(ref _lastError, $"{provider.Name} could not translate right now. Please try again later.");
            _logger.LogWarning("{Provider} returned no usable translation for {Count} strings", provider.Name, texts.Count);
            return results;
        }

        limiter.RecordSuccess();
        Volatile.Write(ref _lastError, null);

        for (var i = 0; i < indices.Count; i++)
            results[indices[i]] = translated[i] ?? string.Empty;

        return results;
    }

    private void EnterCooldown(RateLimiter limiter, TranslationRateLimitedException limited)
    {
        var delay = limiter.RecordRateLimit(DateTimeOffset.UtcNow, limited.RetryAfter);

        // Rate limiting is not an error: the UI shows a countdown instead.
        Volatile.Write(ref _lastError, null);
        _logger.LogWarning("Translation rate limited by {Provider}; cooling down for {Seconds:0}s",
            limited.ProviderName, delay.TotalSeconds);
    }

    private ITranslationProvider CreateProvider(string kind, TranslationConfig settings)
    {
        switch (kind)
        {
            case TranslationProviders.DeepL:
                return new DeepLProvider(
                    _httpClient,
                    _logger,
                    TranslationProviders.DeepL,
                    settings.ApiKey,
                    string.Empty,
                    "Authorization",
                    "DeepL-Auth-Key");

            case TranslationProviders.Custom:
                return new DeepLProvider(
                    _httpClient,
                    _logger,
                    TranslationProviders.Custom,
                    settings.ApiKey,
                    settings.CustomBaseUrl,
                    settings.CustomAuthHeader,
                    settings.CustomAuthScheme);

            default:
                lock (_providerLock)
                {
                    return _gTranslateProvider ??= new GTranslateProvider(_httpClient, _retryAfterState, _logger);
                }
        }
    }

    private static string ResolveProviderKind(string? configured) => configured switch
    {
        TranslationProviders.DeepL => TranslationProviders.DeepL,
        TranslationProviders.Custom => TranslationProviders.Custom,
        _ => TranslationProviders.GTranslate
    };
}
