#nullable disable
using Microsoft.Extensions.Logging;

namespace CiplNew.BugTracking;

internal sealed class BugTrackLoggerProvider : ILoggerProvider
{
    internal static readonly BugTrackLoggerProvider Instance = new BugTrackLoggerProvider();

    public ILogger CreateLogger(string categoryName) => new BugTrackErrorLogger(categoryName);

    public void Dispose()
    {
    }

    internal sealed class BugTrackErrorLogger : ILogger
    {
        internal static readonly BugTrackErrorLogger Instance = new BugTrackErrorLogger("BugTrack");
        private readonly string _category;

        internal BugTrackErrorLogger(string category)
        {
            _category = category ?? "";
        }

        public IDisposable BeginScope<TState>(TState state) => Empty.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            if (_category.StartsWith("CiplNew.BugTracking", StringComparison.Ordinal)
                || _category.StartsWith("System.Net.Http", StringComparison.Ordinal))
                return;

            var message = formatter == null ? state?.ToString() : formatter(state, exception);
            if (!string.IsNullOrWhiteSpace(message))
                BugTrack.AddBreadcrumb(message, _category, LevelName(logLevel));

            if (exception != null && logLevel >= LogLevel.Error)
                BugTrack.ReportCaptured(exception, BugTrack.Current.Value);
            else if (exception == null && logLevel >= LogLevel.Error && !string.IsNullOrWhiteSpace(message))
                BugTrack.CaptureMessage(message, "error");
        }

        private static string LevelName(LogLevel logLevel)
        {
            switch (logLevel)
            {
                case LogLevel.Critical: return "fatal";
                case LogLevel.Error: return "error";
                case LogLevel.Warning: return "warning";
                case LogLevel.Debug:
                case LogLevel.Trace: return "debug";
                default: return "info";
            }
        }

        private sealed class Empty : IDisposable
        {
            internal static readonly Empty Instance = new Empty();

            public void Dispose()
            {
            }
        }
    }
}
