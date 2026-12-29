namespace CiplNew.BugTracking;

internal sealed class IngestEvent
{
    public string? EventId { get; set; }
    public string? Level { get; set; }
    public string? Environment { get; set; }
    public string? Platform { get; set; }
    public string? Framework { get; set; }
    public string? Release { get; set; }
    public string? Culprit { get; set; }
    public string? Timestamp { get; set; }
    public string? Transaction { get; set; }
    public string? TraceId { get; set; }
    public string? ServerName { get; set; }
    public IngestException? Exception { get; set; }
    public List<IngestFrame>? Stacktrace { get; set; }
    public List<Dictionary<string, object?>>? Breadcrumbs { get; set; }
    public IngestRequest? Request { get; set; }
    public IngestResponse? Response { get; set; }
    public IngestUser? User { get; set; }
    public IngestRuntime? Runtime { get; set; }
    public Dictionary<string, string>? Tags { get; set; }
    public Dictionary<string, object?>? Extra { get; set; }
    public IngestSdk? Sdk { get; set; }

    internal Dictionary<string, object?> ToPayload()
    {
        var payload = new Dictionary<string, object?>();
        Add(payload, "event_id", EventId);
        Add(payload, "level", Level);
        Add(payload, "environment", Environment);
        Add(payload, "platform", Platform);
        Add(payload, "framework", Framework);
        Add(payload, "release", Release);
        Add(payload, "culprit", Culprit);
        Add(payload, "timestamp", Timestamp);
        Add(payload, "transaction", Transaction);
        Add(payload, "trace_id", TraceId);
        Add(payload, "server_name", ServerName);
        if (Exception != null)
        {
            var error = new Dictionary<string, object?>();
            Add(error, "type", Exception.Type);
            Add(error, "message", Exception.Message);
            Add(error, "file", Exception.File);
            if (Exception.Line is > 0)
                error["line"] = Exception.Line.Value;
            Add(error, "function", Exception.Function);
            payload["exception"] = error;
        }

        if (Stacktrace != null && Stacktrace.Count > 0)
        {
            var frames = new List<Dictionary<string, object?>>(Stacktrace.Count);
            foreach (var frame in Stacktrace)
            {
                var item = new Dictionary<string, object?>
                {
                    ["lineno"] = frame.LineNumber,
                    ["in_app"] = frame.InApp,
                };
                Add(item, "filename", frame.Filename);
                Add(item, "function", frame.Function);
                Add(item, "class", frame.ClassName);
                Add(item, "context_line", frame.ContextLine);
                if (frame.PreContext != null)
                    item["pre_context"] = frame.PreContext;
                if (frame.PostContext != null)
                    item["post_context"] = frame.PostContext;
                frames.Add(item);
            }

            payload["stacktrace"] = frames;
        }

        if (Breadcrumbs != null && Breadcrumbs.Count > 0)
            payload["breadcrumbs"] = Breadcrumbs;
        if (Request != null)
        {
            var request = new Dictionary<string, object?>();
            Add(request, "method", Request.Method);
            Add(request, "url", Request.Url);
            if (Request.Query != null && Request.Query.Count > 0)
                request["query"] = Request.Query;
            if (Request.Headers != null && Request.Headers.Count > 0)
                request["headers"] = Request.Headers;
            payload["request"] = request;
        }

        if (Response != null && Response.Status != null)
            payload["response"] = new Dictionary<string, object?> { ["status"] = Response.Status.Value };
        if (User != null)
        {
            var user = new Dictionary<string, object?>();
            Add(user, "id", User.Id);
            Add(user, "email", User.Email);
            Add(user, "username", User.Username);
            if (user.Count > 0)
                payload["user"] = user;
        }

        if (Runtime != null)
        {
            var runtime = new Dictionary<string, object?>();
            Add(runtime, "name", Runtime.Name);
            Add(runtime, "version", Runtime.Version);
            Add(runtime, "os_name", Runtime.OsName);
            Add(runtime, "framework", Runtime.Framework);
            payload["runtime"] = runtime;
        }

        if (Tags != null && Tags.Count > 0)
            payload["tags"] = Tags;
        if (Extra != null && Extra.Count > 0)
            payload["extra"] = Extra;
        if (Sdk != null)
        {
            payload["sdk"] = new Dictionary<string, object?>
            {
                ["name"] = Sdk.Name,
                ["version"] = Sdk.Version,
            };
        }

        return payload;
    }

    private static void Add(Dictionary<string, object?> payload, string key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
            payload[key] = value;
    }
}

internal sealed class IngestException
{
    public string? Type { get; set; }
    public string? Message { get; set; }
    public string? File { get; set; }
    public int? Line { get; set; }
    public string? Function { get; set; }
}

internal sealed class IngestFrame
{
    public string? Filename { get; set; }
    public string? Function { get; set; }
    public string? ClassName { get; set; }
    public int LineNumber { get; set; }
    public bool InApp { get; set; }
    public string? ContextLine { get; set; }
    public string[]? PreContext { get; set; }
    public string[]? PostContext { get; set; }
}

internal sealed class IngestRequest
{
    public string? Method { get; set; }
    public string? Url { get; set; }
    public Dictionary<string, string>? Query { get; set; }
    public Dictionary<string, string>? Headers { get; set; }
}

internal sealed class IngestResponse
{
    public int? Status { get; set; }
}

internal sealed class IngestUser
{
    public string? Id { get; set; }
    public string? Email { get; set; }
    public string? Username { get; set; }
}

internal sealed class IngestRuntime
{
    public string? Name { get; set; }
    public string? Version { get; set; }
    public string? OsName { get; set; }
    public string? Framework { get; set; }
}

internal sealed class IngestErrorFile
{
    public string? ErrorFile { get; set; }
    public int ErrorLine { get; set; }
    public string[]? PreContext { get; set; }
    public string? ContextLine { get; set; }
    public string[]? PostContext { get; set; }
}

internal sealed class IngestSdk
{
    public string? Name { get; set; }
    public string? Version { get; set; }
}
