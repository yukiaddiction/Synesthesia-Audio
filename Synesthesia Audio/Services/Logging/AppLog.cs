using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Synesthesia_Audio.Services.Logging;

/// <summary>
/// Logger source for classes the framework constructs (Android services, activity helpers, players), which cannot
/// take one by injection. Before <see cref="Initialize"/> runs it hands out framework null loggers.
/// </summary>
public static class AppLog
{
    private static ILoggerFactory? _factory;

    public static void Initialize(ILoggerFactory factory) => _factory = factory;

    public static ILogger<T> Get<T>() where T : class =>
        _factory?.CreateLogger<T>() ?? NullLogger<T>.Instance;
}
