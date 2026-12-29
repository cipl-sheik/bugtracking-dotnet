using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace CiplNew.BugTracking.Tests;

public class BugTrackDiagnosticsTests
{
    [Fact]
    public async Task Diagnostics_reports_an_exception_the_error_page_swallowed()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(new BugTrackReporter(Options(), handler));
        var exception = new InvalidOperationException("shown on the error page");
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("shop.local");
        context.Request.Path = "/checkout";

        var reporter = new BugTrackReporter(Options(), handler);
        var middleware = new BugTrackMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(context, reporter);
        reporter.Flush(TimeSpan.FromSeconds(2));
        Assert.Empty(handler.Bodies);

        BugTrack.Bind(reporter);
        BugTrackExceptionDiagnostics.OnEvent(
            "Microsoft.AspNetCore.Diagnostics.UnhandledException",
            new { httpContext = context, exception });
        reporter.Flush(TimeSpan.FromSeconds(2));

        Assert.Single(handler.Bodies);
        Assert.Contains("shown on the error page", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"framework\":\"aspnetcore\"", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("shop.local", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("checkout", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Diagnostics_and_middleware_report_the_same_exception_once()
    {
        using var handler = new RecordingHandler();
        var reporter = new BugTrackReporter(Options(), handler);
        BugTrack.Bind(reporter);
        var exception = new InvalidOperationException("once from both paths");
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/pay";

        reporter.Report(exception, BugTrackWebHost.Snapshot(context));
        BugTrackExceptionDiagnostics.OnEvent(
            "Microsoft.AspNetCore.Diagnostics.HandledException",
            new { httpContext = context, exception });
        reporter.Flush(TimeSpan.FromSeconds(2));

        Assert.Single(handler.Bodies);
    }

    [Fact]
    public void Diagnostic_listener_reaches_the_reporter()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(new BugTrackReporter(Options(), handler));
        BugTrackExceptionDiagnostics.Subscribe();
        var exception = new InvalidOperationException("from the listener");

        using (var listener = new DiagnosticListener("Microsoft.AspNetCore"))
        {
            listener.Write(
                "Microsoft.AspNetCore.Diagnostics.HandledException",
                new { httpContext = new DefaultHttpContext(), exception });
        }

        BugTrack.Flush(TimeSpan.FromSeconds(2));
        Assert.Contains(handler.Bodies, body => body.Contains("from the listener", StringComparison.Ordinal));
    }

    [Fact]
    public void Diagnostics_log_status_and_omit_the_api_key()
    {
        var previous = Environment.GetEnvironmentVariable("BUGTRACK_DIAGNOSTICS");
        var error = Console.Error;
        var writer = new StringWriter();
        Environment.SetEnvironmentVariable("BUGTRACK_DIAGNOSTICS", "true");
        Console.SetError(writer);
        try
        {
            using var handler = new RecordingHandler();
            var reporter = new BugTrackReporter(Options(), handler);
            reporter.Report(new InvalidOperationException("logged"));
            reporter.Flush(TimeSpan.FromSeconds(2));

            var text = writer.ToString();
            Assert.Contains("exception observed: System.InvalidOperationException", text, StringComparison.Ordinal);
            Assert.Contains("ingest response: 202", text, StringComparison.Ordinal);
            Assert.DoesNotContain("btk_pre_secret", text, StringComparison.Ordinal);
        }
        finally
        {
            Console.SetError(error);
            Environment.SetEnvironmentVariable("BUGTRACK_DIAGNOSTICS", previous);
        }
    }

    [Fact]
    public void Logged_server_exceptions_are_captured_once()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(new BugTrackReporter(Options(), handler));
        var exception = new InvalidOperationException("logged by the host");

        BugTrackLoggerProvider.BugTrackErrorLogger.Instance.Log(
            Microsoft.Extensions.Logging.LogLevel.Error,
            default,
            "state",
            exception,
            (_, _) => "logged by the host");
        BugTrackLoggerProvider.BugTrackErrorLogger.Instance.Log(
            Microsoft.Extensions.Logging.LogLevel.Error,
            default,
            "state",
            exception,
            (_, _) => "logged by the host");
        BugTrack.Flush(TimeSpan.FromSeconds(2));

        Assert.Single(handler.Bodies);
        Assert.Contains("logged by the host", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Browser_reports_the_same_console_error_once()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(new BugTrackReporter(Options(), handler));

        BugTrackBrowser.NotifyBrowserError("Unhandled exception rendering component: boom", "System.InvalidOperationException: boom");
        BugTrackBrowser.NotifyBrowserError("Unhandled exception rendering component: boom", "System.InvalidOperationException: boom");
        BugTrack.Flush(TimeSpan.FromSeconds(2));

        Assert.Single(handler.Bodies);
        Assert.Contains("boom", handler.Bodies[0], StringComparison.Ordinal);
    }

    private static BugTrackOptions Options() => new()
    {
        Enabled = true,
        Url = "https://appradar.colanapps.in/api/v1/ingest",
        Key = "btk_pre_secret",
        Environment = "staging",
        BackgroundSend = false,
    };

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            SendAsync(request, cancellationToken).GetAwaiter().GetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(System.Net.HttpStatusCode.Accepted);
        }
    }
}
