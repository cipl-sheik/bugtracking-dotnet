namespace CiplNew.BugTracking;

internal static class BugTrackEndpoint
{
    public const string DefaultUrl = "https://appradar.colanapps.in/api/v1/ingest";

    public static (string Url, string Key) Resolve(BugTrackOptions options)
    {
        var url = (options.Url ?? "").Trim().TrimEnd('/');
        var key = (options.Key ?? "").Trim();
        var dsn = (options.Dsn ?? "").Trim();

        if (dsn.Length > 0 && Uri.TryCreate(dsn, UriKind.Absolute, out var uri))
        {
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var user = uri.UserInfo;
                var colon = user.IndexOf(':');
                if (colon >= 0)
                    user = user[..colon];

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

        return (url, key);
    }
}
