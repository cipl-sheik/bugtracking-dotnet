using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace CiplNew.BugTracking;

/// <summary>
/// Reports exceptions that escape the rest of the pipeline, including ones already handled
/// by UseExceptionHandler or the developer exception page.
/// </summary>
public sealed class BugTrackMiddleware
{
    private readonly RequestDelegate _next;

    public BugTrackMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, BugTrackReporter reporter)
    {
        using (BugTrack.PushScope())
        {
            var snapshot = BugTrackWebHost.Snapshot(context);
            var previous = BugTrack.Current.Value;
            BugTrack.Current.Value = snapshot;
            BugTrackTransaction? transaction = null;
            try
            {
                if (snapshot != null)
                    BugTrack.AddBreadcrumb(snapshot.Transaction ?? "request", "http", "info");

                if (reporter.Options.TracesSampleRate > 0 && snapshot != null)
                {
                    transaction = BugTrack.StartTransaction(snapshot.Transaction ?? "request", "http.server");
                    transaction.SuppressAutoCapture = true;
                    transaction.HttpMethod = snapshot.Request?.Method;
                    snapshot.Trace = transaction;
                    context.Items["CiplNew.BugTracking.Transaction"] = transaction;
                    ContinueTrace(context, transaction);
                }

                try
                {
                    await _next(context);
                }
                catch (Exception ex)
                {
                    reporter.Report(ex, snapshot);
                    throw;
                }

                var handled = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                if (handled != null)
                    reporter.Report(handled, snapshot);

                var status = context.Response.StatusCode;
                var observed = snapshot?.State?.ExceptionObserved == true;
                if (!observed && handled == null && status >= 400 && status <= 599 && !context.RequestAborted.IsCancellationRequested)
                    reporter.ReportStatus(status, snapshot);
            }
            finally
            {
                if (transaction != null)
                {
                    transaction.HttpStatusCode = context.Response.StatusCode;
                    if (context.Response.StatusCode >= 500)
                        transaction.SetStatus("error");
                    transaction.Finish();
                    var rate = reporter.Options.TracesSampleRate;
                    if (rate >= 1 || (rate > 0 && new Random().NextDouble() <= rate))
                        reporter.ReportTransaction(transaction);
                }

                BugTrack.Current.Value = previous;
            }
        }
    }

    private static void ContinueTrace(HttpContext context, BugTrackTransaction transaction)
    {
        if (!context.Request.Headers.TryGetValue("traceparent", out var values))
            return;
        var header = values.ToString();
        var parts = header.Split('-');
        if (parts.Length < 3 || parts[1].Length == 0 || parts[1].Length > 64)
            return;
        transaction.ContinueTrace(parts[1]);
    }
}
