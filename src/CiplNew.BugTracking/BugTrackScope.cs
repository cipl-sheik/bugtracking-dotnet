using System.Threading;

namespace CiplNew.BugTracking;

/// <summary>Data attached to events captured while this scope is current.</summary>
public sealed class BugTrackScope
{
    private readonly object _gate = new();
    private readonly List<BugTrackBreadcrumb> _breadcrumbs = new();

    public BugTrackUser? User { get; set; }

    public BugTrackTransaction? Transaction { get; set; }

    public Dictionary<string, string> Tags { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, object?> Extra { get; } = new(StringComparer.Ordinal);

    public void AddBreadcrumb(string message, string category = "default", string level = "info", Dictionary<string, string>? data = null)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        var crumb = new BugTrackBreadcrumb
        {
            Message = message.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "default" : category.Trim(),
            Level = string.IsNullOrWhiteSpace(level) ? "info" : level.Trim(),
            Data = data,
        };

        lock (_gate)
        {
            _breadcrumbs.Add(crumb);
            var max = BugTrack.MaxBreadcrumbs;
            while (_breadcrumbs.Count > max)
                _breadcrumbs.RemoveAt(0);
        }
    }

    public void SetTag(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;
        Tags[key.Trim()] = value ?? "";
    }

    public void UnsetTag(string key)
    {
        if (!string.IsNullOrWhiteSpace(key))
            Tags.Remove(key.Trim());
    }

    internal List<Dictionary<string, object?>> SnapshotBreadcrumbs()
    {
        lock (_gate)
        {
            var list = new List<Dictionary<string, object?>>(_breadcrumbs.Count);
            foreach (var crumb in _breadcrumbs)
                list.Add(crumb.ToPayload());
            return list;
        }
    }

    internal BugTrackScope Clone()
    {
        var clone = new BugTrackScope
        {
            User = User,
            Transaction = Transaction,
        };
        foreach (var tag in Tags)
            clone.Tags[tag.Key] = tag.Value;
        foreach (var extra in Extra)
            clone.Extra[extra.Key] = extra.Value;
        lock (_gate)
        {
            foreach (var crumb in _breadcrumbs)
                clone._breadcrumbs.Add(crumb);
        }

        return clone;
    }
}

internal static class BugTrackScopeStore
{
#if NETFRAMEWORK
    private static readonly ThreadLocal<Stack<BugTrackScope>> Local = new(() => new Stack<BugTrackScope>());
#else
    private static readonly AsyncLocal<Stack<BugTrackScope>?> Local = new();
#endif

    internal static BugTrackScope Global { get; } = new();

    internal static BugTrackScope Current
    {
        get
        {
#if NETFRAMEWORK
            var fromRequest = RequestScope();
            if (fromRequest != null)
                return fromRequest;
#endif
            var stack = Local.Value;
            if (stack != null && stack.Count > 0)
                return stack.Peek();
            return Global;
        }
    }

    internal static IDisposable Push(BugTrackScope? scope = null)
    {
        var next = scope ?? Current.Clone();
#if NETFRAMEWORK
        var context = SafeContext();
        if (context != null)
        {
            var previous = context.Items[RequestScopeKey] as BugTrackScope;
            context.Items[RequestScopeKey] = next;
            return new RequestPopper(context, previous);
        }
#endif
        var stack = Local.Value;
        if (stack == null)
        {
            stack = new Stack<BugTrackScope>();
            Local.Value = stack;
        }

        stack.Push(next);
        return new Popper(stack);
    }

#if NETFRAMEWORK
    private const string RequestScopeKey = "CiplNew.BugTracking.Scope";

    private static BugTrackScope? RequestScope()
    {
        var context = SafeContext();
        return context?.Items[RequestScopeKey] as BugTrackScope;
    }

    private static System.Web.HttpContext? SafeContext()
    {
        try
        {
            return System.Web.HttpContext.Current;
        }
        catch (System.Web.HttpException)
        {
            return null;
        }
    }

    private sealed class RequestPopper : IDisposable
    {
        private readonly System.Web.HttpContext _context;
        private readonly BugTrackScope? _previous;
        private int _disposed;

        public RequestPopper(System.Web.HttpContext context, BugTrackScope? previous)
        {
            _context = context;
            _previous = previous;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;
            _context.Items[RequestScopeKey] = _previous;
        }
    }
#endif

    private sealed class Popper : IDisposable
    {
        private readonly Stack<BugTrackScope> _stack;
        private int _disposed;

        public Popper(Stack<BugTrackScope> stack) => _stack = stack;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;
            if (_stack.Count > 0)
                _stack.Pop();
        }
    }
}
