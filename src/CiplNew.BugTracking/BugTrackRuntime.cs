using System.Threading;

namespace CiplNew.BugTracking;

public static partial class BugTrack
{
    /// <summary>Reads BUGTRACK_* environment variables and reports unhandled exceptions.</summary>
    public static void Initialize() => Initialize(null);

    /// <summary>Reads environment variables, then applies programmatic overrides.</summary>
    public static void Initialize(Action<BugTrackOptions>? configure)
    {
        var options = new BugTrackOptions();
        ApplyEnvironment(options);
        configure?.Invoke(options);
        Bind(new BugTrackReporter(options));
        AttachProcessHooks();
    }

    /// <summary>Reports one exception. During an ASP.NET Core request, the current request is included.</summary>
    public static void Capture(Exception? exception)
    {
        if (exception == null)
            return;

        Volatile.Read(ref _reporter)?.Report(exception, Current.Value);
    }

    internal static void ReportCaptured(Exception exception, RequestSnapshot? snapshot)
    {
        if (exception == null)
            return;

        var reporter = Volatile.Read(ref _reporter);
        if (reporter == null)
        {
            BugTrackLog.Write("exception observed before capture was registered: " + exception.GetType().Name);
            return;
        }

        reporter.Report(exception, snapshot);
    }

    internal static void ReportStatus(int status, RequestSnapshot? snapshot)
    {
        Volatile.Read(ref _reporter)?.ReportStatus(status, snapshot);
    }
}

internal static class BugTrackHost
{
    internal const string Framework = "dotnet";
    internal const string FrameworkName = ".NET";
    internal const string RuntimeName = "dotnet";
    internal static string OsName => System.Runtime.InteropServices.RuntimeInformation.OSDescription;
    internal static Exception Unwrap(Exception exception) => exception;
    internal static int? StatusCode(Exception exception) => null;
}
