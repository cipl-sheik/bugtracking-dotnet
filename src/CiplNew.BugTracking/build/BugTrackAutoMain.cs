using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

public static class BugTrackAutoMain
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            const string name = "CiplNew.BugTracking.AspNetCore";
            var current = Environment.GetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES");
            if (string.IsNullOrEmpty(current))
                Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", name);
            else if (current.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
                Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", current + ";" + name);

            CiplNew.BugTracking.BugTrack.Initialize();
        }
        catch (Exception)
        {
        }

        InvokeUserMain(args);
    }

    private static void InvokeUserMain(string[] args)
    {
        var entry = Assembly.GetEntryAssembly();
        if (entry == null)
            return;

        MethodInfo found = null;
        foreach (var type in entry.GetTypes())
        {
            if (type == typeof(BugTrackAutoMain))
                continue;

            foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (method.Name != "Main" && method.Name != "<Main>$")
                    continue;

                var parameters = method.GetParameters();
                if (parameters.Length > 1)
                    continue;
                if (parameters.Length == 1 && parameters[0].ParameterType != typeof(string[]))
                    continue;

                found = method;
                break;
            }

            if (found != null)
                break;
        }

        if (found == null)
            return;

        object result;
        try
        {
            result = found.GetParameters().Length == 0
                ? found.Invoke(null, null)
                : found.Invoke(null, new object[] { args });
        }
        catch (TargetInvocationException ex)
        {
            if (ex.InnerException == null)
                throw;
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            return;
        }

        var task = result as Task;
        if (task != null)
            task.GetAwaiter().GetResult();
    }
}
