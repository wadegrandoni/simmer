using System.Runtime.Versioning;
using Simmer.Core.Parrot.Services;

namespace Simmer.Core.Timing;

/// <summary>
/// Decorator that delays timing pulses while PTT is held.
/// Waits for PTT release and focus restoration before delegating to the inner provider.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PttAwareTimingProvider : ITimingProvider
{
    private readonly ITimingProvider _inner;
    private readonly IPttStateProvider _pttStateProvider;
    private readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(50);
    private readonly TimeSpan _maxWaitTime = TimeSpan.FromSeconds(10);
    private readonly TimeSpan _focusWaitTimeout = TimeSpan.FromMilliseconds(200);
    private readonly TimeSpan _postFocusDelay = TimeSpan.FromMilliseconds(20);

    public PttAwareTimingProvider(ITimingProvider inner, IPttStateProvider pttStateProvider)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _pttStateProvider = pttStateProvider ?? throw new ArgumentNullException(nameof(pttStateProvider));
    }

    /// <inheritdoc />
    public bool SendStartPulse()
    {
        WaitForPttRelease();
        return _inner.SendStartPulse();
    }

    /// <inheritdoc />
    public bool SendFinishPulse()
    {
        WaitForPttRelease();
        return _inner.SendFinishPulse();
    }

    /// <inheritdoc />
    public async Task<bool> SendStartPulseAsync()
    {
        await WaitForPttReleaseAsync();
        return await _inner.SendStartPulseAsync();
    }

    /// <inheritdoc />
    public async Task<bool> SendFinishPulseAsync()
    {
        await WaitForPttReleaseAsync();
        return await _inner.SendFinishPulseAsync();
    }

    /// <inheritdoc />
    public bool SendSaveKeystroke()
    {
        WaitForPttRelease();
        return _inner.SendSaveKeystroke();
    }

    /// <inheritdoc />
    public bool IsTargetWindowAvailable() => _inner.IsTargetWindowAvailable();

    /// <inheritdoc />
    public string? GetTargetWindowTitle() => _inner.GetTargetWindowTitle();

    /// <summary>
    /// Blocks until PTT is released and focus is restored (synchronous version).
    /// </summary>
    private void WaitForPttRelease()
    {
        if (!_pttStateProvider.IsPttHeld)
            return;

        var focusRestored = false;

        void OnFocusRestored(object? sender, PttFocusRestoredEventArgs e)
        {
            focusRestored = true;
        }

        _pttStateProvider.FocusRestored += OnFocusRestored;
        try
        {
            var startTime = DateTime.UtcNow;

            // Wait for PTT release
            while (_pttStateProvider.IsPttHeld)
            {
                if (DateTime.UtcNow - startTime > _maxWaitTime)
                    break;

                Thread.Sleep(_pollInterval);
            }

            // Wait for focus restoration (with timeout)
            var focusWaitStart = DateTime.UtcNow;
            while (!focusRestored && DateTime.UtcNow - focusWaitStart < _focusWaitTimeout)
            {
                Thread.Sleep(10);
            }

            // Small stabilization delay
            Thread.Sleep(_postFocusDelay);
        }
        finally
        {
            _pttStateProvider.FocusRestored -= OnFocusRestored;
        }
    }

    /// <summary>
    /// Waits asynchronously until PTT is released and focus is restored using event-driven approach.
    /// </summary>
    private async Task WaitForPttReleaseAsync()
    {
        if (!_pttStateProvider.IsPttHeld)
            return;

        var releaseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var focusTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnPttStateChanged(object? sender, PttStateChangedEventArgs e)
        {
            if (!e.IsPressed)
            {
                releaseTcs.TrySetResult(true);
            }
        }

        void OnFocusRestored(object? sender, PttFocusRestoredEventArgs e)
        {
            focusTcs.TrySetResult(true);
        }

        _pttStateProvider.PttStateChanged += OnPttStateChanged;
        _pttStateProvider.FocusRestored += OnFocusRestored;
        try
        {
            // Double-check after subscribing (PTT might have been released)
            if (!_pttStateProvider.IsPttHeld)
                return;

            // Wait for PTT release with timeout
            await Task.WhenAny(releaseTcs.Task, Task.Delay(_maxWaitTime));

            // Wait for focus restoration with timeout
            await Task.WhenAny(focusTcs.Task, Task.Delay(_focusWaitTimeout));

            // Small stabilization delay
            await Task.Delay(_postFocusDelay);
        }
        finally
        {
            _pttStateProvider.PttStateChanged -= OnPttStateChanged;
            _pttStateProvider.FocusRestored -= OnFocusRestored;
        }
    }
}
