#if ANDROID
using System.Runtime.Versioning;
using Android.Hardware.Biometrics;
using Android.OS;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Android BiometricPrompt authentication (API 28+), allowing biometrics or device credential (PIN/pattern/password).
/// </summary>
public sealed class AndroidNativeAuthService : INativeAuthService
{
    private readonly ILogger<AndroidNativeAuthService> _logger;

    public AndroidNativeAuthService(ILogger<AndroidNativeAuthService> logger) => _logger = logger;

    public Task<bool> IsAvailableAsync()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(28))
            return Task.FromResult(false);

        try
        {
            var context = global::Android.App.Application.Context;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var manager = (BiometricManager?)context.GetSystemService(global::Android.Content.Context.BiometricService);
                if (manager == null) return Task.FromResult(false);

                var authenticators = (int)(BiometricManagerAuthenticators.BiometricStrong | BiometricManagerAuthenticators.DeviceCredential);
                var status = manager.CanAuthenticate(authenticators);
                return Task.FromResult((BiometricCode)status == BiometricCode.Success);
            }

            var keyguard = (global::Android.App.KeyguardManager?)context.GetSystemService(global::Android.Content.Context.KeyguardService);
            return Task.FromResult(keyguard?.IsDeviceSecure == true);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Android biometric availability check failed");
            return Task.FromResult(false);
        }
    }

    public async Task<NativeAuthStatus> AuthenticateAsync(string reason)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(28) || !await IsAvailableAsync())
            return NativeAuthStatus.Unavailable;

        var activity = Platform.CurrentActivity;
        if (activity == null)
            return NativeAuthStatus.Unavailable;

        var tcs = new TaskCompletionSource<NativeAuthStatus>(TaskCreationOptions.RunContinuationsAsynchronously);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var builder = new BiometricPrompt.Builder(activity)
                    .SetTitle("Unlock R-18 Shelf")
                    .SetSubtitle(reason);

                if (OperatingSystem.IsAndroidVersionAtLeast(30))
                {
                    var authenticators = (int)(BiometricManagerAuthenticators.BiometricStrong | BiometricManagerAuthenticators.DeviceCredential);
                    builder.SetAllowedAuthenticators(authenticators);
                }
                else
                {
#pragma warning disable CA1422
                    builder.SetDeviceCredentialAllowed(true);
#pragma warning restore CA1422
                }

                var executor = activity.MainExecutor;
                if (executor == null)
                {
                    tcs.TrySetResult(NativeAuthStatus.Unavailable);
                    return;
                }

                var cancellation = new CancellationSignal();
                builder.Build().Authenticate(cancellation, executor, new AuthCallback(tcs));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Android BiometricPrompt failed to start");
                tcs.TrySetResult(NativeAuthStatus.Failed);
            }
        });

        return await tcs.Task;
    }

    [SupportedOSPlatform("android28.0")]
    private sealed class AuthCallback(TaskCompletionSource<NativeAuthStatus> tcs)
        : BiometricPrompt.AuthenticationCallback
    {
        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? result)
        {
            base.OnAuthenticationSucceeded(result);
            tcs.TrySetResult(NativeAuthStatus.Success);
        }

        public override void OnAuthenticationError(BiometricErrorCode errorCode, Java.Lang.ICharSequence? errString)
        {
            base.OnAuthenticationError(errorCode, errString);
            tcs.TrySetResult(errorCode is BiometricErrorCode.UserCanceled or BiometricErrorCode.Canceled
                ? NativeAuthStatus.Cancelled
                : NativeAuthStatus.Failed);
        }
    }
}
#endif
