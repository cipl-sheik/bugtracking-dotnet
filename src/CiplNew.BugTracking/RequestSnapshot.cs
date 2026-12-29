using System.Security.Claims;

namespace CiplNew.BugTracking;

internal sealed class RequestReportState
{
    internal bool ExceptionObserved;
    internal int ResponseStatus;
}

internal sealed class RequestSnapshot
{
    internal RequestReportState? State { get; set; }
    internal Func<int>? ReadResponseStatus { get; set; }
    internal string? Transaction { get; set; }
    internal IngestRequest? Request { get; set; }
    internal IngestUser? User { get; set; }
    internal string? Framework { get; set; }
    internal string? FrameworkName { get; set; }
    internal string? RuntimeName { get; set; }
    internal string? OsName { get; set; }
    internal bool RequestAborted { get; set; }
    internal BugTrackTransaction? Trace { get; set; }

    internal static IngestUser? Identify(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return null;

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        var email = user.FindFirst(ClaimTypes.Email)?.Value ?? user.FindFirst("email")?.Value;
        var username = user.Identity?.Name;
        if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(email) && string.IsNullOrEmpty(username))
            return null;

        return new IngestUser
        {
            Id = string.IsNullOrWhiteSpace(id) ? null : id!.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email!.Trim(),
            Username = string.IsNullOrWhiteSpace(username) ? null : username!.Trim(),
        };
    }
}
