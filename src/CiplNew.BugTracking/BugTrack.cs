using System.Threading;

namespace CiplNew.BugTracking;

/// <summary>Reporting entry point for every supported runtime.</summary>
public static partial class BugTrack
{
    internal const string SdkName = "bugtrack-dotnet";

    private static BugTrackReporter? _reporter;
    private static int _hooksAttached;

#if !NETFRAMEWORK
    internal static readonly AsyncLocal<RequestSnapshot?> Current = new AsyncLocal<RequestSnapshot?>();
#endif

    internal static string Version { get; } =
        typeof(BugTrack).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    internal static bool IsReady => Volatile.Read(ref _reporter) != null;

    internal static void Bind(BugTrackReporter reporter)
    {
        Volatile.Write(ref _reporter, reporter);
        BugTrackLog.Write("capture registered");
    }

    internal static void AttachProcessHooks()
    {
        if (Interlocked.Exchange(ref _hooksAttached, 1) != 0)
            return;

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
                Capture(exception);
        };
        TaskScheduler.UnobservedTaskException += (_, args) => Capture(args.Exception);
    }

    internal static void ApplyEnvironment(BugTrackOptions options)
    {
        var ignored = Environment.GetEnvironmentVariable("BUGTRACK_IGNORE");
        options.ApplyValues(
            _ => null,
            Environment.GetEnvironmentVariable,
            string.IsNullOrWhiteSpace(ignored) ? new string[0] : ignored.Split(','),
            FirstEnvironment("BUGTRACK_ENVIRONMENT", "DOTNET_ENVIRONMENT", "ASPNETCORE_ENVIRONMENT"));
    }

    private static string? FirstEnvironment(params string[] names)
    {
        foreach (var name in names)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }
}
