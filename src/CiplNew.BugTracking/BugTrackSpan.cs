namespace CiplNew.BugTracking;

/// <summary>A timed child operation inside a transaction.</summary>
public sealed class BugTrackSpan : IDisposable
{
    private readonly BugTrackTransaction _transaction;
    private readonly DateTime _started;
    private bool _finished;

    internal BugTrackSpan(BugTrackTransaction transaction, string operation, string description, string? parentSpanId)
    {
        _transaction = transaction;
        Operation = Truncate(operation, 80);
        Description = Truncate(description, 500);
        SpanId = BugTrackIds.SpanId();
        ParentSpanId = parentSpanId;
        _started = DateTime.UtcNow;
        Status = "ok";
    }

    public string SpanId { get; }

    public string? ParentSpanId { get; }

    public string Operation { get; }

    public string Description { get; }

    public string Status { get; private set; }

    public void SetStatus(string status)
    {
        if (!string.IsNullOrWhiteSpace(status))
            Status = Truncate(status.Trim(), 40);
    }

    public void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        _transaction.CompleteSpan(this, _started, DateTime.UtcNow);
    }

    public void Dispose() => Finish();

    private static string Truncate(string value, int max)
    {
        value ??= "";
        return value.Length <= max ? value : value.Substring(0, max);
    }
}
