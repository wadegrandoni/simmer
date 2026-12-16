using System.Timers;
using Serilog;
using Simmer.Core.Audio;
using Simmer.Core.Parrot.Configuration;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Threading;
using Timer = System.Timers.Timer;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Coordinates the parrot transcription pipeline.
/// </summary>
public class ParrotOrchestrator : IParrotOrchestrator
{
    private readonly ILogger _logger;
    private readonly ParrotConfiguration _config;
    private readonly IAudioCaptureService _audioCapture;
    private readonly IEchoCancelService _echoCancel;
    private readonly IRingBufferService _ringBuffer;
    private readonly IParrotWindowManager _windowManager;
    private readonly TranscriptionBackgroundWorker _transcriptionWorker;
    private readonly IPttStateProvider? _pttProvider;
    private readonly IEventDispatcher _eventDispatcher;

    private readonly object _lock = new();
    private readonly ParrotStatistics _statistics = new();
    private Timer? _windowTimer;
    private Timer? _pttTimeoutTimer;
    private bool _isEnabled;
    private bool _isInitialized;
    private bool _isDisposed;
    private long _lastPromptEndTicks;

    // VAD tracking fields
    private long _lastVoiceHeardTicks;
    private bool _voiceDetectedInWindow;
    private long _windowActivatedTicks;

    // PTT-driven capture tracking
    private ParrotWindow? _pttPendingWindow;
    private bool _pttCapturing;
    private long _pttCaptureStartTicks;
    private const int PttTimeoutSeconds = 15;

    // No-response tracking (for DSQ announcements where operator should NOT respond)
    private ParrotWindow? _noResponsePendingWindow;
    private Timer? _noResponseTimer;
    private const int NoResponseMonitorSeconds = 12;

    // Track if PTT was held during a time-based window (starter/finish)
    private bool _pttHeldDuringTimeBasedWindow;

    public ParrotOrchestrator(
        ILogger logger,
        ParrotConfiguration config,
        IAudioCaptureService audioCapture,
        IEchoCancelService echoCancel,
        IRingBufferService ringBuffer,
        IParrotWindowManager windowManager,
        TranscriptionBackgroundWorker transcriptionWorker,
        IPttStateProvider? pttProvider = null,
        IEventDispatcher? eventDispatcher = null)
    {
        _logger = logger.ForContext<ParrotOrchestrator>();
        _config = config;
        _audioCapture = audioCapture;
        _echoCancel = echoCancel;
        _ringBuffer = ringBuffer;
        _windowManager = windowManager;
        _transcriptionWorker = transcriptionWorker;
        _pttProvider = pttProvider;
        _eventDispatcher = eventDispatcher ?? new InlineDispatcher();

        // Wire up audio capture events
        _audioCapture.FrameCaptured += OnFrameCaptured;
        _audioCapture.CaptureError += OnCaptureError;

        // Wire up window manager events
        _windowManager.WindowReady += OnWindowReady;

        // Wire up background worker events
        _transcriptionWorker.TranscriptionStarted += OnTranscriptionStarted;
        _transcriptionWorker.TranscriptionCompleted += OnTranscriptionCompleted;
        _transcriptionWorker.TranscriptionError += OnTranscriptionError;

        // Wire up PTT events for jury radio capture
        if (_pttProvider != null)
        {
            _pttProvider.PttStateChanged += OnPttStateChanged;
            _logger.Information("PTT provider connected for jury radio capture");
        }
    }

    public event EventHandler<ParrotScoreEventArgs>? ScoreReady;
    public event EventHandler<ParrotTranscribingEventArgs>? Transcribing;
    public event EventHandler<ParrotErrorEventArgs>? Error;
    public event EventHandler<PttStateChangedEventArgs>? PttStateChanged;

    /// <summary>
    /// Gets whether PTT is currently held down.
    /// </summary>
    public bool IsPttHeld => _pttProvider?.IsPttHeld ?? false;

    public bool IsEnabled
    {
        get
        {
            lock (_lock)
            {
                return _isEnabled;
            }
        }
        set
        {
            bool shouldStartCapture = false;
            bool shouldStopCapture = false;

            lock (_lock)
            {
                if (_isEnabled == value)
                    return;

                _isEnabled = value;

                if (_isEnabled && _isInitialized)
                {
                    shouldStartCapture = true;
                }
                else
                {
                    shouldStopCapture = true;
                }
            }

            // Start/stop audio capture OUTSIDE the lock to prevent deadlock with WASAPI callback thread
            if (shouldStartCapture)
            {
                StartAudioCapture();
            }
            else if (shouldStopCapture)
            {
                StopAudioCapture();
            }

            _logger.Information("Parrot mode {State}", value ? "enabled" : "disabled");
        }
    }

    public bool IsReady
    {
        get
        {
            lock (_lock)
            {
                return _isInitialized && _transcriptionWorker.IsReady;
            }
        }
    }

    public ParrotStatistics Statistics => _statistics;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(ParrotOrchestrator));

            if (_isInitialized)
                return;
        }

        _logger.Information("Initializing ParrotOrchestrator");

        // Resolve model path
        var modelPath = ResolveModelPath();
        if (!Directory.Exists(modelPath))
        {
            var error = $"Speech recognition model not found at: {modelPath}";
            _logger.Error(error);
            RaiseError(error);
            throw new FileNotFoundException(error);
        }

        // Load the model via background worker
        await _transcriptionWorker.InitializeAsync(modelPath, cancellationToken);

        // Start PTT hook for jury radio capture
        if (_pttProvider != null)
        {
            _pttProvider.Start();
            _logger.Information("PTT keyboard hook started");
        }

        lock (_lock)
        {
            _isInitialized = true;

            // Set enabled flag but don't start capture yet
            // Capture will start on-demand when prompts begin
            if (_config.EnabledByDefault)
            {
                _isEnabled = true;
            }
        }

        _logger.Information("ParrotOrchestrator initialized (capture will start on-demand)");
    }

    public void OnPromptStarted(ExpectedCall expectedCall, TimeSpan promptDuration)
    {
        _logger.Debug("OnPromptStarted: Type={Type}, RequiresPtt={RequiresPtt}, Phrase={Phrase}",
            expectedCall.Type, expectedCall.RequiresPttHeld, expectedCall.ExpectedPhrase);

        lock (_lock)
        {
            if (!_isEnabled || !_isInitialized)
            {
                _logger.Debug("OnPromptStarted ignored: IsEnabled={IsEnabled}, IsInitialized={IsInit}",
                    _isEnabled, _isInitialized);
                return;
            }

            // Check for pending window overlap (another TTS is in progress but hasn't ended yet)
            if (_windowManager.QueuedWindowCount > 0)
            {
                _logger.Warning(
                    "Overlap detected: prompt received while {QueuedCount} other prompt(s) still speaking - handling with {Mode} mode",
                    _windowManager.QueuedWindowCount,
                    _config.OverlapHandling);

                // Clear all pending windows and fire skip scores for them
                ClearPendingWindowsWithSkipScores();

                if (_config.OverlapHandling == OverlapHandlingMode.PreferLatest)
                {
                    _ringBuffer.Clear();
                    _logger.Debug("Ring buffer cleared for pending window overlap");
                    // Continue to create window for the new call
                }
                else // SkipBoth
                {
                    var skippedScore = new ParrotScore
                    {
                        Passed = false,
                        Skipped = true,
                        Reason = "Skipped: pending window overlap",
                        CallType = expectedCall.Type,
                        TranscribedText = string.Empty,
                        NormalizedText = string.Empty,
                        ExpectedCall = expectedCall,
                        TranscriptionTime = TimeSpan.Zero,
                        WindowDuration = TimeSpan.Zero,
                        Timestamp = DateTime.UtcNow
                    };
                    RaiseScoreReady(skippedScore);
                    _statistics.RecordScore(skippedScore);
                    return;
                }
            }

            // Check for active window overlap (prompt received while previous window still active)
            if (_windowManager.ActiveWindow != null)
            {
                _logger.Warning(
                    "Overlap detected: prompt received while previous window {WindowId} still active - handling with {Mode} mode",
                    _windowManager.ActiveWindow.Id,
                    _config.OverlapHandling);

                // Handle same as TTS separation overlap
                AbortActiveWindowForOverlap();

                if (_config.OverlapHandling == OverlapHandlingMode.PreferLatest)
                {
                    _ringBuffer.Clear();
                    _logger.Debug("Ring buffer cleared for active window overlap");
                    // Continue to create window for the new call
                }
                else // SkipBoth
                {
                    var skippedScore = new ParrotScore
                    {
                        Passed = false,
                        Skipped = true,
                        Reason = "Skipped: active window overlap",
                        CallType = expectedCall.Type,
                        TranscribedText = string.Empty,
                        NormalizedText = string.Empty,
                        ExpectedCall = expectedCall,
                        TranscriptionTime = TimeSpan.Zero,
                        WindowDuration = TimeSpan.Zero,
                        Timestamp = DateTime.UtcNow
                    };
                    RaiseScoreReady(skippedScore);
                    _statistics.RecordScore(skippedScore);

                    return;
                }
            }

            // Skip if TTS broadcasts are too close together
            if (_lastPromptEndTicks > 0)
            {
                var timeSinceLastPrompt = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - _lastPromptEndTicks);
                if (timeSinceLastPrompt.TotalSeconds < _config.MinTtsSeparationSeconds)
                {
                    _logger.Warning(
                        "Overlapping TTS detected ({Elapsed:F1}s < {Min}s) - handling with {Mode} mode",
                        timeSinceLastPrompt.TotalSeconds,
                        _config.MinTtsSeparationSeconds,
                        _config.OverlapHandling);

                    // Abort the active window (from first call)
                    AbortActiveWindowForOverlap();

                    if (_config.OverlapHandling == OverlapHandlingMode.PreferLatest)
                    {
                        // Clear the ring buffer to start fresh for the new call
                        _ringBuffer.Clear();
                        _logger.Debug("Ring buffer cleared for prefer-latest overlap handling");
                        // Continue to create window for the new call (don't return)
                    }
                    else // SkipBoth
                    {
                        // Fire skipped score for this new call we're not creating
                        var skippedScore = new ParrotScore
                        {
                            Passed = false,
                            Skipped = true,
                            Reason = "Skipped: overlapping TTS",
                            CallType = expectedCall.Type,
                            TranscribedText = string.Empty,
                            NormalizedText = string.Empty,
                            ExpectedCall = expectedCall,
                            TranscriptionTime = TimeSpan.Zero,
                            WindowDuration = TimeSpan.Zero,
                            Timestamp = DateTime.UtcNow
                        };
                        RaiseScoreReady(skippedScore);
                        _statistics.RecordScore(skippedScore);

                        return;
                    }
                }
            }

            // Don't create window if all workers are busy - emit skipped score for visibility
            if (_transcriptionWorker.AllWorkersBusy)
            {
                _logger.Warning(
                    "Skipping parrot window for {Type}: all workers busy",
                    expectedCall.Type);

                var skippedScore = new ParrotScore
                {
                    Passed = false,
                    Skipped = true,
                    Reason = "Skipped: workers busy",
                    CallType = expectedCall.Type,
                    TranscribedText = string.Empty,
                    NormalizedText = string.Empty,
                    ExpectedCall = expectedCall,
                    TranscriptionTime = TimeSpan.Zero,
                    WindowDuration = TimeSpan.Zero,
                    Timestamp = DateTime.UtcNow
                };
                RaiseScoreReady(skippedScore);
                _statistics.RecordScore(skippedScore);
                return;
            }
        }

        // Create window (will be queued if another is active)
        var window = _windowManager.CreateWindow(expectedCall, promptDuration);

        // Start audio capture OUTSIDE the lock to prevent deadlock with WASAPI callback thread.
        // The audio callback (OnFrameCaptured) needs to acquire _lock, so starting capture inside
        // the lock can cause a deadlock when the callback fires immediately.
        // Start it after creating the window, so that CompleteWindow can tell it is needed.
        StartAudioCapture();

        _logger.Debug(
            "Created parrot window for {Type}: {Phrase}",
            expectedCall.Type,
            expectedCall.ExpectedPhrase);
    }

    public void OnPromptEnded(long timestampTicks, Guid promptId)
    {
        _logger.Debug("OnPromptEnded: PromptId={PromptId}", promptId);

        ParrotWindow? activeWindow = null;
        bool isPttDriven = false;

        lock (_lock)
        {
            if (!_isEnabled || !_isInitialized)
            {
                _logger.Debug("OnPromptEnded ignored: IsEnabled={IsEnabled}, IsInitialized={IsInit}",
                    _isEnabled, _isInitialized);
                return;
            }

            // Track when this prompt ended for rapid TTS detection
            _lastPromptEndTicks = timestampTicks;

            // Reset VAD state for new window
            _voiceDetectedInWindow = false;
            _lastVoiceHeardTicks = 0;
            _windowActivatedTicks = timestampTicks;

            // Reset PTT tracking for time-based windows
            _pttHeldDuringTimeBasedWindow = false;
        }

        // Notify echo cancel that TTS ended
        _echoCancel.NotifyTtsEnded(timestampTicks);

        // Activate the window for this specific prompt
        _windowManager.OnPromptEnded(timestampTicks, promptId);

        activeWindow = _windowManager.ActiveWindow;
        if (activeWindow != null)
        {
            // Check if this is a "no response expected" window (DSQ announcements)
            // Operator should NOT respond - any PTT activation is a failure
            if (activeWindow.ExpectedCall.RequiresNoResponse && _pttProvider != null)
            {
                lock (_lock)
                {
                    _noResponsePendingWindow = activeWindow;
                }

                // Start monitoring timer - PASS if no PTT within timeout
                StartNoResponseTimer();

                _logger.Information(
                    "Monitoring for NO-RESPONSE: {Phrase} (timeout: {Timeout}s) - PTT will cause FAIL",
                    activeWindow.ExpectedCall.ExpectedPhrase,
                    NoResponseMonitorSeconds);

                return; // Don't fall through to other handling
            }

            // Check if this is a PTT-driven window (jury radio)
            isPttDriven = activeWindow.ExpectedCall.RequiresPttHeld && _pttProvider != null;

            if (isPttDriven)
            {
                // Start audio capture to buffer (we'll extract later when PTT is pressed/released)
                StartAudioCapture();

                // PTT-driven: check if PTT is already held (user pressed before TTS ended)
                var pttAlreadyHeld = _pttProvider!.IsPttHeld;

                lock (_lock)
                {
                    _pttPendingWindow = activeWindow;

                    if (pttAlreadyHeld)
                    {
                        // PTT was pressed before TTS ended - start capturing at prompt-end time
                        _pttCapturing = true;
                        _pttCaptureStartTicks = timestampTicks; // Use prompt-end timestamp (already UTC)
                        _ringBuffer.Clear(); // Clear buffer to start fresh

                        _logger.Information(
                            "PTT already held - started capturing for jury radio: {WindowId}",
                            activeWindow.Id);
                    }
                    else
                    {
                        _pttCapturing = false;
                    }
                }

                // Start timeout timer
                StartPttTimeoutTimer();

                _logger.Information(
                    "Awaiting PTT for jury radio response: {Phrase} (timeout: {Timeout}s, pttAlreadyHeld: {AlreadyHeld})",
                    activeWindow.ExpectedCall.ExpectedPhrase,
                    PttTimeoutSeconds,
                    pttAlreadyHeld);
            }
            else
            {
                // Time-based: start the normal window timer
                StartWindowTimer(activeWindow.WindowDuration);
            }
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            StopWindowTimer();
            StopPttTimeoutTimer();
            StopNoResponseTimer();
            _windowManager.Reset();
            _ringBuffer.Clear();
            _echoCancel.Reset();
            _statistics.Reset();
            _lastPromptEndTicks = 0;

            // Reset VAD state
            _voiceDetectedInWindow = false;
            _lastVoiceHeardTicks = 0;
            _windowActivatedTicks = 0;

            // Reset PTT state
            _pttPendingWindow = null;
            _pttCapturing = false;
            _pttCaptureStartTicks = 0;

            // Reset no-response state
            _noResponsePendingWindow = null;
        }

        _logger.Information("ParrotOrchestrator reset");
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
        }

        StopWindowTimer();
        StopPttTimeoutTimer();
        StopNoResponseTimer();
        StopAudioCapture();

        _audioCapture.FrameCaptured -= OnFrameCaptured;
        _audioCapture.CaptureError -= OnCaptureError;
        _windowManager.WindowReady -= OnWindowReady;

        // Unsubscribe from background worker events
        _transcriptionWorker.TranscriptionStarted -= OnTranscriptionStarted;
        _transcriptionWorker.TranscriptionCompleted -= OnTranscriptionCompleted;
        _transcriptionWorker.TranscriptionError -= OnTranscriptionError;

        // Unsubscribe from PTT events and stop hook
        if (_pttProvider != null)
        {
            _pttProvider.PttStateChanged -= OnPttStateChanged;
            _pttProvider.Stop();
        }

        _logger.Information("ParrotOrchestrator disposed");
    }

    private string ResolveModelPath()
    {
        var configPath = _config.ModelPath;

        // If absolute path, use as-is
        if (Path.IsPathRooted(configPath))
            return configPath;

        // Try relative to current directory
        var fullPath = Path.GetFullPath(configPath);
        if (Directory.Exists(fullPath))
            return fullPath;

        // Try relative to app base directory
        var appDir = AppContext.BaseDirectory;
        return Path.Combine(appDir, configPath);
    }

    private void StartAudioCapture()
    {
        if (!_audioCapture.IsCapturing)
        {
            _audioCapture.StartCapture();
            _logger.Debug("Audio capture started");
        }
    }

    private void StopAudioCaptureIfIdle()
    {
        if (_windowManager.HasPendingWindows) return;
        StopAudioCapture();

        // A new call may have begun meanwhile, and found the microphone still running.
        if (_windowManager.HasPendingWindows) StartAudioCapture();
    }

    private void StopAudioCapture()
    {
        if (_audioCapture.IsCapturing)
        {
            _audioCapture.StopCapture();
            _logger.Debug("Audio capture stopped");
        }
    }

    private void OnFrameCaptured(object? sender, AudioFrameCapturedEventArgs e)
    {
        bool shouldCheckVad;
        lock (_lock)
        {
            if (!_isEnabled)
                return;

            // Check VAD condition inside lock for proper synchronization with _pttPendingWindow/_noResponsePendingWindow
            // This prevents race condition where audio thread sees stale null value
            // Skip VAD for PTT-driven windows (jury radio) and no-response windows (DSQ announcements)
            shouldCheckVad = _config.EnableVadEarlyTermination &&
                             _windowManager.ActiveWindow != null &&
                             _pttPendingWindow == null &&
                             _noResponsePendingWindow == null;
        }

        // ALWAYS process and buffer audio - never drop frames due to worker load
        // This ensures ring buffer has complete audio even during transcription backpressure
        var processedFrame = _echoCancel.ProcessFrame(e.Frame);
        _ringBuffer.Write(processedFrame);

        // Skip VAD processing if all workers are busy (skip work, not audio)
        if (_transcriptionWorker.AllWorkersBusy)
            return;

        // VAD-based early termination check - skip for PTT-driven windows (jury radio)
        // and no-response windows (DSQ announcements where operator should stay silent)
        // PTT windows close when operator releases PTT; no-response windows use timer-based evaluation
        if (shouldCheckVad)
        {
            CheckVadEarlyTermination(processedFrame);
        }
    }

    private void CheckVadEarlyTermination(AudioFrame frame)
    {
        var currentTicks = DateTime.UtcNow.Ticks;

        // Calculate frame audio level (RMS)
        var level = CalculateFrameLevel(frame.Samples);

        lock (_lock)
        {
            // Check if speech is detected
            if (level >= _config.VadSpeechThreshold)
            {
                // Track first voice detection for timing diagnostics
                if (!_voiceDetectedInWindow)
                {
                    var activeWindow = _windowManager.ActiveWindow;
                    if (activeWindow != null && activeWindow.FirstVoiceTime == null)
                    {
                        activeWindow.FirstVoiceTime = DateTime.UtcNow;
                        _logger.Debug(
                            "First voice detected in window {WindowId} at {Ms}ms from activation",
                            activeWindow.Id,
                            (activeWindow.FirstVoiceTime.Value - activeWindow.StartTime)?.TotalMilliseconds ?? 0);
                    }
                }

                _voiceDetectedInWindow = true;
                _lastVoiceHeardTicks = currentTicks;
                return; // Speech detected, keep window open
            }

            // Only consider early termination if voice was detected
            if (!_voiceDetectedInWindow || _lastVoiceHeardTicks == 0)
                return;

            // Check if minimum window duration has elapsed
            var windowDurationMs = TimeSpan.FromTicks(currentTicks - _windowActivatedTicks).TotalMilliseconds;
            if (windowDurationMs < _config.VadMinWindowMs)
                return;

            // Check if silence duration exceeds threshold
            var silenceDurationMs = TimeSpan.FromTicks(currentTicks - _lastVoiceHeardTicks).TotalMilliseconds;
            if (silenceDurationMs < _config.VadSilenceThresholdMs)
                return;

            _logger.Information(
                "VAD early termination triggered: voice detected, {SilenceMs:F0}ms silence after {WindowMs:F0}ms",
                silenceDurationMs,
                windowDurationMs);
        }

        // Trigger early window close (outside lock to avoid deadlock)
        StopWindowTimer();
        _windowManager.CloseActiveWindow(_ringBuffer);
    }

    private static float CalculateFrameLevel(ReadOnlyMemory<short> samples)
    {
        if (samples.Length == 0)
            return 0f;

        // Calculate RMS (Root Mean Square) level
        var span = samples.Span;
        double sumSquares = 0;
        for (int i = 0; i < span.Length; i++)
        {
            var normalized = span[i] / 32768.0;
            sumSquares += normalized * normalized;
        }

        return (float)Math.Sqrt(sumSquares / span.Length);
    }

    private void OnCaptureError(object? sender, AudioCaptureErrorEventArgs e)
    {
        _logger.Error(e.Exception, "Audio capture error: {Message}", e.Message);
        RaiseError($"Audio capture error: {e.Message}", e.Exception);
    }

    private void StartWindowTimer(TimeSpan duration)
    {
        StopWindowTimer();

        _windowTimer = new Timer(duration.TotalMilliseconds);
        _windowTimer.Elapsed += OnWindowTimerElapsed;
        _windowTimer.AutoReset = false;
        _windowTimer.Start();

        _logger.Debug("Window timer started: {Duration}ms", duration.TotalMilliseconds);
    }

    private void StopWindowTimer()
    {
        if (_windowTimer != null)
        {
            _windowTimer.Stop();
            _windowTimer.Elapsed -= OnWindowTimerElapsed;
            _windowTimer.Dispose();
            _windowTimer = null;
        }
    }

    private void OnWindowTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        _logger.Debug("Window timer elapsed");

        // Close the active window
        _windowManager.CloseActiveWindow(_ringBuffer);
    }

    private void StartPttTimeoutTimer()
    {
        StopPttTimeoutTimer();

        _pttTimeoutTimer = new Timer(PttTimeoutSeconds * 1000);
        _pttTimeoutTimer.Elapsed += OnPttTimeoutElapsed;
        _pttTimeoutTimer.AutoReset = false;
        _pttTimeoutTimer.Start();

        _logger.Debug("PTT timeout timer started: {Duration}s", PttTimeoutSeconds);
    }

    private void StopPttTimeoutTimer()
    {
        if (_pttTimeoutTimer != null)
        {
            _pttTimeoutTimer.Stop();
            _pttTimeoutTimer.Elapsed -= OnPttTimeoutElapsed;
            _pttTimeoutTimer.Dispose();
            _pttTimeoutTimer = null;
        }
    }

    private void StartNoResponseTimer()
    {
        StopNoResponseTimer();

        _noResponseTimer = new Timer(NoResponseMonitorSeconds * 1000);
        _noResponseTimer.Elapsed += OnNoResponseTimerElapsed;
        _noResponseTimer.AutoReset = false;
        _noResponseTimer.Start();

        _logger.Debug("No-response monitoring timer started: {Duration}s", NoResponseMonitorSeconds);
    }

    private void StopNoResponseTimer()
    {
        if (_noResponseTimer != null)
        {
            _noResponseTimer.Stop();
            _noResponseTimer.Elapsed -= OnNoResponseTimerElapsed;
            _noResponseTimer.Dispose();
            _noResponseTimer = null;
        }
    }

    /// <summary>
    /// Called when the no-response monitoring period expires.
    /// If no PTT was pressed, the operator correctly stayed silent - PASS.
    /// </summary>
    private void OnNoResponseTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        _logger.Information("No-response timer elapsed - operator correctly stayed silent: PASS");

        ParrotWindow? pendingWindow;

        lock (_lock)
        {
            pendingWindow = _noResponsePendingWindow;
            _noResponsePendingWindow = null;
        }

        if (pendingWindow != null)
        {
            var passScore = new ParrotScore
            {
                Passed = true,
                Reason = "Correct: operator did not respond to jury DSQ announcement",
                CallType = pendingWindow.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = pendingWindow.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = TimeSpan.FromSeconds(NoResponseMonitorSeconds),
                Timestamp = DateTime.UtcNow
            };

            _eventDispatcher.Post(() =>
            {
                RaiseScoreReady(passScore);
                _statistics.RecordScore(passScore);
            });

            // Clear the active window
            _windowManager.AbortActiveWindow();
        }
    }

    private void OnPttTimeoutElapsed(object? sender, ElapsedEventArgs e)
    {
        _logger.Warning("PTT timeout timer elapsed!");

        ParrotWindow? pendingWindow;

        lock (_lock)
        {
            pendingWindow = _pttPendingWindow;
            _pttPendingWindow = null;
            _pttCapturing = false;
        }

        if (pendingWindow != null)
        {
            _logger.Warning(
                "PTT timeout: no response for jury radio call {WindowId}: {Phrase}",
                pendingWindow.Id,
                pendingWindow.ExpectedCall.ExpectedPhrase);

            // Abort the window and fire a fail score

            var failScore = new ParrotScore
            {
                Passed = false,
                Skipped = false,
                Reason = "No PTT response within timeout",
                CallType = pendingWindow.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = pendingWindow.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = TimeSpan.FromSeconds(PttTimeoutSeconds),
                Timestamp = DateTime.UtcNow
            };
            RaiseScoreReady(failScore);
            _statistics.RecordScore(failScore);
        }

        StopAudioCapture();
    }

    private void OnPttStateChanged(object? sender, PttStateChangedEventArgs e)
    {
        _logger.Debug("PTT state changed: IsPressed={IsPressed}, HasPendingWindow={HasPending}, IsCapturing={IsCapturing}, HasNoResponseWindow={HasNoResponse}",
            e.IsPressed, _pttPendingWindow != null, _pttCapturing, _noResponsePendingWindow != null);

        // Re-raise for UI binding
        RaisePttStateChanged(e);

        // Check for no-response violation FIRST (DSQ announcements where operator should stay silent)
        ParrotWindow? noResponseWindow = null;
        lock (_lock)
        {
            if (_noResponsePendingWindow != null && e.IsPressed)
            {
                // PTT pressed during no-response window - FAIL!
                noResponseWindow = _noResponsePendingWindow;
                _noResponsePendingWindow = null;
                StopNoResponseTimer();
            }
        }

        if (noResponseWindow != null)
        {
            _logger.Warning("PTT pressed during no-response window - operator incorrectly responded to DSQ announcement: FAIL");

            var failScore = new ParrotScore
            {
                Passed = false,
                Reason = "Operator incorrectly responded to jury DSQ announcement (should not use PTT)",
                CallType = noResponseWindow.ExpectedCall.Type,
                TranscribedText = "(PTT was pressed)",
                NormalizedText = string.Empty,
                ExpectedCall = noResponseWindow.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = TimeSpan.FromSeconds(NoResponseMonitorSeconds),
                Timestamp = DateTime.UtcNow
            };

            _eventDispatcher.Post(() =>
            {
                RaiseScoreReady(failScore);
                _statistics.RecordScore(failScore);
            });

            // Clear the active window
            _windowManager.AbortActiveWindow();
            return; // Don't process further
        }

        // Track PTT during time-based windows (starter/finish) - skip their transcription
        // Time-based window = active window that's NOT PTT-driven and NOT no-response
        lock (_lock)
        {
            if (e.IsPressed &&
                _windowManager.ActiveWindow != null &&
                _pttPendingWindow == null &&
                _noResponsePendingWindow == null)
            {
                _pttHeldDuringTimeBasedWindow = true;
                _logger.Information("PTT pressed during time-based window - will skip transcription (overlapping comms)");
            }
        }

        ParrotWindow? windowToProcess = null;
        long? endTicksUtc = null;

        lock (_lock)
        {
            if (_pttPendingWindow == null)
            {
                _logger.Debug("PTT event ignored: no pending window waiting for PTT");
                return; // Not waiting for PTT
            }

            // Convert timestamp to UTC ticks (defensive in case of mixed timebases)
            var timestampTicksUtc = e.Timestamp.Kind == DateTimeKind.Utc
                ? e.Timestamp.Ticks
                : e.Timestamp.ToUniversalTime().Ticks;

            if (e.IsPressed)
            {
                // PTT pressed - start capturing
                _pttCapturing = true;
                _pttCaptureStartTicks = timestampTicksUtc;
                _ringBuffer.Clear(); // Clear buffer to start fresh

                _logger.Information(
                    "PTT pressed - started capturing for jury radio: {WindowId}",
                    _pttPendingWindow.Id);
            }
            else if (_pttCapturing)
            {
                // PTT released - stop capturing and process
                windowToProcess = _pttPendingWindow;
                endTicksUtc = timestampTicksUtc;
                _pttPendingWindow = null;
                _pttCapturing = false;

                StopPttTimeoutTimer();

                _logger.Information(
                    "PTT released - processing jury radio capture: {WindowId}",
                    windowToProcess.Id);
            }
        }

        // Process outside the lock to avoid deadlocks
        if (windowToProcess != null && endTicksUtc.HasValue)
        {
            ProcessPttCapture(windowToProcess, endTicksUtc.Value);

            // Clear the active window so subsequent windows can be activated
            _logger.Debug("Clearing active window after PTT capture");
            _windowManager.AbortActiveWindow();
        }
    }

    private void ProcessPttCapture(ParrotWindow window, long endTicksUtc)
    {
        // Guard against inverted or zero-length ranges
        if (endTicksUtc <= _pttCaptureStartTicks)
        {
            _logger.Warning(
                "PTT capture ignored: end <= start (start={Start}, end={End})",
                _pttCaptureStartTicks, endTicksUtc);
            return;
        }

        // Extract audio from ring buffer (from PTT press to release)
        var segment = _ringBuffer.ReadRange(_pttCaptureStartTicks, endTicksUtc);

        short[] audioSamples;
        if (segment.HasValue)
        {
            audioSamples = segment.Value.Samples;
            _logger.Debug(
                "Extracted {SampleCount} samples for PTT capture {WindowId}",
                audioSamples.Length,
                window.Id);
        }
        else
        {
            _logger.Warning("No audio available for PTT capture {WindowId}", window.Id);
            audioSamples = Array.Empty<short>();
        }

        // Mark window as PTT-held and set captured audio
        window.PttHeldDuringWindow = true;
        window.CapturedAudio = audioSamples;
        window.EndTime = DateTime.UtcNow;

        // Queue to dedicated jury workers (never skipped)
        var workItem = new TranscriptionWorkItem
        {
            Window = window,
            AudioSamples = audioSamples,
            PttHeld = true
        };

        _transcriptionWorker.EnqueueJury(workItem);


        StopAudioCaptureIfIdle();
    }

    private void OnWindowReady(object? sender, ParrotWindowReadyEventArgs e)
    {
        var window = e.Window;

        _logger.Information(
            "Window ready, queueing for transcription: {WindowId}, {SampleCount} samples",
            window.Id,
            e.AudioSamples.Length);

        // Skip transcription if PTT was held during this time-based window (overlapping comms)
        bool skipForOverlap;
        lock (_lock)
        {
            skipForOverlap = _pttHeldDuringTimeBasedWindow;
            _pttHeldDuringTimeBasedWindow = false;
        }

        if (skipForOverlap)
        {
            _logger.Information("Skipping transcription due to overlapping comms (PTT held during window)");
            var skippedScore = new ParrotScore
            {
                Passed = false,
                Skipped = true,
                Reason = "Overlapping comms",
                CallType = window.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = window.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = window.WindowDuration,
                Timestamp = DateTime.UtcNow
            };
            CompleteWindow(window, skippedScore);
            return;
        }

        // Queue work item to background worker
        // Note: PTT-driven windows (jury radio) bypass this path via ProcessPttCapture()
        var workItem = new TranscriptionWorkItem
        {
            Window = window,
            AudioSamples = e.AudioSamples,
            PttHeld = window.PttHeldDuringWindow
        };

        if (!_transcriptionWorker.TryEnqueue(workItem))
        {
            // Workers are busy - fire skipped score event so UI shows this check was skipped
            var skippedScore = new ParrotScore
            {
                Passed = false,
                Skipped = true,
                Reason = "Skipped: workers busy",
                CallType = window.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = window.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = window.WindowDuration,
                Timestamp = DateTime.UtcNow
            };
            CompleteWindow(window, skippedScore);
        }
    }

    private void OnTranscriptionStarted(object? sender, TranscriptionStartedEventArgs e)
    {
        // Notify UI that transcription is in progress
        RaiseTranscribing(e.Window);
    }

    private void OnTranscriptionCompleted(object? sender, TranscriptionCompletedEventArgs e)
    {
        CompleteWindow(e.Window, e.Score);
    }

    private void OnTranscriptionError(object? sender, TranscriptionErrorEventArgs e)
    {
        _logger.Error(e.Exception, "Error processing window {WindowId}", e.Window.Id);
        RaiseError($"Error processing window: {e.Message}", e.Exception);
    }

    private void CompleteWindow(ParrotWindow window, ParrotScore score)
    {
        _windowManager.CompleteWindow(window.Id, score);
        _statistics.RecordScore(score);

        // Log enhanced timing diagnostics
        LogWindowLifecycle(window, score);

        RaiseScoreReady(score);

        StopAudioCaptureIfIdle();
    }

    private void LogWindowLifecycle(ParrotWindow window, ParrotScore score)
    {
        var createdToActivated = window.StartTime.HasValue
            ? (window.StartTime.Value - window.CreatedTime).TotalMilliseconds
            : 0;

        var activatedToClosed = window.StartTime.HasValue && window.EndTime.HasValue
            ? (window.EndTime.Value - window.StartTime.Value).TotalMilliseconds
            : 0;

        var closedToTranscribed = window.EndTime.HasValue && window.TranscriptionEndTime.HasValue
            ? (window.TranscriptionEndTime.Value - window.EndTime.Value).TotalMilliseconds
            : 0;

        var totalLatency = window.TranscriptionEndTime.HasValue
            ? (window.TranscriptionEndTime.Value - window.CreatedTime).TotalMilliseconds
            : 0;

        var firstVoiceLatency = window.StartTime.HasValue && window.FirstVoiceTime.HasValue
            ? (window.FirstVoiceTime.Value - window.StartTime.Value).TotalMilliseconds
            : (double?)null;

        _logger.Information(
            "Window {WindowId} lifecycle: Created→Active={CreatedToActive}ms, Active→Closed={ActiveToClosed}ms, " +
            "Closed→Transcribed={ClosedToTranscribed}ms, Total={Total}ms, FirstVoice={FirstVoice}ms, Result={Result}",
            window.Id,
            createdToActivated,
            activatedToClosed,
            closedToTranscribed,
            totalLatency,
            firstVoiceLatency?.ToString("F0") ?? "N/A",
            score.Passed ? "PASS" : score.Skipped ? "SKIP" : "FAIL");
    }

    private void RaiseError(string message, Exception? exception = null)
    {
        _eventDispatcher.Post(() => Error?.Invoke(this, new ParrotErrorEventArgs
        {
            Message = message,
            Exception = exception
        }));
    }

    private void RaiseScoreReady(ParrotScore score)
    {
        _eventDispatcher.Post(() => ScoreReady?.Invoke(this, new ParrotScoreEventArgs { Score = score }));
    }

    private void RaiseTranscribing(ParrotWindow window)
    {
        _eventDispatcher.Post(() => Transcribing?.Invoke(this, new ParrotTranscribingEventArgs { Window = window }));
    }

    private void RaisePttStateChanged(PttStateChangedEventArgs args)
    {
        _eventDispatcher.Post(() => PttStateChanged?.Invoke(this, args));
    }

    private void AbortActiveWindowForOverlap()
    {
        // Stop the window timer
        StopWindowTimer();

        // Abort the active window and get it back
        var abortedWindow = _windowManager.AbortActiveWindow();
        if (abortedWindow != null)
        {
            // Fire skipped score for the aborted window
            var skippedScore = new ParrotScore
            {
                Passed = false,
                Skipped = true,
                Reason = "Skipped: overlapping TTS",
                CallType = abortedWindow.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = abortedWindow.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = abortedWindow.WindowDuration,
                Timestamp = DateTime.UtcNow
            };
            RaiseScoreReady(skippedScore);
            _statistics.RecordScore(skippedScore);

            _logger.Information(
                "Aborted window {WindowId} for {Type} due to overlapping TTS",
                abortedWindow.Id,
                abortedWindow.ExpectedCall.Type);
        }

        // Also clear any pending windows (with skip scores)
        ClearPendingWindowsWithSkipScores();
    }

    private void ClearPendingWindowsWithSkipScores()
    {
        var pendingWindows = _windowManager.GetAndClearPendingWindows();
        foreach (var window in pendingWindows)
        {
            var skippedScore = new ParrotScore
            {
                Passed = false,
                Skipped = true,
                Reason = "Skipped: overlapping TTS",
                CallType = window.ExpectedCall.Type,
                TranscribedText = string.Empty,
                NormalizedText = string.Empty,
                ExpectedCall = window.ExpectedCall,
                TranscriptionTime = TimeSpan.Zero,
                WindowDuration = window.WindowDuration,
                Timestamp = DateTime.UtcNow
            };
            RaiseScoreReady(skippedScore);
            _statistics.RecordScore(skippedScore);

            _logger.Information(
                "Fired skip score for pending window {WindowId} ({Type}) due to overlapping TTS",
                window.Id,
                window.ExpectedCall.Type);
        }
    }
}
