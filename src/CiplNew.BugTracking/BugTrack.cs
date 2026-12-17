using System.Threading;

namespace CiplNew.BugTracking;

/// <summary>Manual reporting for exceptions caught by application code.</summary>
public static partial class BugTrack
{
    internal const string SdkName = "bugtrack-dotnet";

    private static BugTrackReporter? _reporter;

    internal static string Version { get; } =
        typeof(BugTrack).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    internal static void Bind(BugTrackReporter reporter) => Volatile.Write(ref _reporter, reporter);
}
