using System.Configuration;
using System.Security.Claims;
using System.Threading;
using System.Web;
using System.Web.Hosting;

namespace CiplNew.BugTracking;

public static partial class BugTrack
{
    /// <summary>Initializes reporting from Web.config appSettings and BUGTRACK_* environment variables.</summary>
    public static void Initialize() => Initialize(null);

    /// <summary>Initializes reporting, then applies the optional programmatic overrides.</summary>
    public static void Initialize(Action<BugTrackOptions>? configure)
    {
        var options = new BugTrackOptions();
        options.ApplyClassicSettings(ConfigurationManager.AppSettings, Environment.GetEnvironmentVariable);
        configure?.Invoke(options);

        var reporter = new BugTrackReporter(options);
        var contentRoot = HostingEnvironment.ApplicationPhysicalPath;
        if (!string.IsNullOrEmpty(contentRoot))
            reporter.SetContentRoot(contentRoot!);

        Bind(reporter);
    }

    /// <summary>Reports the exception with the current request, if any. Safe to pass Server.GetLastError().</summary>
    public static void Capture(Exception? exception)
    {
        if (exception != null)
            Volatile.Read(ref _reporter)?.Report(exception, HttpContext.Current);
    }
}

public sealed partial class BugTrackOptions
{
    internal void ApplyClassicSettings(
        System.Collections.Specialized.NameValueCollection appSettings, Func<string, string?> variable)
    {
        string? Setting(string name) => appSettings["BugTrack:" + name];
        var ignored = First(Setting("Ignore"), variable("BUGTRACK_IGNORE"));
        ApplyValues(Setting, variable, ignored?.Split(',') ?? Array.Empty<string>());
    }
}

internal static class BugTrackHost
{
    internal const string Framework = "aspnet";
    internal const string FrameworkName = "ASP.NET (.NET Framework)";
    internal const string RuntimeName = "dotnet-framework";
    internal static string OsName => Environment.OSVersion.VersionString;

    internal static Exception Unwrap(Exception exception)
    {
        while (exception is HttpUnhandledException && exception.InnerException is Exception inner)
            exception = inner;

        return exception;
    }

    internal static int? StatusCode(Exception exception) => (exception as HttpException)?.GetHttpCode();
    internal static bool IsRequestAborted(HttpContext? context) => false;

    internal static RequestSnapshot? Snapshot(HttpContext? context)
    {
        if (context == null)
            return null;

        try
        {
            var request = context.Request;
            var method = request.HttpMethod;
            var url = request.Url;

            return new RequestSnapshot
            {
                Transaction = method.ToUpperInvariant() + " " + url.AbsolutePath,
                Request = new IngestRequest { Method = method, Url = url.GetLeftPart(UriPartial.Path) },
                User = RequestSnapshot.Identify(context.User as ClaimsPrincipal),
            };
        }
        catch (HttpException)
        {
            // System.Web can expose a context without a request (e.g. during startup).
            return null;
        }
    }
}
