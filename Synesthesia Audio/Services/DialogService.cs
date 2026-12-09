using Microsoft.Extensions.Logging;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Shell-backed dialogs serialized onto the main thread so concurrent alerts cannot collide on WinUI ContentDialog,
/// degrading cleanly to "no answer" when no window is available.
/// </summary>
public sealed class DialogService : IDialogService
{
    private readonly ILogger<DialogService> _logger;
    private readonly SemaphoreSlim _dialogGate = new(1, 1);

    public DialogService(ILogger<DialogService> logger) => _logger = logger;

    public async Task AlertAsync(string title, string message, string ok = "OK")
    {
        await _dialogGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not { } shell)
                {
                    _logger.LogInformation("Alert without a window ({Title})", title);
                    return;
                }

                try
                {
                    await shell.DisplayAlert(title, message, ok);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Showing an alert failed ({Title})", title);
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        await _dialogGate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not { } shell)
                {
                    _logger.LogInformation("Confirmation without a window, declined ({Title})", title);
                    return false;
                }

                try
                {
                    return await shell.DisplayAlert(title, message, accept, cancel);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Showing a confirmation failed ({Title})", title);
                    return false;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<string?> ChooseAsync(string title, string cancel, params string[] options)
    {
        await _dialogGate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not { } shell)
                {
                    _logger.LogInformation("Choice without a window, cancelled ({Title})", title);
                    return null;
                }

                try
                {
                    return await shell.DisplayActionSheet(title, cancel, null, options);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Showing a choice failed ({Title})", title);
                    return null;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<string?> PromptAsync(string title, string message, string accept = "OK", string cancel = "Cancel", string? placeholder = null, string? initialValue = null)
    {
        await _dialogGate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not { } shell)
                {
                    _logger.LogInformation("Prompt without a window, cancelled ({Title})", title);
                    return null;
                }

                try
                {
                    return await shell.DisplayPromptAsync(title, message, accept, cancel, placeholder, initialValue: initialValue ?? string.Empty);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Showing a prompt failed ({Title})", title);
                    return null;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            _dialogGate.Release();
        }
    }
}
