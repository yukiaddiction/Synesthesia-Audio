using Microsoft.Extensions.Logging;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Shell-backed navigation marshaled onto the main thread and guarded against rapid double-taps,
/// degrading safely when no window is open.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly ILogger<NavigationService> _logger;

    public NavigationService(ILogger<NavigationService> logger) => _logger = logger;

    public Task GoToAsync(string route) => GoToAsyncCore(route, null);

    public Task GoToAsync(string route, IDictionary<string, object> parameters) => GoToAsyncCore(route, parameters);

    private Task GoToAsyncCore(string route, IDictionary<string, object>? parameters) =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (Shell.Current is not { } shell)
            {
                _logger.LogInformation("Navigation to {Route} ignored: no window", route);
                return;
            }

            try
            {
                if (parameters != null && parameters.Count > 0)
                    await shell.GoToAsync(route, parameters);
                else
                    await shell.GoToAsync(route);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Navigation to {Route} failed", route);
            }
        });

    public Task PushModalAsync(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigationGuard.RunAsync(() => MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (Shell.Current is not { } shell)
            {
                _logger.LogInformation("Modal push ignored: no window");
                return;
            }

            try
            {
                await shell.Navigation.PushModalAsync(page);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Pushing a modal page failed");
            }
        }));
    }

    public Task GoBackAsync() =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (Shell.Current is not { } shell)
                return;

            try
            {
                if (shell.Navigation.NavigationStack.Count > 1)
                    await shell.Navigation.PopAsync();
                else
                    await shell.GoToAsync("//Library");
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Going back failed");
            }
        });
}
