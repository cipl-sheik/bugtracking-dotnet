using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

[assembly: HostingStartup(typeof(CiplNew.BugTracking.BugTrackHostingStartup))]

namespace CiplNew.BugTracking;

/// <summary>Loaded when ASPNETCORE_HOSTINGSTARTUPASSEMBLIES names this assembly.</summary>
public sealed class BugTrackHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureServices((context, services) =>
        {
            if (context.Configuration != null)
                services.AddBugTracking(context.Configuration);
        });
    }
}
