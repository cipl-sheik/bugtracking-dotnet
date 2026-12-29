namespace CiplNew.BugTracking;

/// <summary>
/// Where and whether to send exceptions. Values come from the <c>BugTrack</c> configuration
/// section or the <c>BUGTRACK_*</c> environment variables.
/// </summary>
public sealed partial class BugTrackOptions
{
    /// <summary>When false, exceptions are handled by the app and nothing is sent.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Ingest URL. A host without <c>/api/</c> gets <c>/api/v1/ingest</c> appended.
    /// Empty uses <c>https://appradar.colanapps.in/api/v1/ingest</c>.
    /// </summary>
    public string? Url { get; set; }

    /// <summary>Full project API key (<c>btk_&lt;prefix&gt;_&lt;secret&gt;</c>). The prefix alone is not a credential.</summary>
    public string? Key { get; set; }

    /// <summary>
    /// Optional DSN <c>http://&lt;project-key&gt;@host:port/1</c>. When the userinfo is set, it supplies the API key.
    /// </summary>
    public string? Dsn { get; set; }

    /// <summary>Stored on the event. Empty falls back to production.</summary>
    public string Environment { get; set; } = "";

    /// <summary>Optional release name. AppRadar links it when that release already exists on the project.</summary>
    public string? Release { get; set; }

    /// <summary>HTTP timeout for the ingest POST, in milliseconds.</summary>
    public int TimeoutMs { get; set; } = 3000;

    /// <summary>Exception full names or short names that should not be reported.</summary>
    public List<string> Ignore { get; set; } = new();

    /// <summary>Maximum breadcrumbs kept on a scope.</summary>
    public int MaxBreadcrumbs { get; set; } = 50;

    /// <summary>When true, Capture returns after the event is queued instead of waiting for ingest.</summary>
    public bool BackgroundSend { get; set; } = true;

    /// <summary>Fraction of transactions to record, from 0 to 1. Zero disables tracing.</summary>
    public double TracesSampleRate { get; set; }

    /// <summary>When true, cookie and authorization headers may be included after redaction.</summary>
    public bool SendDefaultPii { get; set; }

    /// <summary>How long Flush waits for the queue, in milliseconds.</summary>
    public int FlushTimeoutMs { get; set; } = 2000;

    internal void ApplyValues(
        Func<string, string?> setting,
        Func<string, string?> variable,
        IEnumerable<string?> ignore,
        string? defaultEnvironment = null)
    {
        var enabled = First(setting("Enabled"), variable("BUGTRACK_ENABLED"));
        if (enabled != null)
            Enabled = !IsFalse(enabled);

        var url = First(setting("Url"), variable("BUGTRACK_URL"));
        if (url != null)
            Url = url;

        var key = First(setting("Key"), variable("BUGTRACK_KEY"));
        if (key != null)
            Key = key;

        var dsn = First(setting("Dsn"), variable("BUGTRACK_DSN"));
        if (dsn != null)
            Dsn = dsn;

        var environment = First(setting("Environment"), variable("BUGTRACK_ENVIRONMENT"), defaultEnvironment);
        if (environment != null)
            Environment = environment;

        var release = First(setting("Release"), variable("BUGTRACK_RELEASE"));
        if (release != null)
            Release = release;

        var timeout = First(setting("TimeoutMs"), variable("BUGTRACK_TIMEOUT_MS"));
        if (timeout != null && int.TryParse(timeout, out var ms) && ms > 0)
            TimeoutMs = ms;

        var breadcrumbs = First(setting("MaxBreadcrumbs"), variable("BUGTRACK_MAX_BREADCRUMBS"));
        if (breadcrumbs != null && int.TryParse(breadcrumbs, out var maxCrumbs) && maxCrumbs > 0)
            MaxBreadcrumbs = Math.Min(100, maxCrumbs);

        var background = First(setting("BackgroundSend"), variable("BUGTRACK_BACKGROUND_SEND"));
        if (background != null)
            BackgroundSend = !IsFalse(background);

        var traces = First(setting("TracesSampleRate"), variable("BUGTRACK_TRACES_SAMPLE_RATE"));
        if (traces != null && double.TryParse(traces, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate))
            TracesSampleRate = Math.Max(0, Math.Min(1, rate));

        var pii = First(setting("SendDefaultPii"), variable("BUGTRACK_SEND_DEFAULT_PII"));
        if (pii != null)
            SendDefaultPii = !IsFalse(pii);

        var flush = First(setting("FlushTimeoutMs"), variable("BUGTRACK_FLUSH_TIMEOUT_MS"));
        if (flush != null && int.TryParse(flush, out var flushMs) && flushMs > 0)
            FlushTimeoutMs = flushMs;

        foreach (var value in ignore)
        {
            if (value is null || string.IsNullOrWhiteSpace(value))
                continue;

            var name = value.Trim();
            if (!Ignore.Contains(name, StringComparer.Ordinal))
                Ignore.Add(name);
        }
    }

    internal static string? First(params string?[] values)
    {
        foreach (var value in values)
        {
            if (value != null && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
    }

    private static bool IsFalse(string value)
    {
        return value.Equals("false", StringComparison.OrdinalIgnoreCase)
            || value.Equals("0", StringComparison.OrdinalIgnoreCase)
            || value.Equals("no", StringComparison.OrdinalIgnoreCase)
            || value.Equals("off", StringComparison.OrdinalIgnoreCase);
    }
}
