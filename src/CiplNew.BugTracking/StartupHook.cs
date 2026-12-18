using System.Reflection;

internal class StartupHook
{
    public static void Initialize()
    {
        CiplNew.BugTracking.BugTrackLog.Write("startup hook loaded");
        try
        {
            TryEnableAspNetCore();
            CiplNew.BugTracking.BugTrack.Initialize();
        }
        catch (Exception ex)
        {
            CiplNew.BugTracking.BugTrackLog.Write("startup hook failed: " + ex.GetType().Name);
        }
    }

    private static void TryEnableAspNetCore()
    {
        const string name = "CiplNew.BugTracking.AspNetCore";
        var assembly = TryLoadAspNetCore(name);
        if (assembly == null)
        {
            CiplNew.BugTracking.BugTrackLog.Write("aspnetcore helper not present");
            return;
        }

        CiplNew.BugTracking.BugTrackLog.Write("aspnetcore helper loaded");
        try
        {
            assembly.GetType("CiplNew.BugTracking.BugTrackAspNetCore")
                ?.GetMethod("Start")
                ?.Invoke(null, null);
        }
        catch (Exception ex)
        {
            CiplNew.BugTracking.BugTrackLog.Write("aspnetcore helper failed: " + ex.GetType().Name);
        }

        var current = Environment.GetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES");
        if (string.IsNullOrEmpty(current))
            Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", name);
        else if (current.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
            Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", current + ";" + name);
    }

    private static Assembly? TryLoadAspNetCore(string name)
    {
        try
        {
            return Assembly.Load(new AssemblyName(name));
        }
        catch (Exception)
        {
            var path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
            if (!File.Exists(path))
                return null;

            try
            {
                return Assembly.LoadFrom(path);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
