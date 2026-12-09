using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Models;
using Synesthesia_Audio.Views;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Central state and policy coordinator for Discreet Mode (OS media/notification redaction, in-app cover masking)
/// and R-18 shelf protection (native OS biometrics with PBKDF2-hashed PIN fallback).
/// </summary>
public sealed partial class DiscreetModeService : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly INativeAuthService _nativeAuth;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialog;
    private readonly ILogger<DiscreetModeService> _logger;
    private readonly SemaphoreSlim _authGate = new(1, 1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShouldMaskNsfwCovers))]
    [NotifyPropertyChangedFor(nameof(ShouldMaskAllCovers))]
    [NotifyPropertyChangedFor(nameof(QuickToggleIcon))]
    [NotifyPropertyChangedFor(nameof(QuickToggleTooltip))]
    private bool _isDiscreetModeEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShouldMaskNsfwCovers))]
    [NotifyPropertyChangedFor(nameof(ShouldMaskAllCovers))]
    private string _discreetModeScope = DiscreetScopes.NsfwOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShouldMaskNsfwCovers))]
    [NotifyPropertyChangedFor(nameof(ShouldMaskAllCovers))]
    private bool _maskNsfwCoversInApp = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsR18LockedNow))]
    private bool _isR18LockEnabled;

    [ObservableProperty]
    private bool _preferNativeBiometricLock = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsR18LockedNow))]
    private bool _isR18Unlocked;

    public bool IsR18LockedNow => IsR18LockEnabled && !IsR18Unlocked;

    public bool ShouldMaskNsfwCovers =>
        DiscreetPolicy.ShouldMaskCover(IsDiscreetModeEnabled, MaskNsfwCoversInApp, DiscreetModeScope, isNsfw: true);

    public bool ShouldMaskAllCovers =>
        DiscreetPolicy.ShouldMaskCover(IsDiscreetModeEnabled, MaskNsfwCoversInApp, DiscreetModeScope, isNsfw: false);

    public string QuickToggleIcon => IsDiscreetModeEnabled ? "\uD83D\uDEE1" : "\uD83D\uDC41";

    public string QuickToggleTooltip => IsDiscreetModeEnabled
        ? "Discreet mode is ON — tap to disable"
        : "Discreet mode is OFF — tap to hide sensitive artwork and lock-screen info";

    public event EventHandler? DiscreetStateChanged;
    public event EventHandler? R18Locked;

    public DiscreetModeService(
        SettingsService settingsService,
        INativeAuthService nativeAuth,
        INavigationService navigation,
        IDialogService dialog,
        ILogger<DiscreetModeService> logger)
    {
        _settingsService = settingsService;
        _nativeAuth = nativeAuth;
        _navigation = navigation;
        _dialog = dialog;
        _logger = logger;

        SyncFromSettings();
        _ = SyncAfterSettingsLoadAsync();
    }

    private async Task SyncAfterSettingsLoadAsync()
    {
        try
        {
            await _settingsService.Loaded.ConfigureAwait(false);
            MainThread.BeginInvokeOnMainThread(SyncFromSettings);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Deferred DiscreetMode settings sync failed");
        }
    }

    public void SyncFromSettings()
    {
        var s = _settingsService.CurrentSettings;
        var changed =
            IsDiscreetModeEnabled != s.IsDiscreetModeEnabled ||
            !string.Equals(DiscreetModeScope, DiscreetScopes.Normalize(s.DiscreetModeScope), StringComparison.Ordinal) ||
            MaskNsfwCoversInApp != s.MaskNsfwCoversInApp ||
            IsR18LockEnabled != s.IsR18LockEnabled ||
            PreferNativeBiometricLock != s.PreferNativeBiometricLock;

        IsDiscreetModeEnabled = s.IsDiscreetModeEnabled;
        DiscreetModeScope = DiscreetScopes.Normalize(s.DiscreetModeScope);
        MaskNsfwCoversInApp = s.MaskNsfwCoversInApp;
        IsR18LockEnabled = s.IsR18LockEnabled;
        PreferNativeBiometricLock = s.PreferNativeBiometricLock;

        if (!IsR18LockEnabled)
            IsR18Unlocked = false;

        if (changed)
            DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleDiscreetMode() => SetDiscreetMode(!IsDiscreetModeEnabled);

    public void SetDiscreetMode(bool enabled)
    {
        if (IsDiscreetModeEnabled == enabled) return;
        IsDiscreetModeEnabled = enabled;
        _settingsService.UpdateSettings(s => s.IsDiscreetModeEnabled = enabled);
        _logger.LogInformation("Discreet mode set to {Enabled} (scope: {Scope})", enabled, DiscreetModeScope);
        DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetDiscreetScope(string scope)
    {
        var normalized = DiscreetScopes.Normalize(scope);
        if (string.Equals(DiscreetModeScope, normalized, StringComparison.Ordinal)) return;
        DiscreetModeScope = normalized;
        _settingsService.UpdateSettings(s => s.DiscreetModeScope = normalized);
        DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetMaskNsfwCoversInApp(bool mask)
    {
        if (MaskNsfwCoversInApp == mask) return;
        MaskNsfwCoversInApp = mask;
        _settingsService.UpdateSettings(s => s.MaskNsfwCoversInApp = mask);
        DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetPreferNativeBiometricLock(bool preferNative)
    {
        if (PreferNativeBiometricLock == preferNative) return;
        PreferNativeBiometricLock = preferNative;
        _settingsService.UpdateSettings(s => s.PreferNativeBiometricLock = preferNative);
    }

    public bool ShouldRedactTrack(Track? track) =>
        track != null && DiscreetPolicy.ShouldRedact(IsDiscreetModeEnabled, DiscreetModeScope, track.IsNsfw);

    public bool ShouldMaskCover(bool isNsfw) =>
        DiscreetPolicy.ShouldMaskCover(IsDiscreetModeEnabled, MaskNsfwCoversInApp, DiscreetModeScope, isNsfw);

    public RedactedMediaMetadata ResolveMediaMetadata(string? title, string? artist, string? coverPath, bool isNsfw) =>
        DiscreetPolicy.Apply(title, artist, coverPath, IsDiscreetModeEnabled, DiscreetModeScope, isNsfw, AppConstants.DefaultArtist);

    public Task<bool> IsNativeAuthAvailableAsync() => _nativeAuth.IsAvailableAsync();

    public async Task<bool> HasPinConfiguredAsync() =>
        !string.IsNullOrEmpty(await _settingsService.GetR18PinHashAsync().ConfigureAwait(false));

    /// <summary>
    /// Enables or disables the R-18 shelf lock. Enabling verifies native biometrics or sets up a PIN first so the
    /// user can never lock themselves out without a working unlock method.
    /// </summary>
    public async Task<bool> SetR18LockEnabledAsync(bool enable)
    {
        if (enable == IsR18LockEnabled) return true;

        if (!enable)
        {
            if (!await EnsureR18UnlockedAsync("Authenticate to disable the R-18 shelf lock"))
                return false;

            IsR18LockEnabled = false;
            IsR18Unlocked = false;
            _settingsService.UpdateSettings(s => s.IsR18LockEnabled = false);
            DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        var nativeAvailable = PreferNativeBiometricLock && await _nativeAuth.IsAvailableAsync();
        var hasPin = await HasPinConfiguredAsync();

        if (nativeAvailable)
        {
            var check = await _nativeAuth.AuthenticateAsync("Verify your identity to enable the R-18 shelf lock");
            if (check != NativeAuthStatus.Success)
                return false;
        }
        else if (!hasPin)
        {
            if (!await SetOrChangePinAsync(requireExisting: false))
                return false;
        }

        IsR18LockEnabled = true;
        IsR18Unlocked = true; // The user just authenticated while enabling it.
        _settingsService.UpdateSettings(s => s.IsR18LockEnabled = true);
        DiscreetStateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public async Task<bool> SetOrChangePinAsync(bool requireExisting = true)
    {
        await _authGate.WaitAsync();
        try
        {
            if (requireExisting && await HasPinConfiguredAsync())
            {
                if (!await VerifyPinInternalAsync("Enter your current PIN to change it."))
                    return false;
            }

            var newPin = await PromptForPinAsync("Set R-18 PIN", "Choose a 4 to 12 digit PIN for the R-18 shelf.", requireConfirmation: true);
            if (string.IsNullOrEmpty(newPin)) return false;

            var hash = PinHasher.Hash(newPin);
            var stored = await _settingsService.SetR18PinHashAsync(hash);
            if (!stored)
            {
                await _dialog.AlertAsync("PIN Not Saved",
                    "Could not save your PIN to secure storage on this device.", "OK");
                return false;
            }

            return true;
        }
        finally
        {
            _authGate.Release();
        }
    }

    public async Task<bool> EnsureR18UnlockedAsync(string reason = "Verify your identity to view R-18 works")
    {
        if (!IsR18LockEnabled || IsR18Unlocked) return true;

        await _authGate.WaitAsync();
        try
        {
            if (!IsR18LockEnabled || IsR18Unlocked) return true;

            if (PreferNativeBiometricLock)
            {
                var status = await _nativeAuth.AuthenticateAsync(reason);
                if (status == NativeAuthStatus.Success)
                {
                    IsR18Unlocked = true;
                    return true;
                }

                if (status == NativeAuthStatus.Cancelled)
                    return false;

                // Unavailable or Failed: fall back to the app PIN if one is configured.
                if (await HasPinConfiguredAsync())
                {
                    var pinOk = await VerifyPinInternalAsync("System authentication was unavailable. Enter your fallback PIN.");
                    if (pinOk)
                    {
                        IsR18Unlocked = true;
                        return true;
                    }
                    return false;
                }

                await _dialog.AlertAsync("Authentication Required",
                    "System authentication is unavailable and no fallback PIN is set. Configure a PIN in Settings -> Privacy.",
                    "OK");
                return false;
            }

            if (!await HasPinConfiguredAsync())
            {
                // If somehow locked with PIN mode selected but no PIN stored, try native auth as rescue.
                if (await _nativeAuth.AuthenticateAsync(reason) == NativeAuthStatus.Success)
                {
                    IsR18Unlocked = true;
                    return true;
                }
                await _dialog.AlertAsync("No PIN Configured",
                    "Set an R-18 PIN in Settings -> Privacy to unlock this shelf.", "OK");
                return false;
            }

            if (await VerifyPinInternalAsync(reason))
            {
                IsR18Unlocked = true;
                return true;
            }

            return false;
        }
        finally
        {
            _authGate.Release();
        }
    }

    public void LockR18()
    {
        if (!IsR18LockEnabled) return;
        var wasUnlocked = IsR18Unlocked;
        IsR18Unlocked = false;
        if (wasUnlocked)
            _logger.LogInformation("R-18 shelf locked");
        R18Locked?.Invoke(this, EventArgs.Empty);
    }

    private async Task<bool> VerifyPinInternalAsync(string message)
    {
        var storedHash = await _settingsService.GetR18PinHashAsync();
        if (string.IsNullOrEmpty(storedHash)) return false;

        var entered = await PromptForPinAsync("Unlock R-18 Shelf", message, requireConfirmation: false);
        if (string.IsNullOrEmpty(entered)) return false;

        if (PinHasher.Verify(entered, storedHash))
            return true;

        await _dialog.AlertAsync("Incorrect PIN", "The PIN you entered is incorrect.", "OK");
        return false;
    }

    private async Task<string?> PromptForPinAsync(string title, string message, bool requireConfirmation)
    {
        return await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = new PinPromptPage(title, message, requireConfirmation);
            await _navigation.PushModalAsync(page);
            return await page.ResultTask;
        });
    }
}
