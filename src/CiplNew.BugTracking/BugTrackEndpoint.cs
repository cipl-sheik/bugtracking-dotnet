namespace CiplNew.BugTracking;

internal static class BugTrackEndpoint
{
    public const string DefaultUrl = "https://appradar.colanapps.in/api/v1/ingest";

    public static string Resolve(BugTrackOptions options, out string key)
    {
        var url = (options.Url ?? "").Trim().TrimEnd('/');
        key = (options.Key ?? "").Trim();
        var dsn = (options.Dsn ?? "").Trim();

        if (dsn.Length > 0 && Uri.TryCreate(dsn, UriKind.Absolute, out var uri))
        {
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var user = uri.UserInfo;
                var colon = user.IndexOf(':');
                if (colon >= 0)
                    user = user.Substring(0, colon);

                if (user.Length > 0)
                    key = Uri.UnescapeDataString(user);
            }

            if (url.Length == 0 && !string.IsNullOrEmpty(uri.Host))
            {
                var port = uri.IsDefaultPort ? "" : ":" + uri.Port;
                url = $"{uri.Scheme}://{uri.Host}{port}/api/v1/ingest";
            }
        }

        if (url.Length == 0)
            url = DefaultUrl;
        else if (url.IndexOf("/api/", StringComparison.OrdinalIgnoreCase) < 0)
            url += "/api/v1/ingest";

        return url;
    }

    public static string BatchUrl(string ingestUrl)
    {
        var url = (ingestUrl ?? "").TrimEnd('/');
        if (url.EndsWith("/ingest", StringComparison.OrdinalIgnoreCase))
            return url + "/batch";
        return url + "/api/v1/ingest/batch";
    }

    public static string PerformanceUrl(string ingestUrl)
    {
        var url = (ingestUrl ?? "").TrimEnd('/');
        var marker = url.IndexOf("/api/v1/", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
            return url.Substring(0, marker) + "/api/v1/performance/transactions";
        return url + "/api/v1/performance/transactions";
    }

    public static string CronUrl(string ingestUrl, string token, string kind)
    {
        var url = (ingestUrl ?? "").TrimEnd('/');
        var marker = url.IndexOf("/api/v1/", StringComparison.OrdinalIgnoreCase);
        var root = marker >= 0 ? url.Substring(0, marker) : url;
        var path = root + "/api/v1/cron/" + Uri.EscapeDataString(token ?? "");
        if (string.Equals(kind, "start", StringComparison.OrdinalIgnoreCase))
            return path + "/start";
        if (string.Equals(kind, "fail", StringComparison.OrdinalIgnoreCase))
            return path + "/fail";
        return path;
    }
}
