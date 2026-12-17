using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace CiplNew.BugTracking;

/// <summary>Builds the ingest payload and POSTs it. Failures are swallowed.</summary>
public sealed class BugTrackReporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly object ReportedMarker = new();

    private readonly BugTrackOptions _options;
    private readonly HttpClient _http;
    private readonly ConditionalWeakTable<Exception, object> _reported = new();
    private string? _contentRoot;

    public BugTrackReporter(BugTrackOptions options)
        : this(options, new HttpClientHandler())
    {
    }

    internal BugTrackReporter(BugTrackOptions options, HttpMessageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(handler);
        _options = options;
        _http = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromMilliseconds(Math.Clamp(options.TimeoutMs, 100, 60_000)),
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(BugTrack.SdkName, BugTrack.Version));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    internal void SetContentRoot(string contentRoot) => _contentRoot = contentRoot;

    /// <summary>Sends one event. Never throws.</summary>
    public void Report(Exception exception, HttpContext? httpContext = null)
    {
        ArgumentNullException.ThrowIfNull(exception);

        try
        {
            ReportCore(exception, httpContext);
        }
        catch
        {
            // Reporting must not replace the original failure.
        }
    }

    private void ReportCore(Exception exception, HttpContext? httpContext)
    {
        if (!_options.Enabled || ShouldIgnore(exception, httpContext))
            return;

        var (url, key) = BugTrackEndpoint.Resolve(_options);
        if (key.Length == 0)
            return;

        try
        {
            _reported.Add(exception, ReportedMarker);
        }
        catch (ArgumentException)
        {
            return;
        }

        var payload = BugTrackPayloadBuilder.Build(exception, httpContext, _options, _contentRoot);
        var body = JsonSerializer.Serialize(payload, JsonOptions);

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-BugTrack-Key", key);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);

        using var response = _http.Send(request, CancellationToken.None);
    }

    private bool ShouldIgnore(Exception exception, HttpContext? httpContext)
    {
        if (exception is OperationCanceledException && httpContext?.RequestAborted.IsCancellationRequested == true)
            return true;

        var type = exception.GetType();
        var fullName = type.FullName ?? "";
        var name = type.Name;
        foreach (var ignored in _options.Ignore)
        {
            if (string.Equals(ignored, fullName, StringComparison.Ordinal)
                || string.Equals(ignored, name, StringComparison.Ordinal))
                return true;
        }

        return IsClientHttpError(exception);
    }

    private static bool IsClientHttpError(Exception exception)
    {
        foreach (var propertyName in new[] { "StatusCode", "Status" })
        {
            var property = exception.GetType().GetProperty(propertyName);
            if (property?.PropertyType == typeof(int) && property.GetValue(exception) is int code && code is > 0 and < 500)
                return true;
        }

        return false;
    }
}
