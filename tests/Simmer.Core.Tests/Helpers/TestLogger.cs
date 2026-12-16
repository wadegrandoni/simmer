using Serilog;
using Serilog.Events;

namespace Simmer.Core.Tests.Helpers;

/// <summary>
/// Provides test logger instances.
/// </summary>
public static class TestLogger
{
    /// <summary>
    /// Creates a null logger that discards all output.
    /// </summary>
    public static ILogger CreateNull() =>
        new LoggerConfiguration()
            .MinimumLevel.Fatal()
            .CreateLogger();

    /// <summary>
    /// Creates a logger that writes to console (useful for debugging tests).
    /// </summary>
    public static ILogger CreateConsole() =>
        new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .CreateLogger();
}
