using System.Reflection;

internal class StartupHook
{
    public static void Initialize()
    {
        try
        {
            TryEnableAspNetCore();
            CiplNew.BugTracking.BugTrack.Initialize();
        }
        catch (Exception)
        {
            // A startup hook must not stop the process.
        }
    }

    private static void TryEnableAspNetCore()
    {
        const string name = "CiplNew.BugTracking.AspNetCore";
        if (!TryLoadAspNetCore(name))
            return;

        var current = Environment.GetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES");
        if (string.IsNullOrEmpty(current))
            Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", name);
        else if (current.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
            Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", current + ";" + name);
    }

    private static bool TryLoadAspNetCore(string name)
    {
        try
        {
            Assembly.Load(new AssemblyName(name));
            return true;
        }
        catch (Exception)
        {
            var path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
            if (!File.Exists(path))
                return false;

            try
            {
                Assembly.LoadFrom(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
