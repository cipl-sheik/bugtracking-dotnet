using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CiplNew.BugTracking;

/// <summary>Registers AppRadar exception reporting on an ASP.NET Core host.</summary>
public static class BugTrackExtensions
{
    private const string Marker = "CiplNew.BugTracking.Middleware";

    /// <summary>Reads BugTrack configuration and BUGTRACK_* environment variables.</summary>
    public static IServiceCollection AddBugTracking(this IServiceCollection services, IConfiguration configuration)
    {
        if (configuration == null)
            throw new ArgumentNullException(nameof(configuration));

        return services.AddBugTracking(options => BugTrackOptions.Apply(options, configuration));
    }

    /// <summary>Registers reporting with options set in <paramref name="configure"/>.</summary>
    public static IServiceCollection AddBugTracking(this IServiceCollection services, Action<BugTrackOptions> configure)
    {
        if (services == null)
            throw new ArgumentNullException(nameof(services));
        if (configure == null)
            throw new ArgumentNullException(nameof(configure));

        for (var i = services.Count - 1; i >= 0; i--)
        {
            var descriptor = services[i];
            if (descriptor.ServiceType == typeof(BugTrackOptions)
                || descriptor.ServiceType == typeof(BugTrackReporter)
                || descriptor.ImplementationType == typeof(BugTrackStartupFilter)
                || (descriptor.ServiceType == typeof(ILoggerProvider) && descriptor.ImplementationInstance is BugTrackLoggerProvider))
            {
                services.RemoveAt(i);
            }
        }

        BugTrackAspNetCore.Start();
        var options = new BugTrackOptions();
        configure(options);
        var reporter = new BugTrackReporter(options);
        BugTrack.Bind(reporter);
        BugTrack.AttachProcessHooks();

        services.AddSingleton(options);
        services.AddSingleton(reporter);
        services.AddSingleton<ILoggerProvider>(BugTrackLoggerProvider.Instance);
        services.AddSingleton<IStartupFilter, BugTrackStartupFilter>();
        return services;
    }

    /// <summary>Adds the reporting middleware. Safe when the startup filter already added it.</summary>
    public static IApplicationBuilder UseBugTracking(this IApplicationBuilder app)
    {
        if (app == null)
            throw new ArgumentNullException(nameof(app));

        var reporter = app.ApplicationServices.GetService<BugTrackReporter>();
        if (reporter == null)
        {
            throw new InvalidOperationException(
                "BugTrack is not registered. Call services.AddBugTracking(...) before app.UseBugTracking().");
        }

#if NETCOREAPP3_0_OR_GREATER
        var env = app.ApplicationServices.GetService<IWebHostEnvironment>();
#else
        var env = app.ApplicationServices.GetService<IHostingEnvironment>();
#endif
        if (env != null && env.ContentRootPath.Length > 0)
            reporter.SetContentRoot(env.ContentRootPath);

        BugTrack.Bind(reporter);

        if (app.Properties.ContainsKey(Marker))
            return app;

        app.Properties[Marker] = true;
        return app.UseMiddleware<BugTrackMiddleware>();
    }

    private sealed class BugTrackStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.UseBugTracking();
                next(app);
            };
        }
    }
}
