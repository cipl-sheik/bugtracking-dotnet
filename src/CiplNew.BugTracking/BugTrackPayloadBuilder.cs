using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CiplNew.BugTracking;

internal static class BugTrackPayloadBuilder
{
    private const int MaxFrames = 30;
    private const int ContextLines = 5;
    private const int MaxMessageLength = 2000;
    private const int MaxSourceBytes = 512 * 1024;

    public static IngestEvent Build(
        Exception exception,
        HttpContext? httpContext,
        BugTrackOptions options,
        string? contentRoot)
    {
        var frames = BuildFrames(exception, contentRoot);
        var origin = frames.FirstOrDefault(frame => !string.IsNullOrEmpty(frame.Filename)) ?? frames.FirstOrDefault();
        var function = origin?.Function;

        var environment = string.IsNullOrWhiteSpace(options.Environment)
            ? "production"
            : options.Environment.Trim();

        return new IngestEvent
        {
            EventId = Guid.NewGuid().ToString("D"),
            Level = IsFatal(exception) ? "fatal" : "error",
            Environment = environment,
            Platform = "csharp",
            Framework = "aspnetcore",
            Release = BlankToNull(options.Release),
            Culprit = function,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Transaction = Transaction(httpContext),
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
            Request = RequestOf(httpContext),
            User = UserOf(httpContext),
            Runtime = new IngestRuntime
            {
                Name = "dotnet",
                Version = Environment.Version.ToString(),
                OsName = RuntimeInformation.OSDescription,
                Framework = "ASP.NET Core",
            },
            Extra = origin == null ? null : new IngestExtra
            {
                ErrorFileDetails = new IngestErrorFile
                {
                    ErrorFile = origin.Filename,
                    ErrorLine = origin.LineNumber,
                    PreContext = origin.PreContext,
                    ContextLine = origin.ContextLine,
                    PostContext = origin.PostContext,
                },
            },
            Sdk = new IngestSdk
            {
                Name = BugTrack.SdkName,
                Version = BugTrack.Version,
            },
        };
    }

    private static List<IngestFrame> BuildFrames(Exception exception, string? contentRoot)
    {
        var frames = new List<IngestFrame>();
        var trace = new StackTrace(exception, fNeedFileInfo: true);

        foreach (var frame in trace.GetFrames() ?? Array.Empty<StackFrame>())
        {
            var method = frame.GetMethod();
            if (method == null || IsNoise(method))
                continue;

            var file = frame.GetFileName() ?? "";
            var line = frame.GetFileLineNumber();
            var relative = Relative(file, contentRoot);
            var snippet = SourceSnippet(file, line);
            var className = FormatClass(method);

            var dto = new IngestFrame
            {
                Filename = BlankToNull(relative),
                Function = FormatFunction(method),
                ClassName = className,
                LineNumber = line,
                InApp = IsInApp(relative, className),
            };

            if (snippet.Found)
            {
                dto.ContextLine = snippet.Line;
                dto.PreContext = snippet.Pre;
                dto.PostContext = snippet.Post;
            }

            frames.Add(dto);
            if (frames.Count >= MaxFrames)
                break;
        }

        return frames;
    }

    private static bool IsNoise(MethodBase method)
    {
        var type = method.DeclaringType;
        if (type == null)
            return false;

        if (type.Assembly == typeof(BugTrackPayloadBuilder).Assembly)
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
                var owner = typeName[..marker];
                var original = typeName[nameStart..nameEnd];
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
        if (string.IsNullOrEmpty(name))
            return null;

        var marker = name.IndexOf("+<", StringComparison.Ordinal);
        if (marker > 0)
            return name[..marker];

        return name;
    }

    private static bool IsInApp(string? file, string? typeName)
    {
        if (!string.IsNullOrEmpty(file))
        {
            var path = file.Replace('\\', '/');
            if (path.Contains("/.nuget/", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.Contains("/dotnet/shared/", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.Contains("/Microsoft.NETCore.App/", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        if (string.IsNullOrEmpty(typeName))
            return false;

        return !typeName.StartsWith("System.", StringComparison.Ordinal)
            && !typeName.StartsWith("Microsoft.", StringComparison.Ordinal);
    }

    private static string Relative(string file, string? contentRoot)
    {
        if (file.Length == 0)
            return "";

        var normalized = file.Replace('\\', '/');
        if (string.IsNullOrEmpty(contentRoot))
            return normalized;

        var root = contentRoot.Replace('\\', '/').TrimEnd('/') + "/";
        if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return normalized[root.Length..];

        return normalized;
    }

    private static (string[] Pre, string Line, string[] Post, bool Found) SourceSnippet(string file, int line)
    {
        if (file.Length == 0 || line < 1 || !File.Exists(file))
            return (Array.Empty<string>(), "", Array.Empty<string>(), false);

        try
        {
            if (new FileInfo(file).Length > MaxSourceBytes)
                return (Array.Empty<string>(), "", Array.Empty<string>(), false);

            var lines = File.ReadAllLines(file);
            if (line > lines.Length)
                return (Array.Empty<string>(), "", Array.Empty<string>(), false);

            var start = Math.Max(1, line - ContextLines);
            var end = Math.Min(lines.Length, line + ContextLines);
            var pre = new string[line - start];
            for (var n = start; n < line; n++)
                pre[n - start] = lines[n - 1];

            var post = new string[end - line];
            for (var n = line + 1; n <= end; n++)
                post[n - line - 1] = lines[n - 1];

            return (pre, lines[line - 1], post, true);
        }
        catch (IOException)
        {
            return (Array.Empty<string>(), "", Array.Empty<string>(), false);
        }
        catch (UnauthorizedAccessException)
        {
            return (Array.Empty<string>(), "", Array.Empty<string>(), false);
        }
    }

    private static string? Transaction(HttpContext? httpContext)
    {
        if (httpContext == null)
            return null;

        var method = httpContext.Request.Method.ToUpperInvariant();
        if (httpContext.GetEndpoint() is RouteEndpoint route && !string.IsNullOrEmpty(route.RoutePattern.RawText))
            return method + " /" + route.RoutePattern.RawText.TrimStart('/');

        var path = (httpContext.Request.PathBase + httpContext.Request.Path).ToString().TrimStart('/');
        return path.Length == 0 ? method : method + " /" + path;
    }

    private static IngestRequest? RequestOf(HttpContext? httpContext)
    {
        if (httpContext == null)
            return null;

        var request = httpContext.Request;
        return new IngestRequest
        {
            Method = request.Method,
            Url = $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}",
        };
    }

    private static IngestUser? UserOf(HttpContext? httpContext)
    {
        var user = httpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
            return null;

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value;
        var email = user.FindFirst(ClaimTypes.Email)?.Value
            ?? user.FindFirst("email")?.Value;

        if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(email))
            return null;

        return new IngestUser
        {
            Id = BlankToNull(id),
            Email = BlankToNull(email),
        };
    }

    private static string MessageOf(Exception exception)
    {
        var message = exception.Message?.Trim() ?? "";
        if (message.Length == 0)
            message = exception.GetType().FullName ?? exception.GetType().Name;

        return message.Length <= MaxMessageLength ? message : message[..MaxMessageLength];
    }

    private static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or AccessViolationException or StackOverflowException;

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
