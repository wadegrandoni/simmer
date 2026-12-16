using System;
using System.Windows;
using Simmer.Core.Threading;

namespace Simmer.UI.Wpf.Threading;

/// <summary>
/// Adapts WPF's Dispatcher to IEventDispatcher for UI-thread marshalling.
/// All actions posted through this adapter will execute on the WPF UI thread.
/// </summary>
public sealed class WpfDispatcherAdapter : IEventDispatcher
{
    /// <inheritdoc />
    public void Post(Action action) => Application.Current.Dispatcher.BeginInvoke(action);

    /// <inheritdoc />
    public bool CheckAccess() => Application.Current.Dispatcher.CheckAccess();
}
