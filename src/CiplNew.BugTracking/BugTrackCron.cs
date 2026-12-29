using System.Diagnostics;
using System.Net.Http;
using System.Text;

namespace CiplNew.BugTracking;

/// <summary>Posts scheduled-job check-ins to AppRadar cron monitor URLs.</summary>
public static class BugTrackCron
{
    /// <summary>Runs <paramref name="job"/> and reports start, success, or failure.</summary>
    public static void Run(string token, Action job)
    {
        if (job == null)
            throw new ArgumentNullException(nameof(job));

        CheckIn(token, "start");
        var clock = Stopwatch.StartNew();
        try
        {
            job();
            CheckIn(token, "ok", durationMs: (int)clock.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            CheckIn(token, "fail", ex.Message, (int)clock.ElapsedMilliseconds);
            BugTrack.Capture(ex);
            throw;
        }
    }

    /// <summary>Sends one check-in. <paramref name="kind"/> is start, ok, or fail.</summary>
    public static void CheckIn(string token, string kind, string? message = null, int? durationMs = null)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        try
        {
            var options = BugTrack.CurrentOptions ?? new BugTrackOptions();
            if (!BugTrack.IsReady)
            {
                BugTrack.ApplyEnvironment(options);
            }

            var ingest = BugTrackEndpoint.Resolve(options, out _);
            var url = BugTrackEndpoint.CronUrl(ingest, token.Trim(), kind);
            if (durationMs is >= 0)
                url += (url.Contains("?") ? "&" : "?") + "duration_ms=" + durationMs.Value;

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(message))
                request.Content = new StringContent(message, Encoding.UTF8, "text/plain");
            using var response = client.SendAsync(request).GetAwaiter().GetResult();
            BugTrackLog.Write("cron check-in: " + (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            BugTrackLog.Write("cron check-in failed: " + ex.GetType().Name);
        }
    }
}
