using System.Collections.Concurrent;
using System.Threading;

namespace CiplNew.BugTracking;

internal sealed class BugTrackQueue : IDisposable
{
    private readonly ConcurrentQueue<Action> _items = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly object _idle = new();
    private readonly Thread _thread;
    private volatile bool _disposed;
    private int _pending;

    internal BugTrackQueue()
    {
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "BugTrack",
        };
        _thread.Start();
    }

    internal void Enqueue(Action work)
    {
        if (_disposed)
            return;

        Interlocked.Increment(ref _pending);
        _items.Enqueue(work);
        _signal.Set();
    }

    internal bool Flush(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (Volatile.Read(ref _pending) > 0)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
                return false;
            lock (_idle)
            {
                if (Volatile.Read(ref _pending) == 0)
                    return true;
                Monitor.Wait(_idle, remaining);
            }
        }

        return true;
    }

    public void Dispose()
    {
        _disposed = true;
        _signal.Set();
        Flush(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        while (!_disposed || !_items.IsEmpty)
        {
            if (!_items.TryDequeue(out var work))
            {
                _signal.WaitOne(50);
                continue;
            }

            try
            {
                work();
            }
            catch (Exception ex)
            {
                BugTrackLog.Write("queue work failed: " + ex.GetType().Name);
            }
            finally
            {
                if (Interlocked.Decrement(ref _pending) == 0)
                {
                    lock (_idle)
                        Monitor.PulseAll(_idle);
                }
            }
        }
    }
}
