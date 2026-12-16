namespace Simmer.Core.Threading;

/// <summary>
/// Abstraction for dispatching events to a specific thread context.
/// Used to marshal UI-facing events to the UI thread.
/// </summary>
public interface IEventDispatcher
{
    /// <summary>
    /// Posts an action to be executed on the dispatcher's thread.
    /// Returns immediately without waiting for execution.
    /// </summary>
    /// <param name="action">The action to execute on the dispatcher thread.</param>
    void Post(Action action);

    /// <summary>
    /// Returns true if currently executing on the dispatcher's thread.
    /// </summary>
    bool CheckAccess();
}
