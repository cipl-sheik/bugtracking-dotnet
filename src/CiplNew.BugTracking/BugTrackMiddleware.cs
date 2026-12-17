using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace CiplNew.BugTracking;

/// <summary>
/// Reports exceptions that escape the rest of the pipeline, including ones already handled
/// by <c>UseExceptionHandler</c> or the developer exception page.
/// </summary>
public sealed class BugTrackMiddleware
{
    private readonly RequestDelegate _next;

    public BugTrackMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, BugTrackReporter reporter)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            reporter.Report(ex, context);
            throw;
        }

        var handled = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (handled != null)
            reporter.Report(handled, context);
    }
}
