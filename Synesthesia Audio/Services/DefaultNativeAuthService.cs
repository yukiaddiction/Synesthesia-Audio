namespace Synesthesia_Audio.Services;

public sealed class DefaultNativeAuthService : INativeAuthService
{
    public Task<bool> IsAvailableAsync() => Task.FromResult(false);
    public Task<NativeAuthStatus> AuthenticateAsync(string reason) => Task.FromResult(NativeAuthStatus.Unavailable);
}
