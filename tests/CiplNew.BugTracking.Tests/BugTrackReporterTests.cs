using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace CiplNew.BugTracking.Tests;

public class BugTrackReporterTests
{
    [Fact]
    public void Report_posts_the_ingest_contract()
    {
        using var handler = new RecordingHandler();
        var reporter = Reporter(handler);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("app.local");
        context.Request.Path = "/pay";
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-7"),
            new Claim(ClaimTypes.Email, "a@b.c"),
        }, authenticationType: "test"));

        Exception thrown;
        try
        {
            throw new InvalidOperationException("payment gateway timeout");
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        reporter.Report(thrown, BugTrackWebHost.Snapshot(context));

        Assert.Single(handler.Bodies);
        Assert.Equal("https://appradar.colanapps.in/api/v1/ingest", handler.Uris[0].ToString());
        Assert.Equal("btk_pre_secret", handler.Headers[0]["X-BugTrack-Key"]);
        Assert.Equal("Bearer btk_pre_secret", handler.Headers[0]["Authorization"]);

        using var doc = JsonDocument.Parse(handler.Bodies[0]);
        var root = doc.RootElement;
        Assert.Equal("csharp", root.GetProperty("platform").GetString());
        Assert.Equal("aspnetcore", root.GetProperty("framework").GetString());
        Assert.Equal("error", root.GetProperty("level").GetString());
        Assert.Equal("staging", root.GetProperty("environment").GetString());
        Assert.Equal("bugtrack-dotnet", root.GetProperty("sdk").GetProperty("name").GetString());
        Assert.Equal(typeof(BugTrack).Assembly.GetName().Version!.ToString(3),
            root.GetProperty("sdk").GetProperty("version").GetString());
        Assert.Equal("System.InvalidOperationException", root.GetProperty("exception").GetProperty("type").GetString());
        Assert.Equal("payment gateway timeout", root.GetProperty("exception").GetProperty("message").GetString());
        Assert.Equal("POST /pay", root.GetProperty("transaction").GetString());
        Assert.Equal("https://app.local/pay", root.GetProperty("request").GetProperty("url").GetString());
        Assert.Equal("user-7", root.GetProperty("user").GetProperty("id").GetString());
        Assert.Equal("a@b.c", root.GetProperty("user").GetProperty("email").GetString());
        var stackText = root.GetProperty("stacktrace").GetRawText();
        Assert.Contains("Report_posts_the_ingest_contract", stackText, StringComparison.Ordinal);
        Assert.Contains("BugTrackReporterTests.cs", stackText, StringComparison.Ordinal);

        var contextLine = "";
        foreach (var frame in root.GetProperty("stacktrace").EnumerateArray())
        {
            if (frame.TryGetProperty("context_line", out var line))
                contextLine += line.GetString();
        }

        Assert.Contains("payment gateway timeout", contextLine, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_sends_the_same_exception_once()
    {
        using var handler = new RecordingHandler();
        var reporter = Reporter(handler);
        var exception = new InvalidOperationException("once");

        reporter.Report(exception);
        reporter.Report(exception);

        Assert.Single(handler.Bodies);
    }

    [Fact]
    public void Report_skips_when_disabled_or_the_key_is_missing()
    {
        using var disabled = new RecordingHandler();
        Reporter(disabled, enabled: false).Report(new InvalidOperationException("x"));

        using var missingKey = new RecordingHandler();
        new BugTrackReporter(new BugTrackOptions { Enabled = true, Key = "  " }, missingKey)
            .Report(new InvalidOperationException("x"));

        Assert.Empty(disabled.Bodies);
        Assert.Empty(missingKey.Bodies);
    }

    [Fact]
    public void Report_includes_client_http_errors_and_skips_aborted_requests()
    {
        using var handler = new RecordingHandler();
        var reporter = Reporter(handler);
        reporter.Report(new NotFoundException());

        var context = new DefaultHttpContext();
        context.RequestAborted = new CancellationToken(canceled: true);
        reporter.Report(new OperationCanceledException(), BugTrackWebHost.Snapshot(context));
        reporter.Report(new InvalidOperationException("kept"));
        reporter.Report(new ServerException());

        Assert.Equal(3, handler.Bodies.Count);
        Assert.Contains("missing", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"status\":404", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("kept", handler.Bodies[1], StringComparison.Ordinal);
        Assert.Contains("unavailable", handler.Bodies[2], StringComparison.Ordinal);
        Assert.Contains("\"status\":500", handler.Bodies[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Middleware_reports_error_response_without_exception()
    {
        using var handler = new RecordingHandler();
        var middleware = new BugTrackMiddleware(context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(new DefaultHttpContext(), Reporter(handler));

        Assert.Single(handler.Bodies);
        Assert.Contains("\"status\":403", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Middleware_does_not_report_successful_response()
    {
        using var handler = new RecordingHandler();
        var middleware = new BugTrackMiddleware(context =>
        {
            context.Response.StatusCode = 200;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(new DefaultHttpContext(), Reporter(handler));

        Assert.Empty(handler.Bodies);
    }

    [Fact]
    public void Report_skips_ignored_type_names()
    {
        using var handler = new RecordingHandler();
        var options = Options();
        options.Ignore.Add("InvalidOperationException");
        var reporter = new BugTrackReporter(options, handler);

        reporter.Report(new InvalidOperationException("skip"));

        Assert.Empty(handler.Bodies);
    }

    [Fact]
    public void Report_swallows_http_failures()
    {
        var reporter = new BugTrackReporter(Options(), new ThrowingHandler());

        reporter.Report(new InvalidOperationException("boom"));
    }

    [Fact]
    public void Capture_uses_the_bound_reporter()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(Reporter(handler));

        BugTrack.Capture(new InvalidOperationException("manual"));

        Assert.Single(handler.Bodies);
        Assert.Contains("manual", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Middleware_reports_and_rethrows()
    {
        using var handler = new RecordingHandler();
        var middleware = new BugTrackMiddleware(_ => throw new InvalidOperationException("escaped"));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            middleware.InvokeAsync(new DefaultHttpContext(), Reporter(handler)));

        Assert.Equal("escaped", thrown.Message);
        Assert.Single(handler.Bodies);
    }

    [Fact]
    public async Task Middleware_reports_an_exception_already_handled_downstream()
    {
        using var handler = new RecordingHandler();
        var middleware = new BugTrackMiddleware(context =>
        {
            context.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
            {
                Error = new InvalidOperationException("handled"),
            });
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(new DefaultHttpContext(), Reporter(handler));

        Assert.Single(handler.Bodies);
        Assert.Contains("handled", handler.Bodies[0], StringComparison.Ordinal);
    }

    private static BugTrackReporter Reporter(HttpMessageHandler handler, bool enabled = true) =>
        new(Options(enabled), handler);

    private static BugTrackOptions Options(bool enabled = true) => new()
    {
        Enabled = enabled,
        Url = "https://appradar.colanapps.in/api/v1/ingest",
        Key = "btk_pre_secret",
        Environment = "staging",
    };

    private sealed class NotFoundException : Exception
    {
        public NotFoundException()
            : base("missing")
        {
        }

        public int StatusCode => 404;
    }

    private sealed class ServerException : Exception
    {
        public ServerException()
            : base("unavailable")
        {
        }

        public int StatusCode => 500;
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();

        public List<Uri> Uris { get; } = new();

        public List<Dictionary<string, string>> Headers { get; } = new();

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            SendAsync(request, cancellationToken).GetAwaiter().GetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in request.Headers)
                headers[header.Key] = string.Join(",", header.Value);

            Uris.Add(request.RequestUri ?? new Uri("http://invalid"));
            Headers.Add(headers);
            Bodies.Add(request.Content == null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken));

            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent("""{"event_id":1}"""),
            };
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("ingest down");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("ingest down");
    }
}
