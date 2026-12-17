using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CiplNew.BugTracking;

/// <summary>Registers AppRadar exception reporting on an ASP.NET Core host.</summary>
public static class BugTrackExtensions
{
    private const string Marker = "CiplNew.BugTracking.Middleware";

    /// <summary>
    /// Reads <c>BugTrack</c> configuration and <c>BUGTRACK_*</c> environment variables,
    /// and reports unhandled exceptions.
    /// </summary>
    public static IServiceCollection AddBugTracking(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddBugTracking(options => BugTrackOptions.Apply(options, configuration));
    }

    /// <summary>Registers reporting with options set in <paramref name="configure"/>.</summary>
    public static IServiceCollection AddBugTracking(this IServiceCollection services, Action<BugTrackOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new BugTrackOptions();
        configure(options);
        services.AddSingleton(options);
        services.AddSingleton<BugTrackReporter>();
        services.AddSingleton<IStartupFilter, BugTrackStartupFilter>();
        return services;
    }

    /// <summary>
    /// Adds the reporting middleware if <see cref="AddBugTracking(IServiceCollection, IConfiguration)"/> has run.
    /// Safe to call when the startup filter already added it.
    /// </summary>
    public static IApplicationBuilder UseBugTracking(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var reporter = app.ApplicationServices.GetService<BugTrackReporter>();
        if (reporter is null)
        {
            throw new InvalidOperationException(
                "BugTrack is not registered. Call builder.Services.AddBugTracking(...) before app.UseBugTracking().");
        }

        var env = app.ApplicationServices.GetService<IWebHostEnvironment>();
        if (env is not null && env.ContentRootPath.Length > 0)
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
