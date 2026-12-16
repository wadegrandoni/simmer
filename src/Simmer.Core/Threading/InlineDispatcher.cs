namespace Simmer.Core.Threading;

/// <summary>
/// Executes actions inline on the calling thread.
/// Used as default for testing or non-UI scenarios where marshalling is not needed.
/// </summary>
public sealed class InlineDispatcher : IEventDispatcher
{
    /// <inheritdoc />
    public void Post(Action action) => action();

    /// <inheritdoc />
    public bool CheckAccess() => true;
}
