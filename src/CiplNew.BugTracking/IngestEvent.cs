using System.Runtime.Serialization;

namespace CiplNew.BugTracking;

[DataContract]
internal sealed class IngestEvent
{
    [DataMember(Name = "event_id", EmitDefaultValue = false)]
    public string? EventId { get; set; }

    [DataMember(Name = "level", EmitDefaultValue = false)]
    public string? Level { get; set; }

    [DataMember(Name = "environment", EmitDefaultValue = false)]
    public string? Environment { get; set; }

    [DataMember(Name = "platform", EmitDefaultValue = false)]
    public string? Platform { get; set; }

    [DataMember(Name = "framework", EmitDefaultValue = false)]
    public string? Framework { get; set; }

    [DataMember(Name = "release", EmitDefaultValue = false)]
    public string? Release { get; set; }

    [DataMember(Name = "culprit", EmitDefaultValue = false)]
    public string? Culprit { get; set; }

    [DataMember(Name = "timestamp", EmitDefaultValue = false)]
    public string? Timestamp { get; set; }

    [DataMember(Name = "transaction", EmitDefaultValue = false)]
    public string? Transaction { get; set; }

    [DataMember(Name = "server_name", EmitDefaultValue = false)]
    public string? ServerName { get; set; }

    [DataMember(Name = "exception", EmitDefaultValue = false)]
    public IngestException? Exception { get; set; }

    [DataMember(Name = "stacktrace", EmitDefaultValue = false)]
    public List<IngestFrame>? Stacktrace { get; set; }

    [DataMember(Name = "request", EmitDefaultValue = false)]
    public IngestRequest? Request { get; set; }

    [DataMember(Name = "response", EmitDefaultValue = false)]
    public IngestResponse? Response { get; set; }

    [DataMember(Name = "user", EmitDefaultValue = false)]
    public IngestUser? User { get; set; }

    [DataMember(Name = "runtime", EmitDefaultValue = false)]
    public IngestRuntime? Runtime { get; set; }

    [DataMember(Name = "extra", EmitDefaultValue = false)]
    public IngestExtra? Extra { get; set; }

    [DataMember(Name = "sdk", EmitDefaultValue = false)]
    public IngestSdk? Sdk { get; set; }
}

[DataContract]
internal sealed class IngestException
{
    [DataMember(Name = "type", EmitDefaultValue = false)]
    public string? Type { get; set; }

    [DataMember(Name = "message", EmitDefaultValue = false)]
    public string? Message { get; set; }

    [DataMember(Name = "file", EmitDefaultValue = false)]
    public string? File { get; set; }

    [DataMember(Name = "line", EmitDefaultValue = false)]
    public int? Line { get; set; }

    [DataMember(Name = "function", EmitDefaultValue = false)]
    public string? Function { get; set; }
}

[DataContract]
internal sealed class IngestFrame
{
    [DataMember(Name = "filename", EmitDefaultValue = false)]
    public string? Filename { get; set; }

    [DataMember(Name = "function", EmitDefaultValue = false)]
    public string? Function { get; set; }

    [DataMember(Name = "class", EmitDefaultValue = false)]
    public string? ClassName { get; set; }

    [DataMember(Name = "lineno")]
    public int LineNumber { get; set; }

    [DataMember(Name = "in_app")]
    public bool InApp { get; set; }

    [DataMember(Name = "context_line", EmitDefaultValue = false)]
    public string? ContextLine { get; set; }

    [DataMember(Name = "pre_context", EmitDefaultValue = false)]
    public string[]? PreContext { get; set; }

    [DataMember(Name = "post_context", EmitDefaultValue = false)]
    public string[]? PostContext { get; set; }
}

[DataContract]
internal sealed class IngestRequest
{
    [DataMember(Name = "method", EmitDefaultValue = false)]
    public string? Method { get; set; }

    [DataMember(Name = "url", EmitDefaultValue = false)]
    public string? Url { get; set; }
}

[DataContract]
internal sealed class IngestResponse
{
    [DataMember(Name = "status", EmitDefaultValue = false)]
    public int? Status { get; set; }
}

[DataContract]
internal sealed class IngestUser
{
    [DataMember(Name = "id", EmitDefaultValue = false)]
    public string? Id { get; set; }

    [DataMember(Name = "email", EmitDefaultValue = false)]
    public string? Email { get; set; }
}

[DataContract]
internal sealed class IngestRuntime
{
    [DataMember(Name = "name", EmitDefaultValue = false)]
    public string? Name { get; set; }

    [DataMember(Name = "version", EmitDefaultValue = false)]
    public string? Version { get; set; }

    [DataMember(Name = "os_name", EmitDefaultValue = false)]
    public string? OsName { get; set; }

    [DataMember(Name = "framework", EmitDefaultValue = false)]
    public string? Framework { get; set; }
}

[DataContract]
internal sealed class IngestExtra
{
    [DataMember(Name = "error_file_details", EmitDefaultValue = false)]
    public IngestErrorFile? ErrorFileDetails { get; set; }
}

[DataContract]
internal sealed class IngestErrorFile
{
    [DataMember(Name = "error_file", EmitDefaultValue = false)]
    public string? ErrorFile { get; set; }

    [DataMember(Name = "error_line")]
    public int ErrorLine { get; set; }

    [DataMember(Name = "pre_context", EmitDefaultValue = false)]
    public string[]? PreContext { get; set; }

    [DataMember(Name = "context_line", EmitDefaultValue = false)]
    public string? ContextLine { get; set; }

    [DataMember(Name = "post_context", EmitDefaultValue = false)]
    public string[]? PostContext { get; set; }
}

[DataContract]
internal sealed class IngestSdk
{
    [DataMember(Name = "name", EmitDefaultValue = false)]
    public string? Name { get; set; }

    [DataMember(Name = "version", EmitDefaultValue = false)]
    public string? Version { get; set; }
}
