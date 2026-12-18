using System.Runtime.CompilerServices;

internal static class BugTrackWasmInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        try
        {
            CiplNew.BugTracking.BugTrack.Initialize();
        }
        catch (Exception)
        {
        }
    }
}
