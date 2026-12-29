using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;

namespace CiplNew.BugTracking;

/// <summary>Builds the ingest payload and POSTs it. Failures are swallowed.</summary>
public sealed class BugTrackReporter : IDisposable
{
    private static readonly object ReportedMarker = new();
    private static readonly ConditionalWeakTable<Exception, object> Reported = new();

    private readonly BugTrackOptions _options;
    private readonly HttpClient _http;
    private readonly BugTrackQueue _queue;
    private readonly List<string> _batch = new();
    private readonly object _batchGate = new();
    private string? _contentRoot;
    private string? _lastEventId;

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
        _queue = new BugTrackQueue();
        BugTrack.MaxBreadcrumbs = Math.Max(1, options.MaxBreadcrumbs);
    }

    internal BugTrackOptions Options => _options;

    internal string? LastEventId => Volatile.Read(ref _lastEventId);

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

    internal void ReportMessage(string message, string level, RequestSnapshot? snapshot = null)
    {
        if (string.IsNullOrWhiteSpace(message) || !_options.Enabled)
            return;

        var url = BugTrackEndpoint.Resolve(_options, out var key);
        if (key.Length == 0)
            return;

        try
        {
            var payload = BugTrackPayloadBuilder.BuildMessage(message, level, snapshot, _options);
            EnqueueEvent(payload, url, key);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("message reporting failed: " + ex.GetType().Name);
        }
    }

    internal void ReportTransaction(BugTrackTransaction transaction)
    {
        if (transaction == null || !_options.Enabled)
            return;

        var ingest = BugTrackEndpoint.Resolve(_options, out var key);
        if (key.Length == 0)
            return;

        var url = BugTrackEndpoint.PerformanceUrl(ingest);
        var body = BugTrackJson.Serialize(transaction.ToPayload(_options));
        Dispatch(() => Post(url, key, body));
    }

    internal bool Flush(TimeSpan timeout)
    {
        var ingest = BugTrackEndpoint.Resolve(_options, out var key);
        if (key.Length > 0)
        {
            if (_options.BackgroundSend)
                _queue.Enqueue(() => TrySendBatch(ingest, key, force: true));
            else
                TrySendBatch(ingest, key, force: true);
        }

        return _queue.Flush(timeout);
    }

    public void Dispose()
    {
        Flush(TimeSpan.FromMilliseconds(Math.Max(100, _options.FlushTimeoutMs)));
        _queue.Dispose();
        _http.Dispose();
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
        Volatile.Write(ref _lastEventId, payload.EventId);
        if (snapshot?.Trace != null)
            snapshot.Trace.SetStatus("error");
        EnqueueEvent(payload, url, key);
    }

    private void EnqueueEvent(IngestEvent payload, string url, string key)
    {
        var body = BugTrackJson.Serialize(payload.ToPayload());
        Dispatch(() =>
        {
            lock (_batchGate)
                _batch.Add(body);
            TrySendBatch(url, key, force: !_options.BackgroundSend);
        });
    }

    private void Dispatch(Action work)
    {
        if (_options.BackgroundSend)
            _queue.Enqueue(work);
        else
            work();
    }

    private void TrySendBatch(string ingestUrl, string key, bool force)
    {
        lock (_batchGate)
        {
            if (_batch.Count == 0)
                return;
            if (!force && _batch.Count < 2)
            {
                Post(ingestUrl, key, _batch[0]);
                _batch.Clear();
                return;
            }

            if (_batch.Count == 1)
            {
                Post(ingestUrl, key, _batch[0]);
                _batch.Clear();
                return;
            }

            var builder = new StringBuilder();
            builder.Append("{\"events\":[");
            var count = Math.Min(100, _batch.Count);
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(_batch[i]);
            }

            builder.Append("]}");
            _batch.RemoveRange(0, count);
            Post(BugTrackEndpoint.BatchUrl(ingestUrl), key, builder.ToString());
        }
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
            Volatile.Write(ref _lastEventId, payload.EventId);
            EnqueueEvent(payload, url, key);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("status reporting failed: " + ex.GetType().Name);
        }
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

    private void Post(string url, string key, string body)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.TryAddWithoutValidation("X-BugTrack-Key", key);
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
            using var response = _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            BugTrackLog.Write("ingest response: " + (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("reporting failed: " + ex.GetType().Name);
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
