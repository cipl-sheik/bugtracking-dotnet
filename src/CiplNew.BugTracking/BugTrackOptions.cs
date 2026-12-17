using Microsoft.Extensions.Configuration;

namespace CiplNew.BugTracking;

/// <summary>
/// Where and whether to send exceptions. Values come from the <c>BugTrack</c> configuration
/// section or the <c>BUGTRACK_*</c> environment variables.
/// </summary>
public sealed class BugTrackOptions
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

    /// <summary>
    /// Copies <c>BugTrack:*</c> and <c>BUGTRACK_*</c> values onto <paramref name="options"/>.
    /// A set <c>BugTrack</c> value wins over the matching environment variable.
    /// </summary>
    public static void Apply(BugTrackOptions options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection("BugTrack");

        var enabled = First(section["Enabled"], configuration["BUGTRACK_ENABLED"]);
        if (enabled != null)
            options.Enabled = !IsFalse(enabled);

        var url = First(section["Url"], configuration["BUGTRACK_URL"]);
        if (url != null)
            options.Url = url;

        var key = First(section["Key"], configuration["BUGTRACK_KEY"]);
        if (key != null)
            options.Key = key;

        var dsn = First(section["Dsn"], configuration["BUGTRACK_DSN"]);
        if (dsn != null)
            options.Dsn = dsn;

        var environment = First(
            section["Environment"],
            configuration["BUGTRACK_ENVIRONMENT"],
            configuration["ASPNETCORE_ENVIRONMENT"]);
        if (environment != null)
            options.Environment = environment;

        var release = First(section["Release"], configuration["BUGTRACK_RELEASE"]);
        if (release != null)
            options.Release = release;

        var timeout = First(section["TimeoutMs"], configuration["BUGTRACK_TIMEOUT_MS"]);
        if (timeout != null && int.TryParse(timeout, out var ms) && ms > 0)
            options.TimeoutMs = ms;

        foreach (var child in section.GetSection("Ignore").GetChildren())
        {
            if (string.IsNullOrWhiteSpace(child.Value))
                continue;

            var name = child.Value.Trim();
            if (!options.Ignore.Contains(name, StringComparer.Ordinal))
                options.Ignore.Add(name);
        }
    }

    internal static string? First(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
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
