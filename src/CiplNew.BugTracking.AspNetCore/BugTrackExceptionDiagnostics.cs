using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace CiplNew.BugTracking;

/// <summary>Starts ASP.NET Core integration that must run even when no middleware is on the pipeline yet.</summary>
public static class BugTrackAspNetCore
{
    public static void Start() => BugTrackExceptionDiagnostics.Subscribe();
}

/// <summary>
/// Observes exceptions ASP.NET Core handles itself, including the developer exception page
/// and UseExceptionHandler, which do not always rethrow to the outer middleware.
/// </summary>
internal static class BugTrackExceptionDiagnostics
{
    private static int _subscribed;

    internal static void Subscribe()
    {
        if (Interlocked.Exchange(ref _subscribed, 1) != 0)
            return;

        try
        {
            DiagnosticListener.AllListeners.Subscribe(new ListenerObserver());
            BugTrackLog.Write("exception diagnostics subscribed");
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _subscribed, 0);
            BugTrackLog.Write("exception diagnostics failed: " + ex.GetType().Name);
        }
    }

    internal static void OnEvent(string? name, object? payload)
    {
        if (payload == null || !IsExceptionEvent(name))
            return;

        Exception? exception;
        HttpContext? context;
        try
        {
            exception = Find<Exception>(payload, "exception");
            context = Find<HttpContext>(payload, "httpContext");
        }
        catch
        {
            return;
        }

        if (exception == null)
            return;

        RequestSnapshot? snapshot = null;
        try
        {
            snapshot = context != null ? BugTrackWebHost.Snapshot(context) : BugTrack.Current.Value;
        }
        catch
        {
        }

        BugTrack.ReportCaptured(exception, snapshot);
    }

    private static bool IsExceptionEvent(string? name) =>
        name == "Microsoft.AspNetCore.Diagnostics.HandledException"
        || name == "Microsoft.AspNetCore.Diagnostics.UnhandledException"
        || name == "Microsoft.AspNetCore.Hosting.UnhandledException";

    private static T? Find<T>(object payload, string name) where T : class
    {
        foreach (var property in payload.GetType().GetProperties())
        {
            if (!property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                continue;

            if (property.GetValue(payload) is T value)
                return value;
        }

        return null;
    }

    private sealed class ListenerObserver : IObserver<DiagnosticListener>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(DiagnosticListener value)
        {
            if (value == null || value.Name.IndexOf("Microsoft.AspNetCore", StringComparison.Ordinal) < 0)
                return;

            value.Subscribe(new EventObserver());
        }
    }

    private sealed class EventObserver : IObserver<KeyValuePair<string, object?>>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            try
            {
                OnEvent(value.Key, value.Value);
            }
            catch
            {
            }
        }
    }
}
