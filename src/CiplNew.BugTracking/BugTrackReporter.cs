using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
#if NETFRAMEWORK
using System.Web;
#else
using Microsoft.AspNetCore.Http;
#endif

namespace CiplNew.BugTracking;

/// <summary>Builds the ingest payload and POSTs it. Failures are swallowed.</summary>
public sealed class BugTrackReporter
{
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
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (handler == null)
            throw new ArgumentNullException(nameof(handler));
        _http = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromMilliseconds(Math.Min(60_000, Math.Max(100, options.TimeoutMs))),
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(BugTrack.SdkName, BugTrack.Version));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    internal void SetContentRoot(string contentRoot) => _contentRoot = contentRoot;

    /// <summary>Sends one event. Never throws.</summary>
    public void Report(Exception exception, HttpContext? httpContext = null)
    {
        if (exception == null)
            throw new ArgumentNullException(nameof(exception));

        try
        {
            ReportCore(BugTrackHost.Unwrap(exception), httpContext);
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

        var url = BugTrackEndpoint.Resolve(_options, out var key);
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

        var payload = BugTrackPayloadBuilder.Build(exception, BugTrackHost.Snapshot(httpContext), _options, _contentRoot);
        using var buffer = new MemoryStream();
        new DataContractJsonSerializer(typeof(IngestEvent)).WriteObject(buffer, payload);
        var body = Encoding.UTF8.GetString(buffer.ToArray());

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-BugTrack-Key", key);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);

#if NETFRAMEWORK
        using var response = _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
#else
        using var response = _http.Send(request, CancellationToken.None);
#endif
    }

    private bool ShouldIgnore(Exception exception, HttpContext? httpContext)
    {
        if (exception is OperationCanceledException && BugTrackHost.IsRequestAborted(httpContext))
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
        if (BugTrackHost.StatusCode(exception) is int statusCode)
            return statusCode is > 0 and < 500;

        foreach (var propertyName in new[] { "StatusCode", "Status" })
        {
            var property = exception.GetType().GetProperty(propertyName);
            if (property?.PropertyType == typeof(int) && property.GetValue(exception) is int code && code is > 0 and < 500)
                return true;
        }

        return false;
    }
}
