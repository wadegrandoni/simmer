using System.Runtime.Versioning;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;
using Simmer.Core.Timing;

namespace Simmer.Core.Scenarios.FalseEvents;

/// <summary>
/// Orchestrates false start and finish events during a race simulation.
/// Schedules errant pulses at random times and manages the inquiry/response flow.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class FalseEventOrchestrator : IDisposable
{
    private readonly ITimingProvider _timingProvider;
    private readonly IPromptPlayer _promptPlayer;
    private readonly IParrotOrchestrator? _parrotOrchestrator;
    private readonly SimulationLog _log;
    private readonly RaceConfiguration _config;
    private readonly CancellationToken _ct;
    private readonly Random _random = new();
    private readonly object _stateLock = new();

    private List<string> _bibsOnCourse = new();
    private string? _lastFinishedBib;
    private string? _bibInGate;
    private int _remainingFalseEvents;
    private int _totalCompetitors;
    private int _completedCompetitors;
    private bool _raceStarted;
    private bool _actualRaceStarted;
    private readonly List<Task> _scheduledTasks = new();
    private readonly CancellationTokenSource _internalCts;
    private bool _disposed;

    // Track when false events can occur (avoid clustering)
    private DateTime _lastFalseEventTime = DateTime.MinValue;
    private static readonly TimeSpan MinTimeBetweenFalseEvents = TimeSpan.FromSeconds(30);

    public FalseEventOrchestrator(
        ITimingProvider timingProvider,
        IPromptPlayer promptPlayer,
        IParrotOrchestrator? parrotOrchestrator,
        SimulationLog log,
        RaceConfiguration config,
        CancellationToken ct)
    {
        _timingProvider = timingProvider;
        _promptPlayer = promptPlayer;
        _parrotOrchestrator = parrotOrchestrator;
        _log = log;
        _config = config;
        _ct = ct;
        _remainingFalseEvents = config.FalseStartFinishCount;
        _internalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    }

    /// <summary>
    /// Starts the false event orchestrator. Runs concurrently with the simulation.
    /// </summary>
    public async Task StartAsync()
    {
        if (_remainingFalseEvents <= 0) return;

        try
        {
            // Wait for actual race to start (not forerunners)
            while (!_actualRaceStarted && !_ct.IsCancellationRequested)
            {
                await Task.Delay(100, _ct);
            }

            // Schedule false events throughout the race
            while (_remainingFalseEvents > 0 && !_ct.IsCancellationRequested)
            {
                // More random delay between 10-60 seconds (adjusted for simulation speed)
                var delayMs = _random.Next(10000, 60000) / _config.SimulationSpeed;
                await Task.Delay(TimeSpan.FromMilliseconds(delayMs), _internalCts.Token);

                // Check if we can trigger a false event
                if (ShouldTriggerFalseEvent())
                {
                    await TriggerFalseEventAsync();
                }

                // Check if race is complete
                lock (_stateLock)
                {
                    if (_completedCompetitors >= _totalCompetitors && _totalCompetitors > 0)
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when simulation stops
        }
    }

    /// <summary>
    /// Updates internal state when simulation state changes.
    /// </summary>
    public void OnStateChanged(SimulationStateChangedEventArgs args)
    {
        lock (_stateLock)
        {
            _bibsOnCourse = args.BibsOnCourse.ToList();
            _lastFinishedBib = args.LastFinishedBib;
            _bibInGate = args.CurrentBibInGate;
            _completedCompetitors = args.CompletedCount;
            _totalCompetitors = args.TotalCount;

            if (!_raceStarted && (_bibsOnCourse.Count > 0 || _completedCompetitors > 0))
            {
                _raceStarted = true;
            }

            // Detect actual race start (non-forerunner on course or finished)
            if (!_actualRaceStarted)
            {
                var hasNonForerunnerOnCourse = _bibsOnCourse.Any(b => !IsForerunnerBib(b));
                var hasNonForerunnerFinished = _lastFinishedBib != null && !IsForerunnerBib(_lastFinishedBib);

                if (hasNonForerunnerOnCourse || hasNonForerunnerFinished)
                {
                    _actualRaceStarted = true;
                }
            }
        }
    }

    /// <summary>
    /// Checks if a display bib (e.g., "F1", "F2", "F3" or numeric) is a forerunner.
    /// </summary>
    private static bool IsForerunnerBib(string? displayBib)
    {
        if (string.IsNullOrEmpty(displayBib)) return false;
        var internalBib = Bib.ToInternalFormat(displayBib);
        return new Bib(internalBib).IsForerunner;
    }

    private bool ShouldTriggerFalseEvent()
    {
        if (_remainingFalseEvents <= 0) return false;
        if (DateTime.Now - _lastFalseEventTime < MinTimeBetweenFalseEvents) return false;

        lock (_stateLock)
        {
            // Need either a bib in gate (for false start) or bibs on course (for false finish)
            return _bibInGate != null || _bibsOnCourse.Count > 0;
        }
    }

    private async Task TriggerFalseEventAsync()
    {
        bool canDoFalseStart;
        bool canDoFalseFinish;
        string? lastOnCourse;
        string? lastFinished;

        lock (_stateLock)
        {
            canDoFalseStart = _bibInGate != null;
            canDoFalseFinish = _lastFinishedBib != null;
            lastOnCourse = _bibsOnCourse.LastOrDefault();
            lastFinished = _lastFinishedBib;
        }

        // Choose between false start and false finish based on what's possible
        bool doFalseStart;
        if (canDoFalseStart && canDoFalseFinish)
        {
            doFalseStart = _random.Next(2) == 0;
        }
        else if (canDoFalseStart)
        {
            doFalseStart = true;
        }
        else if (canDoFalseFinish)
        {
            doFalseStart = false;
        }
        else
        {
            return; // No valid option
        }

        _lastFalseEventTime = DateTime.Now;
        _remainingFalseEvents--;

        if (doFalseStart)
        {
            await ExecuteFalseStartAsync(lastOnCourse ?? "unknown");
        }
        else
        {
            await ExecuteFalseFinishAsync(lastFinished ?? "unknown");
        }
    }

    private async Task ExecuteFalseStartAsync(string lastOnCourseBib)
    {
        // 1. Send the errant start pulse (F11)
        var pulseSuccess = await _timingProvider.SendStartPulseAsync();
        _log.LogFalseStartPulse("Errant start pulse");
        if (!pulseSuccess)
        {
            System.Diagnostics.Debug.WriteLine("Warning: Failed to send false start pulse - focus acquisition failed");
        }
        Console.Beep(800, 100);  // Alert operator to the rogue pulse

        // 2. Register expected call - operator should ASK the question
        //    The operator notices the pulse doesn't match any verbal call
        var promptId = Guid.NewGuid();
        var expectedCall = new ExpectedCall
        {
            Type = ParrotType.FalseStartInquiry,
            PrimaryBib = new Bib(lastOnCourseBib),
            ExpectedPhrase = "Starter report last skier started",
            PromptId = promptId,
            RequiresPttHeld = false,
            ExpectedPhraseKeywords = new[] { "report", "last", "start" },
            RequiredBibMentions = 0
        };

        // 3. Subscribe to ScoreReady BEFORE calling PlayAsync to avoid race condition
        //    When overlap is detected, PlayAsync may fire ScoreReady during the call itself
        var timeout = TimeSpan.FromSeconds(7 / _config.SimulationSpeed);
        var tcs = new TaskCompletionSource<ParrotScore>();

        void OnScoreReady(object? sender, ParrotScoreEventArgs e)
        {
            if (e.Score.ExpectedCall.PromptId == promptId)
                tcs.TrySetResult(e.Score);
        }

        if (_parrotOrchestrator != null)
            _parrotOrchestrator.ScoreReady += OnScoreReady;

        ParrotScore? score = null;
        try
        {
            // 4. Now call PlayAsync (may fire ScoreReady for skipped windows due to overlap)
            await _promptPlayer.PlayAsync(new PromptRequest(
                Persona: "Starter",
                Text: "", // No announcement - operator initiates
                Expected: expectedCall
            ), _internalCts.Token);

            // 5. Wait full timeout - operator needs time to notice the rogue pulse and ask
            await Task.Delay(timeout, _internalCts.Token);

            // Capture score if one arrived (may be null if window was skipped or no response)
            if (tcs.Task.IsCompleted && !tcs.Task.IsFaulted)
                score = tcs.Task.Result;

            // 6. Starter responds with the actual last bib (regardless of pass/fail)
            var responseBib = new Bib(lastOnCourseBib);
            await _promptPlayer.PlayAsync(new PromptRequest(
                Persona: "Starter",
                Text: $"Last on course bib {responseBib.AnnouncementValue}",
                Expected: null
            ), _internalCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Expected when simulation stops or orchestrator is disposed
        }
        finally
        {
            if (_parrotOrchestrator != null)
                _parrotOrchestrator.ScoreReady -= OnScoreReady;
        }
    }

    private async Task ExecuteFalseFinishAsync(string lastFinishedBib)
    {
        // 1. Send the errant finish pulse (F12)
        var pulseSuccess = await _timingProvider.SendFinishPulseAsync();
        _log.LogFalseFinishPulse("Errant finish pulse");
        if (!pulseSuccess)
        {
            System.Diagnostics.Debug.WriteLine("Warning: Failed to send false finish pulse - focus acquisition failed");
        }
        Console.Beep(800, 100);  // Alert operator to the rogue pulse

        // 2. Register expected call - operator should ASK the question
        //    The operator notices the pulse doesn't match any verbal call
        var promptId = Guid.NewGuid();
        var expectedCall = new ExpectedCall
        {
            Type = ParrotType.FalseFinishInquiry,
            PrimaryBib = new Bib(lastFinishedBib),
            ExpectedPhrase = "Finisher report last skier finished",
            PromptId = promptId,
            RequiresPttHeld = false,
            ExpectedPhraseKeywords = new[] { "report", "last", "finish" },
            RequiredBibMentions = 0
        };

        // 3. Subscribe to ScoreReady BEFORE calling PlayAsync to avoid race condition
        //    When overlap is detected, PlayAsync may fire ScoreReady during the call itself
        var timeout = TimeSpan.FromSeconds(7 / _config.SimulationSpeed);
        var tcs = new TaskCompletionSource<ParrotScore>();

        void OnScoreReady(object? sender, ParrotScoreEventArgs e)
        {
            if (e.Score.ExpectedCall.PromptId == promptId)
                tcs.TrySetResult(e.Score);
        }

        if (_parrotOrchestrator != null)
            _parrotOrchestrator.ScoreReady += OnScoreReady;

        ParrotScore? score = null;
        try
        {
            // 4. Now call PlayAsync (may fire ScoreReady for skipped windows due to overlap)
            await _promptPlayer.PlayAsync(new PromptRequest(
                Persona: "Finish",
                Text: "", // No announcement - operator initiates
                Expected: expectedCall
            ), _internalCts.Token);

            // 5. Wait full timeout - operator needs time to notice the rogue pulse and ask
            await Task.Delay(timeout, _internalCts.Token);

            // Capture score if one arrived (may be null if window was skipped or no response)
            if (tcs.Task.IsCompleted && !tcs.Task.IsFaulted)
                score = tcs.Task.Result;

            // 6. Finish controller responds with the actual last finisher
            var responseBib = new Bib(lastFinishedBib);
            await _promptPlayer.PlayAsync(new PromptRequest(
                Persona: "Finish",
                Text: $"Last finish was bib {responseBib.AnnouncementValue}",
                Expected: null
            ), _internalCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Expected when simulation stops or orchestrator is disposed
        }
        finally
        {
            if (_parrotOrchestrator != null)
                _parrotOrchestrator.ScoreReady -= OnScoreReady;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _internalCts.Cancel();
        _internalCts.Dispose();
    }
}
