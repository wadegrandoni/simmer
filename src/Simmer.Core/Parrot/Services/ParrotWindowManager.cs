using Serilog;
using Simmer.Core.Audio;
using Simmer.Core.Parrot.Configuration;
using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Manages parrot window lifecycle with queue support.
/// Only one window can be active at a time.
/// </summary>
public class ParrotWindowManager : IParrotWindowManager
{
    private readonly ILogger _logger;
    private readonly ParrotConfiguration _config;
    private readonly object _lock = new();
    private readonly Dictionary<Guid, ParrotWindow> _pendingWindowsByPromptId = new();
    private readonly Dictionary<Guid, ParrotWindow> _allWindows = new();
    private readonly Queue<(ParrotWindow Window, long PromptEndTicks)> _activationQueue = new();

    private ParrotWindow? _activeWindow;
    private long? _promptEndTimeTicks;

    public ParrotWindowManager(ILogger logger, ParrotConfiguration config)
    {
        _logger = logger.ForContext<ParrotWindowManager>();
        _config = config;
    }

    public event EventHandler<ParrotWindowReadyEventArgs>? WindowReady;
    public event EventHandler<ParrotWindowEventArgs>? WindowActivated;

    public ParrotWindow? ActiveWindow
    {
        get
        {
            lock (_lock)
            {
                return _activeWindow;
            }
        }
    }

    public int QueuedWindowCount
    {
        get
        {
            lock (_lock)
            {
                return _pendingWindowsByPromptId.Count;
            }
        }
    }

    public bool HasPendingWindows
    {
        get
        {
            lock (_lock)
            {
                return _activeWindow != null || _pendingWindowsByPromptId.Count > 0;
            }
        }
    }

    public ParrotWindow CreateWindow(ExpectedCall expectedCall, TimeSpan promptDuration)
    {
        var window = new ParrotWindow
        {
            Id = Guid.NewGuid(),
            ExpectedCall = expectedCall,
            PromptDuration = promptDuration,
            WindowDuration = TimeSpan.FromSeconds(_config.ListeningWindowSeconds),
            State = ParrotWindowState.Pending
        };

        lock (_lock)
        {
            _allWindows[window.Id] = window;
            _pendingWindowsByPromptId[expectedCall.PromptId] = window;

            if (_activeWindow == null)
            {
                _logger.Debug(
                    "Created parrot window {WindowId} for {ParrotType} (promptId={PromptId}), ready to activate",
                    window.Id,
                    expectedCall.Type,
                    expectedCall.PromptId);
            }
            else
            {
                _logger.Debug(
                    "Created parrot window {WindowId} for {ParrotType} (promptId={PromptId}), {QueueSize} pending",
                    window.Id,
                    expectedCall.Type,
                    expectedCall.PromptId,
                    _pendingWindowsByPromptId.Count);
            }
        }

        return window;
    }

    public void OnPromptEnded(long promptEndTimeTicks, Guid promptId)
    {
        ParrotWindow? windowToActivate = null;

        lock (_lock)
        {
            _promptEndTimeTicks = promptEndTimeTicks;

            // Find the window for this specific prompt
            if (!_pendingWindowsByPromptId.TryGetValue(promptId, out var window))
            {
                _logger.Debug(
                    "OnPromptEnded for promptId={PromptId}: no matching window found (may have been aborted)",
                    promptId);
                return;
            }

            _pendingWindowsByPromptId.Remove(promptId);

            // If another window is active, queue this one for later activation
            if (_activeWindow != null)
            {
                _activationQueue.Enqueue((window, promptEndTimeTicks));
                _logger.Debug(
                    "Queued window {WindowId} for activation (current window still active), queue size: {QueueSize}",
                    window.Id,
                    _activationQueue.Count);
                return;
            }

            // Activate immediately
            windowToActivate = ActivateWindowInternal(window, promptEndTimeTicks);
        }

        if (windowToActivate != null)
        {
            RaiseWindowActivated(windowToActivate);
        }
    }

    private ParrotWindow ActivateWindowInternal(ParrotWindow window, long promptEndTicks)
    {
        // Must be called within lock
        _activeWindow = window;
        _promptEndTimeTicks = promptEndTicks;
        window.State = ParrotWindowState.Active;
        window.StartTime = DateTime.UtcNow;
        return window;
    }

    private void RaiseWindowActivated(ParrotWindow window)
    {
        _logger.Information(
            "Activated parrot window {WindowId} for {ParrotType} (promptId={PromptId}), duration: {Duration}ms",
            window.Id,
            window.ExpectedCall.Type,
            window.ExpectedCall.PromptId,
            window.WindowDuration.TotalMilliseconds);

        WindowActivated?.Invoke(this, new ParrotWindowEventArgs { Window = window });
    }

    public void CloseActiveWindow(IRingBufferService ringBuffer)
    {
        ParrotWindow? closedWindow = null;
        ParrotWindow? nextWindowToActivate = null;
        short[]? audioSamples = null;

        lock (_lock)
        {
            if (_activeWindow == null || _activeWindow.State != ParrotWindowState.Active)
            {
                _logger.Warning("CloseActiveWindow called but no active window");
                return;
            }

            closedWindow = _activeWindow;
            closedWindow.State = ParrotWindowState.Closed;
            closedWindow.EndTime = DateTime.UtcNow;

            // Extract audio from ring buffer
            if (closedWindow.StartTime.HasValue && _promptEndTimeTicks.HasValue)
            {
                // Calculate time range to extract:
                // Start: slightly before prompt ended (pre-buffer)
                // End: now (window has elapsed)
                var preBufferTicks = TimeSpan.FromSeconds(_config.PrePromptBufferSeconds).Ticks;
                var startTicks = _promptEndTimeTicks.Value - preBufferTicks;
                var endTicks = DateTime.UtcNow.Ticks;

                var segment = ringBuffer.ReadRange(startTicks, endTicks);
                if (segment.HasValue)
                {
                    // Filter out TTS frames if present
                    audioSamples = segment.Value.ContainsTtsAudio
                        ? FilterTtsAudio(segment.Value)
                        : segment.Value.Samples;

                    closedWindow.CapturedAudio = audioSamples;

                    _logger.Debug(
                        "Extracted {SampleCount} samples for window {WindowId}, TTS frames: {TtsFrames}",
                        audioSamples.Length,
                        closedWindow.Id,
                        segment.Value.TtsFrameCount);
                }
                else
                {
                    _logger.Warning(
                        "No audio available for window {WindowId}",
                        closedWindow.Id);
                    audioSamples = Array.Empty<short>();
                    closedWindow.CapturedAudio = audioSamples;
                }
            }
            else
            {
                _logger.Warning("Window {WindowId} has no timing data", closedWindow.Id);
                audioSamples = Array.Empty<short>();
                closedWindow.CapturedAudio = audioSamples;
            }

            // Clear active window
            _activeWindow = null;

            // Activate next queued window if any
            if (_activationQueue.TryDequeue(out var queued))
            {
                nextWindowToActivate = ActivateWindowInternal(queued.Window, queued.PromptEndTicks);
                _logger.Debug(
                    "Activating queued window {WindowId} after close, remaining in queue: {QueueSize}",
                    queued.Window.Id,
                    _activationQueue.Count);
            }
        }

        // Raise event for transcription
        if (closedWindow != null && audioSamples != null)
        {
            _logger.Information(
                "Window {WindowId} closed, ready for transcription ({SampleCount} samples)",
                closedWindow.Id,
                audioSamples.Length);

            WindowReady?.Invoke(this, new ParrotWindowReadyEventArgs
            {
                Window = closedWindow,
                AudioSamples = audioSamples
            });
        }

        // Raise activation event for next window outside lock
        if (nextWindowToActivate != null)
        {
            RaiseWindowActivated(nextWindowToActivate);
        }
    }

    public void CompleteWindow(Guid windowId, ParrotScore score)
    {
        lock (_lock)
        {
            if (_allWindows.TryGetValue(windowId, out var window))
            {
                window.State = ParrotWindowState.Completed;
                window.Score = score;

                _logger.Information(
                    "Window {WindowId} completed: {Result} - {Reason}",
                    windowId,
                    score.Passed ? "PASS" : "FAIL",
                    score.Reason ?? "OK");
            }
            else
            {
                _logger.Warning("CompleteWindow called for unknown window {WindowId}", windowId);
            }
        }
    }

    public ParrotWindow? AbortActiveWindow()
    {
        ParrotWindow? abortedWindow = null;
        ParrotWindow? nextWindowToActivate = null;

        lock (_lock)
        {
            if (_activeWindow == null)
                return null;

            abortedWindow = _activeWindow;
            abortedWindow.State = ParrotWindowState.Completed;
            abortedWindow.EndTime = DateTime.UtcNow;
            _activeWindow = null;

            _logger.Information("Aborted active window {WindowId}", abortedWindow.Id);

            // Activate next queued window if any
            if (_activationQueue.TryDequeue(out var queued))
            {
                nextWindowToActivate = ActivateWindowInternal(queued.Window, queued.PromptEndTicks);
                _logger.Debug(
                    "Activating queued window {WindowId} after abort, remaining in queue: {QueueSize}",
                    queued.Window.Id,
                    _activationQueue.Count);
            }
        }

        // Raise event outside lock
        if (nextWindowToActivate != null)
        {
            RaiseWindowActivated(nextWindowToActivate);
        }

        return abortedWindow;
    }

    public void ClearPendingWindows()
    {
        lock (_lock)
        {
            _pendingWindowsByPromptId.Clear();
            _activationQueue.Clear();
            _logger.Debug("Cleared pending windows and activation queue");
        }
    }

    public IReadOnlyList<ParrotWindow> GetAndClearPendingWindows()
    {
        lock (_lock)
        {
            var windows = _pendingWindowsByPromptId.Values.ToList();
            _pendingWindowsByPromptId.Clear();
            _logger.Debug("Got and cleared {Count} pending windows", windows.Count);
            return windows;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _activeWindow = null;
            _pendingWindowsByPromptId.Clear();
            _activationQueue.Clear();
            _allWindows.Clear();
            _promptEndTimeTicks = null;

            _logger.Information("ParrotWindowManager reset");
        }
    }

    /// <summary>
    /// Filters out TTS audio by zeroing out TTS-marked frames.
    /// This is a simple approach - more sophisticated would be to skip TTS frames entirely.
    /// </summary>
    private static short[] FilterTtsAudio(TimestampedAudioSegment segment)
    {
        // For now, just return the samples as-is since the EchoCancelService
        // already marks frames. Transcription will work on the
        // full audio and rely on TTS gating to prevent double-transcription.
        //
        // A more sophisticated approach would reconstruct the audio skipping
        // TTS frames, but this risks introducing artifacts.
        return segment.Samples;
    }
}
