using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace CiplNew.BugTracking;

public static partial class BugTrack
{
    /// <summary>
    /// Reports an exception once. Does nothing until the reporting middleware is initialized.
    /// </summary>
    public static void Capture(Exception exception, HttpContext? httpContext = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Volatile.Read(ref _reporter)?.Report(exception, httpContext);
    }
}

public sealed partial class BugTrackOptions
{
    /// <summary>
    /// Copies <c>BugTrack:*</c> and <c>BUGTRACK_*</c> values onto <paramref name="options"/>.
    /// A set <c>BugTrack</c> value wins over the matching environment variable.
    /// </summary>
    public static void Apply(BugTrackOptions options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection("BugTrack");
        options.ApplyValues(name => section[name], name => configuration[name],
            section.GetSection("Ignore").GetChildren().Select(child => child.Value),
            configuration["ASPNETCORE_ENVIRONMENT"]);
    }
}

internal static class BugTrackHost
{
    internal const string Framework = "aspnetcore";
    internal const string FrameworkName = "ASP.NET Core";
    internal const string RuntimeName = "dotnet";
    internal static string OsName => RuntimeInformation.OSDescription;

    internal static Exception Unwrap(Exception exception) => exception;
    internal static int? StatusCode(Exception exception) => null;
    internal static bool IsRequestAborted(HttpContext? context) =>
        context?.RequestAborted.IsCancellationRequested == true;

    internal static RequestSnapshot? Snapshot(HttpContext? context)
    {
        if (context == null)
            return null;

        var request = context.Request;
        var method = request.Method.ToUpperInvariant();
        var path = (request.PathBase + request.Path).ToString().TrimStart('/');
        var routePattern = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        var transaction = !string.IsNullOrEmpty(routePattern)
            ? method + " /" + routePattern.TrimStart('/')
            : path.Length == 0 ? method : method + " /" + path;

        return new RequestSnapshot
        {
            Transaction = transaction,
            Request = new IngestRequest
            {
                Method = request.Method,
                Url = $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}",
            },
            User = RequestSnapshot.Identify(context.User),
        };
    }
}
