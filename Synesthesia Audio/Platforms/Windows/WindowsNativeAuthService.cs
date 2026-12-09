#if WINDOWS
using Microsoft.Extensions.Logging;
using Windows.Security.Credentials.UI;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Windows Hello authentication (fingerprint, face, or Windows PIN) via WinRT UserConsentVerifier.
/// </summary>
public sealed class WindowsNativeAuthService : INativeAuthService
{
    private readonly ILogger<WindowsNativeAuthService> _logger;

    public WindowsNativeAuthService(ILogger<WindowsNativeAuthService> logger) => _logger = logger;

    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            var availability = await UserConsentVerifier.CheckAvailabilityAsync();
            return availability == UserConsentVerifierAvailability.Available;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Windows Hello availability check failed");
            return false;
        }
    }

    public async Task<NativeAuthStatus> AuthenticateAsync(string reason)
    {
        try
        {
            var availability = await UserConsentVerifier.CheckAvailabilityAsync();
            if (availability != UserConsentVerifierAvailability.Available)
                return NativeAuthStatus.Unavailable;

            var result = await UserConsentVerifier.RequestVerificationAsync(reason);
            return result switch
            {
                UserConsentVerificationResult.Verified => NativeAuthStatus.Success,
                UserConsentVerificationResult.Canceled => NativeAuthStatus.Cancelled,
                UserConsentVerificationResult.DeviceNotPresent or
                UserConsentVerificationResult.NotConfiguredForUser or
                UserConsentVerificationResult.DisabledByPolicy => NativeAuthStatus.Unavailable,
                _ => NativeAuthStatus.Failed
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Windows Hello verification failed");
            return NativeAuthStatus.Failed;
        }
    }
}
#endif
