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
        var snapshot = BugTrackWebHost.Snapshot(context);
        var previous = BugTrack.Current.Value;
        BugTrack.Current.Value = snapshot;
        try
        {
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
        }
        finally
        {
            BugTrack.Current.Value = previous;
        }
    }
}
