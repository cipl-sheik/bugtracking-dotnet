using System.Text.Json.Serialization;

namespace CiplNew.BugTracking;

internal sealed class IngestEvent
{
    [JsonPropertyName("event_id")]
    public string? EventId { get; set; }

    [JsonPropertyName("level")]
    public string? Level { get; set; }

    [JsonPropertyName("environment")]
    public string? Environment { get; set; }

    [JsonPropertyName("platform")]
    public string? Platform { get; set; }

    [JsonPropertyName("framework")]
    public string? Framework { get; set; }

    [JsonPropertyName("release")]
    public string? Release { get; set; }

    [JsonPropertyName("culprit")]
    public string? Culprit { get; set; }

    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }

    [JsonPropertyName("transaction")]
    public string? Transaction { get; set; }

    [JsonPropertyName("server_name")]
    public string? ServerName { get; set; }

    [JsonPropertyName("exception")]
    public IngestException? Exception { get; set; }

    [JsonPropertyName("stacktrace")]
    public List<IngestFrame>? Stacktrace { get; set; }

    [JsonPropertyName("request")]
    public IngestRequest? Request { get; set; }

    [JsonPropertyName("user")]
    public IngestUser? User { get; set; }

    [JsonPropertyName("runtime")]
    public IngestRuntime? Runtime { get; set; }

    [JsonPropertyName("extra")]
    public IngestExtra? Extra { get; set; }

    [JsonPropertyName("sdk")]
    public IngestSdk? Sdk { get; set; }
}

internal sealed class IngestException
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("file")]
    public string? File { get; set; }

    [JsonPropertyName("line")]
    public int? Line { get; set; }

    [JsonPropertyName("function")]
    public string? Function { get; set; }
}

internal sealed class IngestFrame
{
    [JsonPropertyName("filename")]
    public string? Filename { get; set; }

    [JsonPropertyName("function")]
    public string? Function { get; set; }

    [JsonPropertyName("class")]
    public string? ClassName { get; set; }

    [JsonPropertyName("lineno")]
    public int LineNumber { get; set; }

    [JsonPropertyName("in_app")]
    public bool InApp { get; set; }

    [JsonPropertyName("context_line")]
    public string? ContextLine { get; set; }

    [JsonPropertyName("pre_context")]
    public string[]? PreContext { get; set; }

    [JsonPropertyName("post_context")]
    public string[]? PostContext { get; set; }
}

internal sealed class IngestRequest
{
    [JsonPropertyName("method")]
    public string? Method { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

internal sealed class IngestUser
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }
}

internal sealed class IngestRuntime
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }

    [JsonPropertyName("os_name")]
    public string? OsName { get; set; }

    [JsonPropertyName("framework")]
    public string? Framework { get; set; }
}

internal sealed class IngestExtra
{
    [JsonPropertyName("error_file_details")]
    public IngestErrorFile? ErrorFileDetails { get; set; }
}

internal sealed class IngestErrorFile
{
    [JsonPropertyName("error_file")]
    public string? ErrorFile { get; set; }

    [JsonPropertyName("error_line")]
    public int ErrorLine { get; set; }

    [JsonPropertyName("pre_context")]
    public string[]? PreContext { get; set; }

    [JsonPropertyName("context_line")]
    public string? ContextLine { get; set; }

    [JsonPropertyName("post_context")]
    public string[]? PostContext { get; set; }
}

internal sealed class IngestSdk
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }
}
