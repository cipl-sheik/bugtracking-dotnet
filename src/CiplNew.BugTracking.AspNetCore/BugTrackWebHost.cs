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

        const string stateKey = "CiplNew.BugTracking.RequestReportState";
        if (!(context.Items[stateKey] is RequestReportState state))
        {
            state = new RequestReportState();
            context.Items[stateKey] = state;
        }

        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in request.Query)
            query[pair.Key] = BugTrackPii.Redact(pair.Key, pair.Value.ToString());

        var headers = new List<KeyValuePair<string, string>>();
        foreach (var header in request.Headers)
            headers.Add(new KeyValuePair<string, string>(header.Key, header.Value.ToString()));

        return new RequestSnapshot
        {
            State = state,
            ReadResponseStatus = () => context.Response.StatusCode,
            Transaction = transaction,
            Request = new IngestRequest
            {
                Method = request.Method,
                Url = request.Scheme + "://" + request.Host + request.PathBase + request.Path,
                Query = query.Count > 0 ? query : null,
                Headers = BugTrackPii.FilterMap(headers, BugTrack.CurrentOptions?.SendDefaultPii == true),
            },
            User = RequestSnapshot.Identify(context.User),
            Framework = "aspnetcore",
            FrameworkName = "ASP.NET Core",
            RuntimeName = "dotnet",
            OsName = RuntimeInformation.OSDescription,
            RequestAborted = context.RequestAborted.IsCancellationRequested,
            Trace = context.Items["CiplNew.BugTracking.Transaction"] as BugTrackTransaction,
        };
    }
}
