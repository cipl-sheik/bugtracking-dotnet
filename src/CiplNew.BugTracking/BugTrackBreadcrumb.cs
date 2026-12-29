namespace CiplNew.BugTracking;

/// <summary>One step recorded before an error.</summary>
public sealed class BugTrackBreadcrumb
{
    public string Message { get; set; } = "";

    public string Category { get; set; } = "default";

    public string Level { get; set; } = "info";

    public string Type { get; set; } = "default";

    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");

    public Dictionary<string, string>? Data { get; set; }

    internal Dictionary<string, object?> ToPayload()
    {
        var payload = new Dictionary<string, object?>
        {
            ["message"] = Message,
            ["category"] = Category,
            ["level"] = Level,
            ["type"] = Type,
            ["created_at"] = CreatedAt,
        };
        if (Data != null && Data.Count > 0)
            payload["data"] = Data;
        return payload;
    }
}
