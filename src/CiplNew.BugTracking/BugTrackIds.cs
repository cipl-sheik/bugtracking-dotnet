namespace CiplNew.BugTracking;

internal static class BugTrackIds
{
    internal static string TraceId() => Guid.NewGuid().ToString("N");

    internal static string TransactionId() => Guid.NewGuid().ToString("N");

    internal static string SpanId() => Guid.NewGuid().ToString("N").Substring(0, 16);

    internal static string EventId() => Guid.NewGuid().ToString("D");
}
