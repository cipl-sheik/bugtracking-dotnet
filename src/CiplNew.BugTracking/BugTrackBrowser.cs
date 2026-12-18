using Microsoft.JSInterop;

namespace CiplNew.BugTracking;

/// <summary>Called by the Blazor WebAssembly script when the browser reports an error.</summary>
public static class BugTrackBrowser
{
    [JSInvokable]
    public static void NotifyBrowserError(string? message, string? stack)
    {
        BugTrack.Initialize();
        var text = string.IsNullOrWhiteSpace(message) ? "Browser error" : message!;
        if (!string.IsNullOrWhiteSpace(stack))
            text += "\n" + stack;
        BugTrack.Capture(new Exception(text));
    }
}
