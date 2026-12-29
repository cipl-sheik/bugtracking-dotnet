namespace CiplNew.BugTracking;

/// <summary>The user attached to later events on this scope.</summary>
public sealed class BugTrackUser
{
    public string? Id { get; set; }

    public string? Email { get; set; }

    public string? Username { get; set; }

    internal IngestUser? ToIngest()
    {
        if (string.IsNullOrWhiteSpace(Id) && string.IsNullOrWhiteSpace(Email) && string.IsNullOrWhiteSpace(Username))
            return null;

        return new IngestUser
        {
            Id = BlankToNull(Id),
            Email = BlankToNull(Email),
            Username = BlankToNull(Username),
        };
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
}
