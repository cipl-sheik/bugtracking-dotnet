using Microsoft.JSInterop;

namespace CiplNew.BugTracking;

/// <summary>Called by the Blazor WebAssembly script when the browser reports an error.</summary>
public static class BugTrackBrowser
{
    private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);

    [JSInvokable]
    public static void NotifyBrowserError(string? message, string? stack)
    {
        if (!BugTrack.IsReady)
            BugTrack.Initialize();

        var text = string.IsNullOrWhiteSpace(message) ? "Browser error" : message!;
        if (!string.IsNullOrWhiteSpace(stack))
            text += "\n" + stack;

        var key = text.Length <= 500 ? text : text.Substring(0, 500);
        lock (Seen)
        {
            if (!Seen.Add(key))
                return;
            if (Seen.Count > 100)
                Seen.Clear();
        }

        BugTrack.Capture(new Exception(text));
    }
}
