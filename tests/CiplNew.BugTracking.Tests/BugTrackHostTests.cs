using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace CiplNew.BugTracking.Tests;

public class BugTrackHostTests
{
    [Fact]
    public async Task Add_and_use_bug_tracking_can_start()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddBugTracking(options =>
        {
            options.Enabled = false;
            options.Key = "btk_pre_secret";
        });

        var app = builder.Build();
        app.UseBugTracking();
        app.MapGet("/boom", () =>
        {
            throw new InvalidOperationException("sample");
        });

        await app.StartAsync();
        await app.StopAsync();
    }
}
