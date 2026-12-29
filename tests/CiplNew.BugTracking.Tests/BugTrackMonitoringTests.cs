using System.Net;
using System.Text.Json;
using Xunit;

namespace CiplNew.BugTracking.Tests;

public class BugTrackMonitoringTests
{
    [Fact]
    public void Capture_includes_breadcrumbs_tags_and_inner_exceptions()
    {
        using var handler = new RecordingHandler();
        var reporter = Reporter(handler);
        BugTrack.Bind(reporter);
        using (BugTrack.PushScope())
        {
            BugTrack.AddBreadcrumb("opened checkout", "ui", "info");
            BugTrack.SetTag("feature", "pay");
            reporter.Report(new InvalidOperationException("outer", new TimeoutException("inner wait")));
            reporter.Flush(TimeSpan.FromSeconds(2));
        }

        Assert.Single(handler.Bodies);
        using var doc = JsonDocument.Parse(handler.Bodies[0]);
        var root = doc.RootElement;
        Assert.Equal("pay", root.GetProperty("tags").GetProperty("feature").GetString());
        Assert.Contains("opened checkout", root.GetProperty("breadcrumbs").GetRawText(), StringComparison.Ordinal);
        Assert.Contains("TimeoutException", root.GetProperty("extra").GetProperty("inner_exceptions").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureMessage_posts_a_message_event()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(Reporter(handler));

        BugTrack.CaptureMessage("disk almost full", "warning");
        BugTrack.Flush(TimeSpan.FromSeconds(2));

        Assert.Single(handler.Bodies);
        Assert.Contains("\"type\":\"Message\"", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("disk almost full", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"level\":\"warning\"", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Middleware_posts_a_transaction_when_tracing_is_enabled()
    {
        using var handler = new RecordingHandler();
        var options = Options();
        options.TracesSampleRate = 1;
        var reporter = new BugTrackReporter(options, handler);
        BugTrack.Bind(reporter);
        var middleware = new BugTrackMiddleware(context =>
        {
            context.Response.StatusCode = 200;
            return Task.CompletedTask;
        });

        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        http.Request.Method = "GET";
        http.Request.Path = "/health";
        await middleware.InvokeAsync(http, reporter);
        reporter.Flush(TimeSpan.FromSeconds(2));

        Assert.Contains(handler.Uris, uri => uri.AbsolutePath.Contains("/performance/transactions", StringComparison.Ordinal));
        Assert.Contains(handler.Bodies, body => body.Contains("transaction_name", StringComparison.Ordinal));
    }

    [Fact]
    public void Request_query_redacts_secret_values()
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Scheme = "https";
        context.Request.Host = new Microsoft.AspNetCore.Http.HostString("app.local");
        context.Request.Path = "/pay";
        context.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?token=abc&page=2");

        var snapshot = BugTrackWebHost.Snapshot(context);

        Assert.Equal("https://app.local/pay", snapshot!.Request!.Url);
        Assert.Equal(BugTrackPii.Filtered, snapshot.Request.Query!["token"]);
        Assert.Equal("2", snapshot.Request.Query["page"]);
    }

    private static BugTrackReporter Reporter(HttpMessageHandler handler) => new(Options(), handler);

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
        public List<Uri> Uris { get; } = new();

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            SendAsync(request, cancellationToken).GetAwaiter().GetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uris.Add(request.RequestUri ?? new Uri("http://invalid"));
            Bodies.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
