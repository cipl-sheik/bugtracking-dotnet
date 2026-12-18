using Microsoft.Extensions.Configuration;

namespace CiplNew.BugTracking;

public sealed partial class BugTrackOptions
{
    /// <summary>
    /// Copies BugTrack configuration and BUGTRACK_* environment variables.
    /// A set BugTrack value wins over the matching environment variable.
    /// </summary>
    public static void Apply(BugTrackOptions options, IConfiguration configuration)
    {
        if (options == null)
            throw new ArgumentNullException(nameof(options));
        if (configuration == null)
            throw new ArgumentNullException(nameof(configuration));

        var section = configuration.GetSection("BugTrack");
        options.ApplyValues(
            name => section[name],
            name => configuration[name],
            section.GetSection("Ignore").GetChildren().Select(child => child.Value),
            configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"]);
    }
}
