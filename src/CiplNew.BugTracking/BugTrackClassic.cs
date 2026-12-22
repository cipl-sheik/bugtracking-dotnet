using System.Configuration;
using System.Security.Claims;
using System.Threading;
using System.Web;
using System.Web.Hosting;

[assembly: PreApplicationStartMethod(typeof(CiplNew.BugTracking.BugTrackModuleRegistration), "Register")]

namespace CiplNew.BugTracking;

public static partial class BugTrack
{
    /// <summary>Initializes reporting from Web.config appSettings and BUGTRACK_* environment variables.</summary>
    public static void Initialize() => Initialize(null);

    /// <summary>Initializes reporting, then applies the optional programmatic overrides.</summary>
    public static void Initialize(Action<BugTrackOptions>? configure)
    {
        var options = new BugTrackOptions();
        ApplyEnvironment(options);
        options.ApplyClassicSettings(ConfigurationManager.AppSettings, Environment.GetEnvironmentVariable);
        configure?.Invoke(options);

        var reporter = new BugTrackReporter(options);
        var contentRoot = HostingEnvironment.ApplicationPhysicalPath;
        if (!string.IsNullOrEmpty(contentRoot))
            reporter.SetContentRoot(contentRoot!);

        Bind(reporter);
        AttachProcessHooks();
    }

    /// <summary>Reports the exception with the current request, if any. Safe to pass Server.GetLastError().</summary>
    public static void Capture(Exception? exception)
    {
        if (exception == null)
            return;

        RequestSnapshot? snapshot = null;
        try
        {
            snapshot = BugTrackHost.Snapshot(HttpContext.Current);
        }
        catch (HttpException)
        {
        }

        Volatile.Read(ref _reporter)?.Report(exception, snapshot);
    }

    internal static void ReportStatus(int status, RequestSnapshot? snapshot)
    {
        Volatile.Read(ref _reporter)?.ReportStatus(status, snapshot);
    }
}

/// <summary>Registers the HTTP module when ASP.NET loads this assembly from Bin.</summary>
public static class BugTrackModuleRegistration
{
    public static void Register()
    {
        try
        {
            HttpApplication.RegisterModule(typeof(BugTrackHttpModule));
        }
        catch (Exception)
        {
            // ASP.NET invokes this once. Ignore hosts that reject a second registration.
        }
    }
}

/// <summary>Reports Application.Error without a Global.asax handler.</summary>
public sealed class BugTrackHttpModule : IHttpModule
{
    public void Init(HttpApplication application)
    {
        BugTrack.Initialize();
        application.Error += (_, __) => BugTrack.Capture(application.Server.GetLastError());
        application.EndRequest += (_, __) =>
        {
            try
            {
                var context = application.Context;
                if (context == null)
                    return;
                var status = context.Response.StatusCode;
                var snapshot = BugTrackHost.Snapshot(context);
                if (snapshot?.State?.ExceptionObserved == true || context.Server.GetLastError() != null)
                    return;
                if (status >= 400 && status <= 599)
                    BugTrack.ReportStatus(status, snapshot);
            }
            catch (Exception)
            {
            }
        };
    }

    public void Dispose()
    {
    }
}

public sealed partial class BugTrackOptions
{
    internal void ApplyClassicSettings(
        System.Collections.Specialized.NameValueCollection appSettings, Func<string, string?> variable)
    {
        string? Setting(string name) => appSettings["BugTrack:" + name];
        var ignored = First(Setting("Ignore"), variable("BUGTRACK_IGNORE")) ?? "";
        ApplyValues(Setting, variable, ignored.Length == 0 ? new string[0] : ignored.Split(','));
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

    internal static RequestSnapshot? Snapshot(HttpContext? context)
    {
        if (context == null)
            return null;

        try
        {
            var request = context.Request;
            var method = request.HttpMethod;
            var url = request.Url;

            const string stateKey = "CiplNew.BugTracking.RequestReportState";
            if (!(context.Items[stateKey] is RequestReportState state))
            {
                state = new RequestReportState();
                context.Items[stateKey] = state;
            }

            return new RequestSnapshot
            {
                State = state,
                ReadResponseStatus = () => context.Response.StatusCode,
                Transaction = method.ToUpperInvariant() + " " + url.AbsolutePath,
                Request = new IngestRequest { Method = method, Url = url.GetLeftPart(UriPartial.Path) },
                User = RequestSnapshot.Identify(context.User as ClaimsPrincipal),
                Framework = Framework,
                FrameworkName = FrameworkName,
                RuntimeName = RuntimeName,
                OsName = OsName,
            };
        }
        catch (HttpException)
        {
            // System.Web can expose a context without a request (e.g. during startup).
            return null;
        }
    }
}
