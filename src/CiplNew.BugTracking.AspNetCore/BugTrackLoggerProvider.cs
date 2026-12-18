#nullable disable
using Microsoft.Extensions.Logging;

namespace CiplNew.BugTracking;

internal sealed class BugTrackLoggerProvider : ILoggerProvider
{
    internal static readonly BugTrackLoggerProvider Instance = new BugTrackLoggerProvider();

    public ILogger CreateLogger(string categoryName) => BugTrackErrorLogger.Instance;

    public void Dispose()
    {
    }

    internal sealed class BugTrackErrorLogger : ILogger
    {
        internal static readonly BugTrackErrorLogger Instance = new BugTrackErrorLogger();

        public IDisposable BeginScope<TState>(TState state) => Empty.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (exception != null && IsEnabled(logLevel))
                BugTrack.ReportCaptured(exception, BugTrack.Current.Value);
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
