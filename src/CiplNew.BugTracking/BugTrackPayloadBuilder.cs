using System.Diagnostics;
using System.Reflection;

namespace CiplNew.BugTracking;

internal static class BugTrackPayloadBuilder
{
    private const int MaxFrames = 50;
    private const int ContextLines = 5;
    private const int MaxMessageLength = 2000;
    private const int MaxSourceBytes = 512 * 1024;

    public static IngestEvent Build(
        Exception exception,
        RequestSnapshot? context,
        BugTrackOptions options,
        string? contentRoot,
        BugTrackScope? scope = null)
    {
        scope ??= BugTrackScopeStore.Current;
        var frames = BuildFrames(exception, contentRoot);
        AppendInnerFrames(exception, contentRoot, frames);
        var origin = frames.FirstOrDefault(frame => !string.IsNullOrEmpty(frame.Filename)) ?? frames.FirstOrDefault();
        var function = origin?.Function;

        var environment = string.IsNullOrWhiteSpace(options.Environment)
            ? "production"
            : options.Environment.Trim();

        var extra = new Dictionary<string, object?>();
        if (origin != null)
        {
            extra["error_file_details"] = new Dictionary<string, object?>
            {
                ["error_file"] = origin.Filename,
                ["error_line"] = origin.LineNumber,
                ["pre_context"] = origin.PreContext,
                ["context_line"] = origin.ContextLine,
                ["post_context"] = origin.PostContext,
            };
        }

        var inners = DescribeInners(exception);
        if (inners.Count > 0)
            extra["inner_exceptions"] = inners;
        foreach (var pair in scope.Extra)
            extra[pair.Key] = pair.Value;

        var tags = new Dictionary<string, string>(scope.Tags, StringComparer.Ordinal);
        var trace = context?.Trace ?? scope.Transaction;
        if (trace != null && !tags.ContainsKey("trace_id"))
            tags["trace_id"] = trace.TraceId;

        var user = scope.User?.ToIngest() ?? context?.User;
        var breadcrumbs = scope.SnapshotBreadcrumbs();

        return new IngestEvent
        {
            EventId = BugTrackIds.EventId(),
            Level = IsFatal(exception) ? "fatal" : "error",
            Environment = environment,
            Platform = "csharp",
            Framework = FirstText(context?.Framework, BugTrackHost.Framework),
            Release = BlankToNull(options.Release),
            Culprit = function,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Transaction = FirstText(context?.Transaction, trace?.Name ?? ""),
            TraceId = trace?.TraceId,
            ServerName = Environment.MachineName,
            Exception = new IngestException
            {
                Type = exception.GetType().FullName ?? exception.GetType().Name,
                Message = MessageOf(exception),
                File = origin?.Filename,
                Line = origin is { LineNumber: > 0 } ? origin.LineNumber : null,
                Function = function,
            },
            Stacktrace = frames.Count > 0 ? frames : null,
            Breadcrumbs = breadcrumbs.Count > 0 ? breadcrumbs : null,
            Request = context?.Request,
            Response = ResponseOf(exception, context),
            User = user,
            Runtime = new IngestRuntime
            {
                Name = FirstText(context?.RuntimeName, BugTrackHost.RuntimeName),
                Version = Environment.Version.ToString(),
                OsName = FirstText(context?.OsName, BugTrackHost.OsName),
                Framework = FirstText(context?.FrameworkName, BugTrackHost.FrameworkName),
            },
            Tags = tags.Count > 0 ? tags : null,
            Extra = extra.Count > 0 ? extra : null,
            Sdk = new IngestSdk
            {
                Name = BugTrack.SdkName,
                Version = BugTrack.Version,
            },
        };
    }

    public static IngestEvent BuildMessage(
        string message,
        string level,
        RequestSnapshot? context,
        BugTrackOptions options,
        BugTrackScope? scope = null)
    {
        var synthetic = new Exception(message);
        var payload = Build(synthetic, context, options, null, scope);
        payload.Exception = new IngestException
        {
            Type = "Message",
            Message = MessageOf(synthetic),
        };
        payload.Level = string.IsNullOrWhiteSpace(level) ? "info" : level.Trim().ToLowerInvariant();
        payload.Stacktrace = null;
        payload.Culprit = null;
        if (payload.Extra != null)
            payload.Extra.Remove("error_file_details");
        return payload;
    }

    internal static int? ExceptionStatus(Exception exception)
    {
        if (BugTrackHost.StatusCode(exception) is int hostStatus && hostStatus >= 100 && hostStatus <= 599)
            return hostStatus;

        foreach (var propertyName in new[] { "StatusCode", "Status" })
        {
            var property = exception.GetType().GetProperty(propertyName);
            if (property == null)
                continue;
            var value = property.GetValue(exception);
            int code;
            if (value is int number)
                code = number;
            else if (value is System.Net.HttpStatusCode httpStatus)
                code = (int)httpStatus;
            else
                continue;
            if (code >= 100 && code <= 599)
                return code;
        }

        return null;
    }

    private static IngestResponse? ResponseOf(Exception exception, RequestSnapshot? context)
    {
        var status = ExceptionStatus(exception);
        if (status == null && context?.ReadResponseStatus != null)
        {
            try
            {
                var current = context.ReadResponseStatus();
                if (current >= 400 && current <= 599)
                    status = current;
            }
            catch
            {
            }
        }
        if (status == null && context?.Request != null)
            status = 500;
        if (status == null)
            return null;
        return new IngestResponse { Status = status };
    }

    private static List<IngestFrame> BuildFrames(Exception exception, string? contentRoot)
    {
        var frames = new List<IngestFrame>();
        var trace = new StackTrace(exception, fNeedFileInfo: true);
        var traced = trace.GetFrames();
        if (traced == null)
            return frames;

        foreach (var frame in traced)
        {
            if (frame == null)
                continue;

            var method = frame.GetMethod();
            if (method == null || IsNoise(method))
                continue;

            frames.Add(ToFrame(frame, method, contentRoot));
            if (frames.Count >= MaxFrames)
                break;
        }

        return frames;
    }

    private static void AppendInnerFrames(Exception exception, string? contentRoot, List<IngestFrame> frames)
    {
        foreach (var inner in EnumerateInners(exception))
        {
            if (frames.Count >= MaxFrames)
                return;
            foreach (var frame in BuildFrames(inner, contentRoot))
            {
                frames.Add(frame);
                if (frames.Count >= MaxFrames)
                    return;
            }
        }
    }

    private static List<Dictionary<string, object?>> DescribeInners(Exception exception)
    {
        var list = new List<Dictionary<string, object?>>();
        foreach (var inner in EnumerateInners(exception))
        {
            list.Add(new Dictionary<string, object?>
            {
                ["type"] = inner.GetType().FullName ?? inner.GetType().Name,
                ["message"] = MessageOf(inner),
            });
            if (list.Count >= 8)
                break;
        }

        return list;
    }

    internal static IEnumerable<Exception> EnumerateInners(Exception exception)
    {
        if (exception is AggregateException aggregate)
        {
            foreach (var inner in aggregate.Flatten().InnerExceptions)
                yield return inner;
            yield break;
        }

        var current = exception.InnerException;
        while (current != null)
        {
            yield return current;
            current = current.InnerException;
        }
    }

    private static IngestFrame ToFrame(StackFrame frame, MethodBase method, string? contentRoot)
    {
        var file = frame.GetFileName() ?? "";
        var line = frame.GetFileLineNumber();
        var relative = Relative(file, contentRoot);
        var className = FormatClass(method);
        var dto = new IngestFrame
        {
            Filename = BlankToNull(relative),
            Function = FormatFunction(method),
            ClassName = className,
            LineNumber = line,
            InApp = IsInApp(relative, className),
        };
        AddSourceContext(dto, file, line);
        return dto;
    }

    private static bool IsNoise(MethodBase method)
    {
        var type = method.DeclaringType;
        if (type == null)
            return false;

        var assemblyName = type.Assembly.GetName().Name;
        if (assemblyName is "CiplNew.BugTracking" or "CiplNew.BugTracking.AspNetCore")
            return true;

        var ns = type.Namespace ?? "";
        return ns is "System.Runtime.CompilerServices" or "System.Runtime.ExceptionServices";
    }

    internal static string FormatFunction(MethodBase method)
    {
        var typeName = method.DeclaringType?.FullName ?? "";
        var methodName = method.Name;
        var marker = typeName.IndexOf("+<", StringComparison.Ordinal);

        if (marker >= 0 && methodName == "MoveNext")
        {
            var nameStart = marker + 2;
            var nameEnd = typeName.IndexOf('>', nameStart);
            if (nameEnd > nameStart)
            {
                var owner = typeName.Substring(0, marker);
                var original = typeName.Substring(nameStart, nameEnd - nameStart);
                return owner.Length == 0 ? original : owner + "." + original;
            }
        }

        if (typeName.Length == 0)
            return methodName;

        return typeName + "." + methodName;
    }

    private static string? FormatClass(MethodBase method)
    {
        var name = method.DeclaringType?.FullName;
        if (name == null || name.Length == 0)
            return null;

        var marker = name.IndexOf("+<", StringComparison.Ordinal);
        if (marker > 0)
            return name.Substring(0, marker);

        return name;
    }

    private static bool IsInApp(string? file, string? typeName)
    {
        if (file != null && file.Length > 0)
        {
            var path = file.Replace('\\', '/');
            if (path.IndexOf("/.nuget/", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (path.IndexOf("/dotnet/shared/", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (path.IndexOf("/Microsoft.NETCore.App/", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            return true;
        }

        if (typeName == null || typeName.Length == 0)
            return false;

        return !typeName.StartsWith("System.", StringComparison.Ordinal)
            && !typeName.StartsWith("Microsoft.", StringComparison.Ordinal);
    }

    private static string Relative(string file, string? contentRoot)
    {
        if (file.Length == 0)
            return "";

        var normalized = file.Replace('\\', '/');
        if (contentRoot == null || contentRoot.Length == 0)
            return normalized;

        var root = contentRoot.Replace('\\', '/').TrimEnd('/') + "/";
        if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return normalized.Substring(root.Length);

        return normalized;
    }

    private static void AddSourceContext(IngestFrame frame, string file, int line)
    {
        if (file.Length == 0 || line < 1 || !File.Exists(file))
            return;

        try
        {
            if (new FileInfo(file).Length > MaxSourceBytes)
                return;

            var lines = File.ReadAllLines(file);
            if (line > lines.Length)
                return;

            var start = Math.Max(1, line - ContextLines);
            var end = Math.Min(lines.Length, line + ContextLines);
            var pre = new string[line - start];
            for (var n = start; n < line; n++)
                pre[n - start] = lines[n - 1];

            var post = new string[end - line];
            for (var n = line + 1; n <= end; n++)
                post[n - line - 1] = lines[n - 1];

            frame.PreContext = pre;
            frame.ContextLine = lines[line - 1];
            frame.PostContext = post;
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string MessageOf(Exception exception)
    {
        var message = exception.Message?.Trim() ?? "";
        if (message.Length == 0)
            message = exception.GetType().FullName ?? exception.GetType().Name;

        return message.Length <= MaxMessageLength ? message : message.Substring(0, MaxMessageLength);
    }

    private static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or AccessViolationException or StackOverflowException;

    private static string? BlankToNull(string? value) =>
        value == null || string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string FirstText(string? preferred, string fallback) =>
        string.IsNullOrWhiteSpace(preferred) ? fallback : preferred!.Trim();
}
