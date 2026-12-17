using System.Security.Claims;

namespace CiplNew.BugTracking;

internal sealed class RequestSnapshot
{
    internal string? Transaction { get; set; }
    internal IngestRequest? Request { get; set; }
    internal IngestUser? User { get; set; }

    internal static IngestUser? Identify(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return null;

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        var email = user.FindFirst(ClaimTypes.Email)?.Value ?? user.FindFirst("email")?.Value;
        if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(email))
            return null;

        return new IngestUser
        {
            Id = string.IsNullOrWhiteSpace(id) ? null : id!.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email!.Trim(),
        };
    }
}
