using System.Text.RegularExpressions;

namespace CiplNew.BugTracking;

internal static class BugTrackPii
{
    private static readonly Regex Sensitive = new(
        "(password|passwd|secret|token|api[_-]?key|authorization|cookie|session|credit|card|cvv)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal const string Filtered = "[Filtered]";

    internal static bool IsSensitive(string? name) =>
        !string.IsNullOrEmpty(name) && Sensitive.IsMatch(name);

    internal static string Redact(string? name, string? value)
    {
        if (IsSensitive(name))
            return Filtered;
        return value ?? "";
    }

    internal static Dictionary<string, string> FilterMap(IEnumerable<KeyValuePair<string, string>> pairs, bool sendDefaultPii)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in pairs)
        {
            if (string.IsNullOrEmpty(pair.Key))
                continue;
            if (!sendDefaultPii && IsHeaderDropped(pair.Key))
                continue;
            result[pair.Key] = Redact(pair.Key, pair.Value);
            if (result.Count >= 40)
                break;
        }

        return result;
    }

    private static bool IsHeaderDropped(string name)
    {
        return name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
            || name.Equals("X-BugTrack-Key", StringComparison.OrdinalIgnoreCase)
            || name.Equals("X-Api-Key", StringComparison.OrdinalIgnoreCase);
    }
}
