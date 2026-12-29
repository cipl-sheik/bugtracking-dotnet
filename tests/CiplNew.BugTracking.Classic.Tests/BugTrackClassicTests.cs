using System.Collections.Specialized;
using System.Net;
using System.Net.Http;
using System.Web;
using System.Web.Script.Serialization;
using Xunit;

namespace CiplNew.BugTracking.Classic.Tests;

public class BugTrackClassicTests
{
    [Fact]
    public void Capture_reports_the_original_exception_from_application_error_once()
    {
        using var handler = new RecordingHandler();
        BugTrack.Bind(Reporter(handler));
        var exception = new InvalidOperationException("checkout failed: café 🚀");
        var context = new HttpContext(new HttpRequest("", "https://app.local/pay", "secret=private"),
            new HttpResponse(TextWriter.Null));
        var previous = HttpContext.Current;
        try
        {
            HttpContext.Current = context;
            context.AddError(new HttpUnhandledException("ASP.NET wrapper", exception));
            BugTrack.Capture(context.Server.GetLastError());
            BugTrack.Capture(exception);
            BugTrack.Capture(null);
            BugTrack.Flush(TimeSpan.FromSeconds(2));
            Assert.NotNull(context.Server.GetLastError());
        }
        finally
        {
            HttpContext.Current = previous;
        }

        var body = Assert.Single(handler.Bodies);
        Assert.Equal("btk_pre_secret", handler.ProjectKey);
        Assert.Equal("Bearer btk_pre_secret", handler.Authorization);
        var payload = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(body);
        Assert.Equal("csharp", payload["platform"]);
        Assert.Equal("aspnet", payload["framework"]);
        Assert.Equal("GET /pay", payload["transaction"]);
        Assert.False(payload.ContainsKey("release"));
        var error = Child(payload, "exception");
        Assert.Equal("System.InvalidOperationException", error["type"]);
        Assert.Equal("checkout failed: café 🚀", error["message"]);
        Assert.Equal("https://app.local/pay", Child(payload, "request")["url"]);
        Assert.Equal("dotnet-framework", Child(payload, "runtime")["name"]);
        Assert.Equal("bugtrack-dotnet", Child(payload, "sdk")["name"]);
    }

    [Fact]
    public void Report_sends_classic_client_and_server_errors_with_status_codes()
    {
        using var handler = new RecordingHandler();
        var reporter = Reporter(handler);
        reporter.Report(new HttpException(404, "missing"));
        reporter.Report(new HttpException(503, "unavailable"));
        reporter.Flush(TimeSpan.FromSeconds(2));

        Assert.Equal(2, handler.Bodies.Count);
        var missing = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(handler.Bodies[0]);
        Assert.Equal("missing", Child(missing, "exception")["message"]);
        Assert.Equal(404, Convert.ToInt32(Child(missing, "response")["status"]));

        var payload = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(handler.Bodies[1]);
        Assert.Equal("unavailable", Child(payload, "exception")["message"]);
        Assert.Equal(503, Convert.ToInt32(Child(payload, "response")["status"]));
        Assert.False(payload.ContainsKey("request"));
    }

    [Fact]
    public void Web_config_values_override_environment_and_can_list_ignored_types()
    {
        var settings = new NameValueCollection
        {
            ["BugTrack:Url"] = "https://config.example",
            ["BugTrack:TimeoutMs"] = "500",
            ["BugTrack:Ignore"] = " NotFoundException, ,System.NotSupportedException,NotFoundException",
        };
        var environment = new Dictionary<string, string>
        {
            ["BUGTRACK_URL"] = "https://env.example",
            ["BUGTRACK_KEY"] = "btk_environment_secret",
            ["BUGTRACK_ENABLED"] = "off",
            ["BUGTRACK_ENVIRONMENT"] = "staging",
        };

        var options = new BugTrackOptions();
        options.ApplyClassicSettings(settings, key => environment.TryGetValue(key, out var value) ? value : null);

        Assert.Equal("https://config.example", options.Url);
        Assert.Equal("btk_environment_secret", options.Key);
        Assert.Equal("staging", options.Environment);
        Assert.False(options.Enabled);
        Assert.Equal(500, options.TimeoutMs);
        Assert.Equal(new[] { "NotFoundException", "System.NotSupportedException" }, options.Ignore);
    }

    private static BugTrackReporter Reporter(HttpMessageHandler handler) =>
        new(new BugTrackOptions { Key = "btk_pre_secret", Url = "https://app.example", BackgroundSend = false }, handler);

    private static Dictionary<string, object> Child(Dictionary<string, object> payload, string key) =>
        Assert.IsType<Dictionary<string, object>>(payload[key]);

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();
        public string? ProjectKey { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ProjectKey = request.Headers.GetValues("X-BugTrack-Key").Single();
            Authorization = request.Headers.Authorization?.ToString();
            Bodies.Add(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
