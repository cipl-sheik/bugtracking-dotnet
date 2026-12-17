using Microsoft.Extensions.Configuration;
using Xunit;

namespace CiplNew.BugTracking.Tests;

public class BugTrackEndpointTests
{
    [Fact]
    public void Resolve_appends_ingest_path()
    {
        var url = BugTrackEndpoint.Resolve(new BugTrackOptions
        {
            Url = "https://appradar.colanapps.in",
            Key = "btk_pre_secret",
        }, out var key);

        Assert.Equal("https://appradar.colanapps.in/api/v1/ingest", url);
        Assert.Equal("btk_pre_secret", key);
    }

    [Fact]
    public void Resolve_keeps_a_full_ingest_url()
    {
        var url = BugTrackEndpoint.Resolve(new BugTrackOptions
        {
            Url = "https://appradar.example/api/v1/ingest",
            Key = "btk_pre_secret",
        }, out _);

        Assert.Equal("https://appradar.example/api/v1/ingest", url);
    }

    [Fact]
    public void Resolve_uses_the_dsn_user_as_the_key()
    {
        var url = BugTrackEndpoint.Resolve(new BugTrackOptions
        {
            Dsn = "http://btk_pre_secret@127.0.0.1:8080/1",
            Key = "ignored-when-dsn-has-a-user",
        }, out var key);

        Assert.Equal("http://127.0.0.1:8080/api/v1/ingest", url);
        Assert.Equal("btk_pre_secret", key);
    }

    [Fact]
    public void Resolve_defaults_the_url_when_nothing_is_set()
    {
        var url = BugTrackEndpoint.Resolve(new BugTrackOptions(), out var key);

        Assert.Equal(BugTrackEndpoint.DefaultUrl, url);
        Assert.Equal("", key);
    }

    [Fact]
    public void Apply_reads_bugtrack_environment_variables()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BUGTRACK_URL"] = "http://10.0.0.8:8080",
            ["BUGTRACK_KEY"] = "btk_pre_secret",
            ["BUGTRACK_ENVIRONMENT"] = "staging",
            ["BUGTRACK_ENABLED"] = "false",
        }).Build();

        var options = new BugTrackOptions();
        BugTrackOptions.Apply(options, configuration);

        Assert.False(options.Enabled);
        Assert.Equal("http://10.0.0.8:8080", options.Url);
        Assert.Equal("btk_pre_secret", options.Key);
        Assert.Equal("staging", options.Environment);
    }

    [Fact]
    public void Apply_prefers_the_bugtrack_section()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BugTrack:Url"] = "http://section",
            ["BUGTRACK_URL"] = "http://env",
            ["BugTrack:Ignore:0"] = "System.InvalidOperationException",
        }).Build();

        var options = new BugTrackOptions();
        BugTrackOptions.Apply(options, configuration);

        Assert.Equal("http://section", options.Url);
        Assert.Contains("System.InvalidOperationException", options.Ignore);
    }
}
