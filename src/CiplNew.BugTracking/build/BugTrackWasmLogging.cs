using Microsoft.Extensions.Logging;

namespace CiplNew.BugTracking;

/// <summary>Reports exceptions Blazor logs instead of leaving unhandled.</summary>
public static class BugTrackLoggingExtensions
{
    public static ILoggingBuilder AddBugTracking(this ILoggingBuilder builder)
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        BugTrack.Initialize();
        builder.AddProvider(BugTrackWasmLoggerProvider.Instance);
        return builder;
    }
}

internal sealed class BugTrackWasmLoggerProvider : ILoggerProvider
{
    internal static readonly BugTrackWasmLoggerProvider Instance = new BugTrackWasmLoggerProvider();

    public ILogger CreateLogger(string categoryName) => BugTrackWasmLogger.Instance;

    public void Dispose()
    {
    }
}

internal sealed class BugTrackWasmLogger : ILogger
{
    internal static readonly BugTrackWasmLogger Instance = new BugTrackWasmLogger();

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => Empty.Instance;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter == null ? state?.ToString() : formatter(state, exception);
        if (!string.IsNullOrWhiteSpace(message))
            BugTrack.AddBreadcrumb(message!, "blazor", logLevel >= LogLevel.Error ? "error" : "info");
        if (exception != null && IsEnabled(logLevel))
            BugTrack.Capture(exception);
    }

    private sealed class Empty : IDisposable
    {
        internal static readonly Empty Instance = new Empty();

        public void Dispose()
        {
        }
    }
}
