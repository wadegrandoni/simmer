using System.Collections.Concurrent;
using Simmer.Core.Threading;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Test fake for IEventDispatcher that records posted actions and allows controlled execution.
/// Useful for verifying events are properly routed through the dispatcher.
/// </summary>
public sealed class TestThreadDispatcher : IEventDispatcher
{
    private readonly ConcurrentQueue<Action> _queue = new();
    private int? _dispatcherThreadId;

    /// <summary>
    /// Gets the number of actions currently queued.
    /// </summary>
    public int PostedCount => _queue.Count;

    /// <summary>
    /// Gets the list of thread IDs from which Post() was called.
    /// </summary>
    public List<int> CallerThreadIds { get; } = new();

    /// <summary>
    /// Gets the number of actions that have been executed via DrainQueue().
    /// </summary>
    public int ExecutedCount { get; private set; }

    /// <inheritdoc />
    public void Post(Action action)
    {
        CallerThreadIds.Add(Environment.CurrentManagedThreadId);
        _queue.Enqueue(action);
    }

    /// <inheritdoc />
    public bool CheckAccess() =>
        Environment.CurrentManagedThreadId == _dispatcherThreadId;

    /// <summary>
    /// Execute all queued actions on the current thread, recording it as the dispatcher thread.
    /// </summary>
    public void DrainQueue()
    {
        _dispatcherThreadId = Environment.CurrentManagedThreadId;
        while (_queue.TryDequeue(out var action))
        {
            action();
            ExecutedCount++;
        }
    }

    /// <summary>
    /// Clears all queued actions without executing them.
    /// </summary>
    public void Clear()
    {
        while (_queue.TryDequeue(out _)) { }
    }
}
