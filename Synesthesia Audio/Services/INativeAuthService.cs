namespace Synesthesia_Audio.Services;

public enum NativeAuthStatus
{
    Success,
    Cancelled,
    Unavailable,
    Failed
}

/// <summary>
/// Platform-native authentication (Windows Hello / Android BiometricPrompt) used to gate the R-18 shelf.
/// </summary>
public interface INativeAuthService
{
    Task<bool> IsAvailableAsync();
    Task<NativeAuthStatus> AuthenticateAsync(string reason);
}
