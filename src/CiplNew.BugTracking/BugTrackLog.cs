namespace CiplNew.BugTracking;

/// <summary>
/// Opt-in lines on standard error. Enable with BUGTRACK_DIAGNOSTICS=true.
/// Messages never include the project API key.
/// </summary>
internal static class BugTrackLog
{
    internal static void Write(string message)
    {
        if (!Enabled())
            return;

        try
        {
            Console.Error.WriteLine("bugtrack: " + message);
        }
        catch
        {
        }
    }

    private static bool Enabled()
    {
        var value = Environment.GetEnvironmentVariable("BUGTRACK_DIAGNOSTICS");
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("1", StringComparison.OrdinalIgnoreCase)
            || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("on", StringComparison.OrdinalIgnoreCase);
    }
}
