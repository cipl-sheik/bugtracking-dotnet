namespace CiplNew.BugTracking;

/// <summary>A request or job whose duration and child spans are posted to AppRadar.</summary>
public sealed class BugTrackTransaction : IDisposable
{
    private readonly List<Dictionary<string, object?>> _spans = new();
    private readonly object _gate = new();
    private readonly DateTime _started;
    private bool _finished;

    internal BugTrackTransaction(string name, string operation)
    {
        Name = Truncate(string.IsNullOrWhiteSpace(name) ? "transaction" : name.Trim(), 255);
        Operation = Truncate(string.IsNullOrWhiteSpace(operation) ? "task" : operation.Trim(), 80);
        TraceId = BugTrackIds.TraceId();
        TransactionId = BugTrackIds.TransactionId();
        SpanId = BugTrackIds.SpanId();
        _started = DateTime.UtcNow;
        Status = "ok";
    }

    public string Name { get; }

    public string Operation { get; }

    public string TraceId { get; private set; }

    internal void ContinueTrace(string traceId)
    {
        if (!string.IsNullOrWhiteSpace(traceId) && traceId.Length <= 64)
            TraceId = traceId.Trim();
    }

    public string TransactionId { get; }

    public string SpanId { get; }

    public string Status { get; private set; }

    public string? HttpMethod { get; set; }

    public int? HttpStatusCode { get; set; }

    public BugTrackSpan StartSpan(string operation, string? description = null) =>
        new(this, operation, description ?? "", SpanId);

    public void SetStatus(string status)
    {
        if (!string.IsNullOrWhiteSpace(status))
            Status = status.Trim();
    }

    public void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        FinishedAt = DateTime.UtcNow;
        if (!SuppressAutoCapture)
            BugTrack.CaptureTransaction(this);
    }

    internal bool SuppressAutoCapture { get; set; }

    public void Dispose() => Finish();

    internal DateTime StartedAt => _started;

    internal DateTime FinishedAt { get; private set; }

    internal void CompleteSpan(BugTrackSpan span, DateTime started, DateTime ended)
    {
        var duration = (int)Math.Max(0, (ended - started).TotalMilliseconds);
        lock (_gate)
        {
            if (_spans.Count >= 200)
                return;
            _spans.Add(new Dictionary<string, object?>
            {
                ["span_id"] = span.SpanId,
                ["parent_span_id"] = span.ParentSpanId,
                ["operation"] = span.Operation,
                ["description"] = span.Description,
                ["duration_ms"] = duration,
                ["status"] = span.Status,
                ["started_at"] = started.ToString("o"),
                ["ended_at"] = ended.ToString("o"),
            });
        }
    }

    internal Dictionary<string, object?> ToPayload(BugTrackOptions options)
    {
        var ended = FinishedAt == default ? DateTime.UtcNow : FinishedAt;
        var duration = (int)Math.Max(0, (ended - _started).TotalMilliseconds);
        List<Dictionary<string, object?>> spans;
        lock (_gate)
            spans = new List<Dictionary<string, object?>>(_spans);

        var payload = new Dictionary<string, object?>
        {
            ["trace_id"] = TraceId,
            ["transaction_id"] = TransactionId,
            ["transaction_name"] = Name,
            ["operation"] = Operation,
            ["duration_ms"] = duration,
            ["status"] = NormalizeStatus(Status),
            ["environment"] = string.IsNullOrWhiteSpace(options.Environment) ? "production" : options.Environment.Trim(),
            ["started_at"] = _started.ToString("o"),
            ["ended_at"] = ended.ToString("o"),
            ["spans"] = spans,
        };
        if (!string.IsNullOrWhiteSpace(options.Release))
            payload["release"] = options.Release!.Trim();
        if (!string.IsNullOrWhiteSpace(HttpMethod))
            payload["http_method"] = HttpMethod!.Trim().ToUpperInvariant();
        if (HttpStatusCode is >= 100 and <= 599)
            payload["http_status_code"] = HttpStatusCode.Value;
        return payload;
    }

    private static string NormalizeStatus(string status)
    {
        switch ((status ?? "").Trim().ToLowerInvariant())
        {
            case "":
            case "ok":
            case "success":
                return "ok";
            case "error":
            case "failure":
            case "failed":
                return "error";
            default:
                return "unknown";
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value.Substring(0, max);
}
