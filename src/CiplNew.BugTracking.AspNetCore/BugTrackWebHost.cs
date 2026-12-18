using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
#if NETCOREAPP3_0_OR_GREATER
using Microsoft.AspNetCore.Routing;
#endif

namespace CiplNew.BugTracking;

internal static class BugTrackWebHost
{
    internal static RequestSnapshot? Snapshot(HttpContext? context)
    {
        if (context == null)
            return null;

        var request = context.Request;
        var method = request.Method ?? "";
        var path = (request.PathBase + request.Path).ToString().TrimStart('/');
        string? routePattern = null;
#if NETCOREAPP3_0_OR_GREATER
        routePattern = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
#endif
        var transaction = !string.IsNullOrEmpty(routePattern)
            ? method.ToUpperInvariant() + " /" + routePattern!.TrimStart('/')
            : path.Length == 0 ? method.ToUpperInvariant() : method.ToUpperInvariant() + " /" + path;

        return new RequestSnapshot
        {
            Transaction = transaction,
            Request = new IngestRequest
            {
                Method = request.Method,
                Url = request.Scheme + "://" + request.Host + request.PathBase + request.Path,
            },
            User = RequestSnapshot.Identify(context.User),
            Framework = "aspnetcore",
            FrameworkName = "ASP.NET Core",
            RuntimeName = "dotnet",
            OsName = RuntimeInformation.OSDescription,
            RequestAborted = context.RequestAborted.IsCancellationRequested,
        };
    }
}
