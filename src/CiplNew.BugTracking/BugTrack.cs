using System.Threading;

namespace CiplNew.BugTracking;

/// <summary>Reporting entry point for every supported runtime.</summary>
public static partial class BugTrack
{
    internal const string SdkName = "bugtrack-dotnet";

    private static BugTrackReporter? _reporter;
    private static int _hooksAttached;

    internal static int MaxBreadcrumbs = 50;

#if !NETFRAMEWORK
    internal static readonly AsyncLocal<RequestSnapshot?> Current = new AsyncLocal<RequestSnapshot?>();
#endif

    internal static string Version { get; } =
        typeof(BugTrack).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    internal static bool IsReady => Volatile.Read(ref _reporter) != null;

    internal static BugTrackOptions? CurrentOptions => Volatile.Read(ref _reporter)?.Options;

    /// <summary>The last event id queued by this process, if any.</summary>
    public static string? LastEventId => Volatile.Read(ref _reporter)?.LastEventId;

    internal static void Bind(BugTrackReporter reporter)
    {
        var previous = Interlocked.Exchange(ref _reporter, reporter);
        previous?.Dispose();
        BugTrackLog.Write("capture registered");
        BugTrackHttpInstrumentation.Subscribe();
    }

    internal static void AttachProcessHooks()
    {
        if (Interlocked.Exchange(ref _hooksAttached, 1) != 0)
            return;

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
                Capture(exception);
            Flush();
        };
        TaskScheduler.UnobservedTaskException += (_, args) => Capture(args.Exception);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Flush();
        AppDomain.CurrentDomain.DomainUnload += (_, _) => Flush();
    }

    /// <summary>Adds a breadcrumb to the current scope.</summary>
    public static void AddBreadcrumb(string message, string category = "default", string level = "info", Dictionary<string, string>? data = null) =>
        BugTrackScopeStore.Current.AddBreadcrumb(message, category, level, data);

    /// <summary>Sets a tag on the current scope.</summary>
    public static void SetTag(string key, string value) => BugTrackScopeStore.Current.SetTag(key, value);

    /// <summary>Removes a tag from the current scope.</summary>
    public static void UnsetTag(string key) => BugTrackScopeStore.Current.UnsetTag(key);

    /// <summary>Sets the user on the current scope.</summary>
    public static void SetUser(BugTrackUser? user) => BugTrackScopeStore.Current.User = user;

    /// <summary>Updates the current scope.</summary>
    public static void ConfigureScope(Action<BugTrackScope> configure)
    {
        if (configure == null)
            throw new ArgumentNullException(nameof(configure));
        configure(BugTrackScopeStore.Current);
    }

    /// <summary>Pushes a copy of the current scope until the returned token is disposed.</summary>
    public static IDisposable PushScope() => BugTrackScopeStore.Push();

    /// <summary>Starts a transaction and makes it current on this scope.</summary>
    public static BugTrackTransaction StartTransaction(string name, string operation)
    {
        var transaction = new BugTrackTransaction(name, operation);
        BugTrackScopeStore.Current.Transaction = transaction;
        return transaction;
    }

    /// <summary>The transaction on the current scope, if any.</summary>
    public static BugTrackTransaction? CurrentTransaction => BugTrackScopeStore.Current.Transaction;

    /// <summary>Reports a message as an event.</summary>
    public static void CaptureMessage(string message, string level = "info")
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
#if !NETFRAMEWORK
        Volatile.Read(ref _reporter)?.ReportMessage(message, level, Current.Value);
#else
        RequestSnapshot? snapshot = null;
        try
        {
            snapshot = BugTrackHost.Snapshot(System.Web.HttpContext.Current);
        }
        catch (System.Web.HttpException)
        {
        }

        Volatile.Read(ref _reporter)?.ReportMessage(message, level, snapshot);
#endif
    }

    /// <summary>Waits for queued events to be posted.</summary>
    public static bool Flush() => Flush(TimeSpan.FromMilliseconds(Volatile.Read(ref _reporter)?.Options.FlushTimeoutMs ?? 2000));

    /// <summary>Waits for queued events to be posted.</summary>
    public static bool Flush(TimeSpan timeout) =>
        Volatile.Read(ref _reporter)?.Flush(timeout) ?? true;

    /// <summary>Stops reporting after flushing.</summary>
    public static void Close()
    {
        var reporter = Interlocked.Exchange(ref _reporter, null);
        reporter?.Dispose();
    }

    internal static void CaptureTransaction(BugTrackTransaction transaction)
    {
        var reporter = Volatile.Read(ref _reporter);
        if (reporter == null)
            return;
        var rate = reporter.Options.TracesSampleRate;
        if (rate <= 0)
            return;
        if (rate < 1 && new Random().NextDouble() > rate)
            return;
        reporter.ReportTransaction(transaction);
    }

    internal static void CaptureTransactionForced(BugTrackTransaction transaction)
    {
        Volatile.Read(ref _reporter)?.ReportTransaction(transaction);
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
