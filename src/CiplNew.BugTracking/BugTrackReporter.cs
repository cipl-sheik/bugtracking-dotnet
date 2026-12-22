using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
namespace CiplNew.BugTracking;

/// <summary>Builds the ingest payload and POSTs it. Failures are swallowed.</summary>
public sealed class BugTrackReporter
{
    private static readonly object ReportedMarker = new();
    private static readonly ConditionalWeakTable<Exception, object> Reported = new();

    private readonly BugTrackOptions _options;
    private readonly HttpClient _http;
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
    internal void Report(Exception exception, RequestSnapshot? snapshot = null)
    {
        if (exception == null)
            throw new ArgumentNullException(nameof(exception));

        try
        {
            ReportCore(BugTrackHost.Unwrap(exception), snapshot);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("reporting failed: " + ex.GetType().Name);
        }
    }

    private void ReportCore(Exception exception, RequestSnapshot? snapshot)
    {
        BugTrackLog.Write("exception observed: " + exception.GetType().FullName);

        if (!_options.Enabled)
        {
            BugTrackLog.Write("reporting skipped: disabled");
            return;
        }

        if (snapshot?.State != null)
            snapshot.State.ExceptionObserved = true;

        if (ShouldIgnore(exception, snapshot))
        {
            BugTrackLog.Write("reporting skipped: ignored " + exception.GetType().Name);
            return;
        }

        var url = BugTrackEndpoint.Resolve(_options, out var key);
        if (key.Length == 0)
        {
            BugTrackLog.Write("reporting skipped: project key is empty");
            return;
        }

        try
        {
            Reported.Add(exception, ReportedMarker);
        }
        catch (ArgumentException)
        {
            BugTrackLog.Write("exception already reported: " + exception.GetType().Name);
            return;
        }

        var payload = BugTrackPayloadBuilder.Build(exception, snapshot, _options, _contentRoot);
        using var buffer = new MemoryStream();
        new DataContractJsonSerializer(typeof(IngestEvent)).WriteObject(buffer, payload);
        var body = Encoding.UTF8.GetString(buffer.ToArray());

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-BugTrack-Key", key);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);

#if NET5_0_OR_GREATER
        using var response = _http.Send(request, CancellationToken.None);
#else
        using var response = _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
#endif
        BugTrackLog.Write("ingest response: " + (int)response.StatusCode);
    }

    private bool ShouldIgnore(Exception exception, RequestSnapshot? snapshot)
    {
        if (exception is OperationCanceledException && snapshot?.RequestAborted == true)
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

        return false;
    }

    /// <summary>Reports an HTTP error response that completed without an exception.</summary>
    internal void ReportStatus(int status, RequestSnapshot? snapshot)
    {
        if (!_options.Enabled || status < 400 || status > 599)
            return;

        var url = BugTrackEndpoint.Resolve(_options, out var key);
        if (key.Length == 0)
            return;

        try
        {
            var reason = StatusText(status);
            var exception = new HttpStatusException("HTTP " + status + (reason.Length == 0 ? "" : " " + reason));
            var payload = BugTrackPayloadBuilder.Build(exception, snapshot, _options, _contentRoot);
            payload.Exception!.Type = "HTTP " + status;
            payload.Response = new IngestResponse { Status = status };
            payload.Level = status >= 500 ? "error" : "warning";

            using var buffer = new MemoryStream();
            new DataContractJsonSerializer(typeof(IngestEvent)).WriteObject(buffer, payload);
            var body = Encoding.UTF8.GetString(buffer.ToArray());

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.TryAddWithoutValidation("X-BugTrack-Key", key);
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
#if NET5_0_OR_GREATER
            using var response = _http.Send(request, CancellationToken.None);
#else
            using var response = _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
#endif
            BugTrackLog.Write("ingest response: " + (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("status reporting failed: " + ex.GetType().Name);
        }
    }

    private static string StatusText(int status)
    {
        switch (status)
        {
            case 400: return "Bad Request";
            case 401: return "Unauthorized";
            case 403: return "Forbidden";
            case 404: return "Not Found";
            case 405: return "Method Not Allowed";
            case 408: return "Request Timeout";
            case 409: return "Conflict";
            case 422: return "Unprocessable Entity";
            case 429: return "Too Many Requests";
            case 500: return "Internal Server Error";
            case 501: return "Not Implemented";
            case 502: return "Bad Gateway";
            case 503: return "Service Unavailable";
            case 504: return "Gateway Timeout";
            default: return "";
        }
    }

    private sealed class HttpStatusException : Exception
    {
        internal HttpStatusException(string message) : base(message)
        {
        }
    }
}
