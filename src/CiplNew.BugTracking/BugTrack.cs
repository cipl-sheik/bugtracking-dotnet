using Microsoft.AspNetCore.Http;

namespace CiplNew.BugTracking;

/// <summary>Manual reporting for exceptions caught by application code.</summary>
public static class BugTrack
{
    internal const string SdkName = "bugtrack-dotnet";

    private static BugTrackReporter? _reporter;

    internal static string Version { get; } =
        typeof(BugTrack).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    internal static void Bind(BugTrackReporter reporter) => _reporter = reporter;

    /// <summary>
    /// Sends <paramref name="exception"/> when reporting is enabled.
    /// The same exception instance is only sent once.
    /// Does nothing until <c>AddBugTracking</c> and <c>UseBugTracking</c> have run.
    /// </summary>
    public static void Capture(Exception exception, HttpContext? httpContext = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        _reporter?.Report(exception, httpContext);
    }
}
