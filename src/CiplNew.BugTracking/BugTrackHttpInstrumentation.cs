using System.Diagnostics;
using System.Net.Http;
using System.Reflection;

namespace CiplNew.BugTracking;

/// <summary>Records outbound HTTP calls as spans on the current transaction.</summary>
internal static class BugTrackHttpInstrumentation
{
    private static int _subscribed;

    internal static void Subscribe()
    {
        if (Interlocked.Exchange(ref _subscribed, 1) != 0)
            return;

        try
        {
            DiagnosticListener.AllListeners.Subscribe(new ListenerObserver());
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _subscribed, 0);
            BugTrackLog.Write("http instrumentation failed: " + ex.GetType().Name);
        }
    }

    private sealed class ListenerObserver : IObserver<DiagnosticListener>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(DiagnosticListener value)
        {
            if (value == null)
                return;
            if (value.Name.IndexOf("HttpHandlerDiagnosticListener", StringComparison.Ordinal) < 0
                && value.Name.IndexOf("System.Net.Http", StringComparison.Ordinal) < 0)
                return;

            value.Subscribe(new EventObserver());
        }
    }

    private sealed class EventObserver : IObserver<KeyValuePair<string, object?>>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            try
            {
                Observe(value.Key, value.Value);
            }
            catch
            {
            }
        }
    }

    private static void Observe(string? name, object? payload)
    {
        if (payload == null || name == null)
            return;

        var transaction = BugTrackScopeStore.Current.Transaction;
        if (transaction == null)
            return;

        if (name.EndsWith("HttpRequestOut.Start", StringComparison.Ordinal)
            || name.EndsWith("Exception", StringComparison.Ordinal) && name.IndexOf("HttpRequestOut", StringComparison.Ordinal) >= 0)
        {
            var request = Find<HttpRequestMessage>(payload, "Request");
            if (request == null)
                return;

            if (name.EndsWith("Start", StringComparison.Ordinal))
            {
                var span = transaction.StartSpan("http.client", request.Method + " " + request.RequestUri);
                request.PropertiesCompat("CiplNew.BugTracking.Span", span);
                BugTrack.AddBreadcrumb(request.Method + " " + request.RequestUri, "http", "info");
                if (transaction.TraceId.Length > 0 && !request.Headers.Contains("traceparent"))
                {
                    request.Headers.TryAddWithoutValidation(
                        "traceparent",
                        "00-" + transaction.TraceId + "-" + span.SpanId + "-01");
                }
            }
            else
            {
                var span = request.PropertiesGet("CiplNew.BugTracking.Span") as BugTrackSpan;
                span?.SetStatus("error");
                span?.Finish();
            }

            return;
        }

        if (name.EndsWith("HttpRequestOut.Stop", StringComparison.Ordinal))
        {
            var request = Find<HttpRequestMessage>(payload, "Request");
            var response = Find<HttpResponseMessage>(payload, "Response");
            var span = request?.PropertiesGet("CiplNew.BugTracking.Span") as BugTrackSpan;
            if (span == null)
                return;
            if (response != null && (int)response.StatusCode >= 500)
                span.SetStatus("error");
            span.Finish();
        }
    }

    private static T? Find<T>(object payload, string name) where T : class
    {
        foreach (var property in payload.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                continue;
            if (property.GetValue(payload) is T value)
                return value;
        }

        return null;
    }
}

internal static class HttpRequestMessageProperties
{
    internal static void PropertiesCompat(this HttpRequestMessage request, string key, object value)
    {
#if NET5_0_OR_GREATER
        request.Options.Set(new HttpRequestOptionsKey<object>(key), value);
#else
        request.Properties[key] = value;
#endif
    }

    internal static object? PropertiesGet(this HttpRequestMessage request, string key)
    {
#if NET5_0_OR_GREATER
        return request.Options.TryGetValue(new HttpRequestOptionsKey<object>(key), out var value) ? value : null;
#else
        return request.Properties.TryGetValue(key, out var value) ? value : null;
#endif
    }
}
