using System.Runtime.Versioning;
using Serilog;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Scenarios.StartPlans;
using IReRunRetryTracker = Simmer.Core.Scenarios.FinishPlans.IReRunRetryTracker;
using Simmer.Core.Speech;
using Simmer.Core.Timing;

namespace Simmer.Core.Simulation;

public class SimulationStateChangedEventArgs : EventArgs
{
    public required List<SkierState> Skiers { get; init; }
    public string? CurrentBibInGate { get; init; }
    public List<string> BibsOnCourse { get; init; } = new();
    public string? LastFinishedBib { get; init; }
    public int CompletedCount { get; init; }
    public int TotalCount { get; init; }
    public List<string> AnnouncedDnfBibs { get; init; } = new();
}

[SupportedOSPlatform("windows")]
public class RaceSimulator : IDisposable, IRaceSimulatorHooks
{
    private readonly IRaceSpeechService _speechService;
    private readonly ITimingProvider _timingProvider;
    private readonly RaceConfiguration _config;
    private readonly ILogger? _logger;
    private readonly List<SkierState> _skiers = new();
    private readonly SimulationLog _log = new();
    private readonly Random _random = new();
    private IFinishPlanProvider? _finishPlanProvider;
    private IStartPlanProvider? _startPlanProvider;
    private IDnsRetryTracker? _dnsRetryTracker;
    private IReRunRetryTracker? _reRunRetryTracker;
    private List<Bib>? _currentBibsOnCourse;

    private CancellationTokenSource? _cancellationTokenSource;
    private bool _isPaused;
    private bool _isRunning;
    private readonly object _pauseLock = new();
    private readonly ManualResetEventSlim _pauseEvent = new(true);

    // Full interval tracking
    private TaskCompletionSource<bool>? _waitForFinishTcs;
    private Bib? _waitingForBib;
    private readonly HashSet<Bib> _fullIntervalBibs = new();

    // Track DNF announcements in order (thread-safe for concurrent access)
    private readonly List<Bib> _announcedDnfBibs = new();
    private readonly object _dnfLock = new();

    public event EventHandler<SimulationStateChangedEventArgs>? StateChanged;
    public event EventHandler<string>? StatusMessageChanged;
    public event EventHandler<int>? CountdownChanged;

    public SimulationLog Log => _log;
    public bool IsRunning => _isRunning;
    public bool IsPaused => _isPaused;
    public IReadOnlyList<SkierState> Skiers => _skiers;
    public IReadOnlyList<Bib> AnnouncedDnfBibs => _announcedDnfBibs;

    /// <summary>
    /// Sets a custom finish plan provider for scenario-based finishes.
    /// If not set, uses a default provider that executes normal finishes.
    /// </summary>
    public void SetFinishPlanProvider(IFinishPlanProvider provider)
    {
        _finishPlanProvider = provider;
    }

    /// <summary>
    /// Sets a custom start plan provider for scenario-based starts (DNS, false starts, etc.).
    /// If not set, uses a default provider that executes normal starts.
    /// </summary>
    public void SetStartPlanProvider(IStartPlanProvider provider)
    {
        _startPlanProvider = provider;
    }

    /// <summary>
    /// Sets the DNS retry tracker for provisional starts.
    /// When set, DNS'd racers can be rescheduled for provisional starts later in the race.
    /// </summary>
    public void SetDnsRetryTracker(IDnsRetryTracker tracker)
    {
        _dnsRetryTracker = tracker;
    }

    /// <summary>
    /// Sets the re-run retry tracker for provisional re-run starts.
    /// When set, re-run racers can be rescheduled for provisional starts later in the race.
    /// </summary>
    public void SetReRunRetryTracker(IReRunRetryTracker tracker)
    {
        _reRunRetryTracker = tracker;
    }

    /// <summary>
    /// Creates the default finish plan context.
    /// </summary>
    public FinishPlanContext CreateFinishPlanContext()
    {
        return new FinishPlanContext
        {
            SpeechService = _speechService,
            TimingProvider = _timingProvider,
            Config = _config,
            Log = _log,
            Random = _random,
            WaitIfPaused = WaitIfPausedAsync,
            RaiseStatusMessage = RaiseStatusMessage
        };
    }

    public RaceSimulator(
        IRaceSpeechService speechService,
        ITimingProvider timingProvider,
        RaceConfiguration config,
        ILogger? logger = null)
    {
        _speechService = speechService;
        _timingProvider = timingProvider;
        _config = config;
        _logger = logger?.ForContext<RaceSimulator>();
        _logger?.Information("RaceSimulator created for {RaceName}", config.RaceName);
    }

    public void InitializeFromRace(Race race)
    {
        _skiers.Clear();
        lock (_dnfLock) { _announcedDnfBibs.Clear(); }

        IEnumerable<Competitor> competitors = race.Competitors.OrderBy(c => c.StartNumber);

        // Filter out forerunners if configured to skip them
        if (_config.SkipForerunners)
        {
            competitors = competitors.Where(c => !new Bib(c.Bib).IsForerunner);
        }

        foreach (var comp in competitors)
        {
            _skiers.Add(new SkierState
            {
                Bib = comp.Bib,
                Name = comp.Name,
                StartPosition = comp.StartNumber,
                Status = SkierStatus.NotStarted
            });
        }
    }

    public void InitializeWithBibCount(int count)
    {
        _skiers.Clear();
        lock (_dnfLock) { _announcedDnfBibs.Clear(); }
        for (int i = 1; i <= count; i++)
        {
            _skiers.Add(new SkierState
            {
                Bib = i,
                Name = $"Competitor {i}",
                StartPosition = i,
                Status = SkierStatus.NotStarted
            });
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _isRunning = true;
        _isPaused = false;

        try
        {
            RaiseStatusMessage("Race simulation starting...");
            _log.LogRaceStarted();

            // Determine which bibs need full interval
            InitializeFullIntervalBibs();

            // Initialize default plan providers if not set
            _finishPlanProvider ??= new DefaultFinishPlanProvider(CreateFinishPlanContext());
            _startPlanProvider ??= new DefaultStartPlanProvider();

            var bibsOnCourse = new List<Bib>();
            _currentBibsOnCourse = bibsOnCourse;

            // Track non-forerunner position separately for DNS retry tracker
            var nonForerunnerPosition = 0;
            var totalNonForerunners = _skiers.Count(s => !s.Bib.IsForerunner);

            for (int i = 0; i < _skiers.Count; i++)
            {
                await WaitIfPausedAsync();
                _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                var currentSkier = _skiers[i];
                var nextSkier = i + 1 < _skiers.Count ? _skiers[i + 1] : null;

                // Move skier to gate
                currentSkier.Status = SkierStatus.InGate;
                _log.LogSkierInGate(currentSkier.Bib);
                RaiseStateChanged(currentSkier.Bib, bibsOnCourse);

                await WaitIfPausedAsync();
                _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                // First racer: brief pause before start
                if (i == 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2 / _config.SimulationSpeed), _cancellationTokenSource.Token);
                }

                // Pre-calculate run time before start so visualization can sync
                // (StateChanged fires during start sequence and needs this value)
                var runTime = GetRandomizedRunTime();
                currentSkier.PlannedRunTime = runTime;

                // Execute start plan (handles DNS, normal starts, etc.)
                var startPlan = _startPlanProvider!.GetPlanFor(currentSkier);
                var didStart = await startPlan.ExecuteAsync(
                    currentSkier,
                    nextSkier,
                    bibsOnCourse,
                    startSequence: () => ExecuteStartSequenceAsync(currentSkier, nextSkier, bibsOnCourse),
                    _cancellationTokenSource.Token);

                // Only schedule finish if racer actually started
                if (didStart)
                {
                    _ = ProcessFinishAsync(currentSkier, currentSkier.PlannedRunTime!.Value, bibsOnCourse);
                }

                // Wait for inter-start interval before next racer (if any)
                if (nextSkier != null)
                {
                    // Check if next skier needs full interval (wait for current to finish)
                    // Only wait if current skier actually started - if they DNS'd, nothing to wait for
                    if (_fullIntervalBibs.Contains(nextSkier.Bib) && didStart)
                    {
                        _waitingForBib = currentSkier.Bib;
                        _waitForFinishTcs = new TaskCompletionSource<bool>();
                        RaiseStatusMessage("Waiting for course clear...");
                        _log.LogWaitingForCourseClear(nextSkier.Bib);
                        await _waitForFinishTcs.Task;
                        _waitForFinishTcs = null;
                        _waitingForBib = null;

                        // Small delay after finish before next start
                        await Task.Delay(TimeSpan.FromSeconds(2 / _config.SimulationSpeed), _cancellationTokenSource.Token);
                    }
                    else
                    {
                        await WaitIntervalAsync();
                    }

                    // Check for provisional start (only for non-forerunner positions)
                    // Use non-forerunner position to match DnsRetryTracker's position system
                    if (!currentSkier.Bib.IsForerunner)
                    {
                        var remainingNonForerunners = totalNonForerunners - nonForerunnerPosition - 1;

                        // Check for DNS provisional start
                        var provisionalBib = _dnsRetryTracker?.GetScheduledProvisionalStart(nonForerunnerPosition, remainingNonForerunners);
                        if (provisionalBib != null)
                        {
                            await ExecuteProvisionalStartAsync(provisionalBib.Value, nextSkier, bibsOnCourse);

                            // Wait for interval before the next scheduled racer
                            await WaitIntervalAsync();
                        }

                        // Check for re-run provisional start
                        var reRunBib = _reRunRetryTracker?.GetScheduledReRunStart(nonForerunnerPosition, remainingNonForerunners);
                        if (reRunBib != null)
                        {
                            await ExecuteProvisionalReRunStartAsync(reRunBib.Value, nextSkier, bibsOnCourse);

                            // Wait for interval before the next scheduled racer
                            await WaitIntervalAsync();
                        }
                    }
                }

                // Increment non-forerunner position after processing
                if (!currentSkier.Bib.IsForerunner)
                {
                    nonForerunnerPosition++;
                }
            }

            // Wait for all skiers to finish
            while (bibsOnCourse.Count > 0)
            {
                await Task.Delay(100, _cancellationTokenSource.Token);
            }

            _log.LogRaceCompleted();
            RaiseStatusMessage("Race completed!");
        }
        finally
        {
            _isRunning = false;
            _fullIntervalBibs.Clear();
            _currentBibsOnCourse = null;
        }
    }

    private void InitializeFullIntervalBibs()
    {
        _fullIntervalBibs.Clear();

        if (!_config.UseFullInterval) return;

        var forerunners = _skiers.Where(s => s.Bib.IsForerunner).ToList();
        var racers = _skiers.Where(s => !s.Bib.IsForerunner).ToList();

        // Second forerunner needs full interval - wait for first forerunner to finish
        if (forerunners.Count >= 2)
        {
            _fullIntervalBibs.Add(forerunners[1].Bib);
        }

        // First actual racer needs full interval - wait for last forerunner to finish
        if (forerunners.Count > 0 && racers.Count > 0)
        {
            _fullIntervalBibs.Add(racers.First().Bib);
        }

        // Last racer needs full interval - wait for second-to-last to finish
        if (racers.Count >= 2)
        {
            _fullIntervalBibs.Add(racers.Last().Bib);
        }
    }

    private async Task ProcessFinishAsync(SkierState skier, TimeSpan runTime, List<Bib> bibsOnCourse)
    {
        _logger?.Debug("ProcessFinishAsync started for Bib {Bib}, planned run time: {RunTime:F1}s",
            skier.Bib.DisplayValue, runTime.TotalSeconds);
        try
        {
            // Get the finish plan for this skier
            var plan = _finishPlanProvider!.GetPlanFor(skier);
            _logger?.Debug("Bib {Bib} using finish plan: {PlanType}", skier.Bib.DisplayValue, plan.GetType().Name);

            // Execute the plan (handles timing, speech, pulse, status update)
            await plan.ExecuteAsync(skier, runTime, bibsOnCourse, _cancellationTokenSource!.Token);
            _logger?.Debug("Bib {Bib} finish plan completed, status: {Status}", skier.Bib.DisplayValue, skier.Status);
        }
        catch (OperationCanceledException)
        {
            _logger?.Debug("ProcessFinishAsync cancelled for Bib {Bib}", skier.Bib.DisplayValue);
        }
        catch (Exception ex)
        {
            _logger?.Error(ex, "ProcessFinishAsync failed for Bib {Bib}", skier.Bib.DisplayValue);
        }
        finally
        {
            // ALWAYS remove from course, even on exception - prevents race from hanging
            lock (bibsOnCourse)
            {
                bibsOnCourse.Remove(skier.Bib);
            }

            RaiseStateChanged(null, bibsOnCourse, skier.Bib);

            // Signal full interval wait if someone is waiting for this specific finish
            if (_waitingForBib != null && skier.Bib.Equals(_waitingForBib))
            {
                _waitForFinishTcs?.TrySetResult(true);
            }
        }
    }

    /// <summary>
    /// Executes a provisional start for a racer who previously DNS'd.
    /// </summary>
    /// <param name="provisionalBib">The bib of the racer to start provisionally.</param>
    /// <param name="nextScheduledSkier">The next scheduled skier (for announcements).</param>
    /// <param name="bibsOnCourse">The list of bibs currently on course.</param>
    private async Task ExecuteProvisionalStartAsync(
        Bib provisionalBib,
        SkierState nextScheduledSkier,
        List<Bib> bibsOnCourse)
    {
        _logger?.Information("Executing provisional start for Bib {Bib}", provisionalBib.DisplayValue);

        // Find the skier state for the provisional racer
        var provisionalSkier = _skiers.FirstOrDefault(s => s.Bib.Value == provisionalBib.Value);
        if (provisionalSkier == null)
        {
            _logger?.Warning("Provisional skier not found for Bib {Bib}", provisionalBib.DisplayValue);
            return;
        }

        // Move to gate
        provisionalSkier.Status = SkierStatus.InGate;
        _log.LogSkierInGate(provisionalBib);
        RaiseStateChanged(provisionalBib, bibsOnCourse);
        RaiseStatusMessage($"Provisional start: Bib {provisionalBib.DisplayValue}");

        // Pre-calculate run time
        var runTime = GetRandomizedRunTime();
        provisionalSkier.PlannedRunTime = runTime;

        // Execute provisional start plan
        var startPlan = _startPlanProvider!.GetPlanFor(provisionalSkier);
        var didStart = await startPlan.ExecuteAsync(
            provisionalSkier,
            nextScheduledSkier,
            bibsOnCourse,
            startSequence: () => ExecuteStartSequenceAsync(provisionalSkier, nextScheduledSkier, bibsOnCourse),
            _cancellationTokenSource!.Token);

        // Schedule finish if started
        if (didStart)
        {
            _ = ProcessFinishAsync(provisionalSkier, runTime, bibsOnCourse);
        }
    }

    /// <summary>
    /// Executes a provisional re-run start for a racer who was granted a re-run.
    /// </summary>
    /// <param name="reRunBib">The bib of the racer to start their re-run.</param>
    /// <param name="nextScheduledSkier">The next scheduled skier (for announcements).</param>
    /// <param name="bibsOnCourse">The list of bibs currently on course.</param>
    private async Task ExecuteProvisionalReRunStartAsync(
        Bib reRunBib,
        SkierState nextScheduledSkier,
        List<Bib> bibsOnCourse)
    {
        _logger?.Information("Executing provisional re-run start for Bib {Bib}", reRunBib.DisplayValue);

        // Find the skier state for the re-run racer
        var reRunSkier = _skiers.FirstOrDefault(s => s.Bib.Value == reRunBib.Value);
        if (reRunSkier == null)
        {
            _logger?.Warning("Re-run skier not found for Bib {Bib}", reRunBib.DisplayValue);
            return;
        }

        // Move to gate
        reRunSkier.Status = SkierStatus.InGate;
        _log.LogSkierInGate(reRunBib);
        RaiseStateChanged(reRunBib, bibsOnCourse);
        RaiseStatusMessage($"Provisional re-run: Bib {reRunBib.DisplayValue}");

        // Pre-calculate run time
        var runTime = GetRandomizedRunTime();
        reRunSkier.PlannedRunTime = runTime;

        // Execute provisional re-run start plan
        var startPlan = _startPlanProvider!.GetPlanFor(reRunSkier);
        var didStart = await startPlan.ExecuteAsync(
            reRunSkier,
            nextScheduledSkier,
            bibsOnCourse,
            startSequence: () => ExecuteStartSequenceAsync(reRunSkier, nextScheduledSkier, bibsOnCourse),
            _cancellationTokenSource!.Token);

        // Schedule finish if started (re-run racers get a default finish plan)
        if (didStart)
        {
            _ = ProcessFinishAsync(reRunSkier, runTime, bibsOnCourse);
        }
    }

    private TimeSpan GetRandomizedRunTime()
    {
        // Add variance of +/- 5 seconds (adjusted for simulation speed)
        var baseTime = _config.GetRunTime();
        var offset = (_random.NextDouble() * 2 - 1) * 5 / _config.SimulationSpeed;
        return TimeSpan.FromSeconds(baseTime.TotalSeconds + offset);
    }

    private async Task ExecuteStartSequenceAsync(SkierState currentSkier, SkierState? nextSkier, List<Bib> bibsOnCourse)
    {
        if (_config.UseExplicitGoCommand)
        {
            // SL: GO command with variable timing
            await ExecuteSlalomStartAsync(currentSkier, nextSkier, bibsOnCourse);
        }
        else
        {
            // GS/SG/DH: Apply variability around zero, then start
            await ExecuteTimedStartAsync(currentSkier, nextSkier, bibsOnCourse);
        }
    }

    private async Task ExecuteSlalomStartAsync(SkierState currentSkier, SkierState? nextSkier, List<Bib> bibsOnCourse)
    {
        // Variable pre-GO delay (Start Referee assessing course clear, within variability range)
        var preGoDelaySeconds = _random.NextDouble() * _config.StartIntervalVariabilitySeconds;
        var preGoDelay = TimeSpan.FromSeconds(preGoDelaySeconds / _config.SimulationSpeed);
        await Task.Delay(preGoDelay, _cancellationTokenSource!.Token);

        // GO command
        RaiseStatusMessage($"Starter: GO! (Bib {currentSkier.Bib})");
        await _speechService.SpeakStarterGoAsync();
        _log.LogStarterGoCommand(currentSkier.Bib);

        // Reaction time delay (200-800ms)
        var reactionDelay = TimeSpan.FromMilliseconds(_random.Next(200, 800) / _config.SimulationSpeed);
        await Task.Delay(reactionDelay, _cancellationTokenSource.Token);

        // Send start pulse and announce
        await SendStartPulseAndAnnounceAsync(currentSkier, nextSkier, bibsOnCourse);
    }

    private async Task ExecuteTimedStartAsync(SkierState currentSkier, SkierState? nextSkier, List<Bib> bibsOnCourse)
    {
        // Apply variability offset (racer starts within the window around zero)
        // This simulates the racer starting slightly before or after the exact zero point
        var variabilityOffset = (_random.NextDouble() * 2 - 1) * _config.StartIntervalVariabilitySeconds;
        if (variabilityOffset > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(variabilityOffset / _config.SimulationSpeed), _cancellationTokenSource!.Token);
        }

        // Send start pulse and announce
        await SendStartPulseAndAnnounceAsync(currentSkier, nextSkier, bibsOnCourse);
    }

    private async Task WaitIntervalAsync()
    {
        if (_config.ShowCountdownTimer)
        {
            // GS/SG/DH: Countdown timer IS the interval wait
            var countdownSeconds = _config.InterStartIntervalSeconds;
            var tickInterval = TimeSpan.FromSeconds(1.0 / _config.SimulationSpeed);

            for (int seconds = countdownSeconds; seconds > 0; seconds--)
            {
                RaiseCountdownChanged(seconds);
                await Task.Delay(tickInterval, _cancellationTokenSource!.Token);
            }
            RaiseCountdownChanged(0);
        }
        else
        {
            // SL: Simple interval wait (no countdown display)
            await Task.Delay(_config.GetInterStartInterval(_random), _cancellationTokenSource!.Token);
        }
    }

    private async Task SendStartPulseAndAnnounceAsync(SkierState currentSkier, SkierState? nextSkier, List<Bib> bibsOnCourse)
    {
        // Send start pulse (F11)
        currentSkier.StartTime = DateTime.Now;
        currentSkier.StartTimeOfDay = DateTime.Now.TimeOfDay;
        currentSkier.Status = SkierStatus.OnCourse;
        bibsOnCourse.Add(currentSkier.Bib);
        // Off the UI thread: sending moves focus and waits for the keys to be delivered.
        var pulseSuccess = await _timingProvider.SendStartPulseAsync();
        _log.LogStartPulse(currentSkier.Bib);
        if (!pulseSuccess)
        {
            System.Diagnostics.Debug.WriteLine($"Warning: Failed to send start pulse for bib {currentSkier.Bib.DisplayValue} - focus acquisition failed");
        }
        RaiseStateChanged(nextSkier?.Bib, bibsOnCourse);
        RaiseStatusMessage($"Bib {currentSkier.Bib.DisplayValue} started");

        // Small variable delay before starter call (100-500ms)
        var callDelay = TimeSpan.FromMilliseconds(_random.Next(100, 500) / _config.SimulationSpeed);
        await Task.Delay(callDelay, _cancellationTokenSource!.Token);

        // Audible beep before start announcement
        Console.Beep(800, 100);

        // Starter call: "X on, Y in" (or "X on, last racer") - combined call with parrot events
        if (nextSkier != null)
        {
            RaiseStateChanged(nextSkier.Bib, bibsOnCourse);
            RaiseStatusMessage($"Starter: {currentSkier.Bib.DisplayValue} on, {nextSkier.Bib.DisplayValue} in");
            await _speechService.SpeakStarterCallAsync(currentSkier.Bib, nextSkier.Bib);
        }
        else
        {
            // Last racer - no parrot scoring for this case
            RaiseStatusMessage($"Starter: {currentSkier.Bib.DisplayValue} on, last racer");
            await _speechService.SpeakStarterOnAsync(currentSkier.Bib);
            await Task.Delay(TimeSpan.FromMilliseconds(500), _cancellationTokenSource.Token);
            await _speechService.SpeakAsync("last racer", VoiceProfile.Starter);
        }
    }

    private void RaiseCountdownChanged(int seconds)
    {
        CountdownChanged?.Invoke(this, seconds);
    }

    public void Pause()
    {
        lock (_pauseLock)
        {
            _isPaused = true;
            _pauseEvent.Reset();
        }
        RaiseStatusMessage("Simulation paused");
    }

    public void Resume()
    {
        lock (_pauseLock)
        {
            _isPaused = false;
            _pauseEvent.Set();
        }
        RaiseStatusMessage("Simulation resumed");
    }

    public void Stop()
    {
        _cancellationTokenSource?.Cancel();
        _pauseEvent.Set(); // Unblock if paused
        RaiseStatusMessage("Simulation stopped");
    }

    private async Task WaitIfPausedAsync()
    {
        await Task.Run(() => _pauseEvent.Wait(_cancellationTokenSource?.Token ?? CancellationToken.None));
    }

    private void RaiseStateChanged(Bib? bibInGate, List<Bib> bibsOnCourse, Bib? lastFinished = null)
    {
        StateChanged?.Invoke(this, new SimulationStateChangedEventArgs
        {
            Skiers = _skiers.ToList(),
            CurrentBibInGate = bibInGate?.DisplayValue,
            BibsOnCourse = bibsOnCourse.Select(b => b.DisplayValue).ToList(),
            LastFinishedBib = lastFinished?.DisplayValue ?? _skiers.LastOrDefault(s => s.Status == SkierStatus.Finished)?.Bib.DisplayValue,
            CompletedCount = _skiers.Count(s => (s.Status == SkierStatus.Finished || s.Status == SkierStatus.DNF || s.Status == SkierStatus.DNS) && !s.Bib.IsForerunner),
            TotalCount = _skiers.Count(s => !s.Bib.IsForerunner),
            AnnouncedDnfBibs = GetAnnouncedDnfBibsCopy()
        });
    }

    private void RaiseStatusMessage(string message)
    {
        StatusMessageChanged?.Invoke(this, message);
    }

    private List<string> GetAnnouncedDnfBibsCopy()
    {
        lock (_dnfLock)
        {
            return _announcedDnfBibs.Select(b => b.DisplayValue).ToList();
        }
    }

    #region IRaceSimulatorHooks Implementation

    /// <inheritdoc />
    public async Task MarkDnfAsync(Bib bib, string reason, CancellationToken ct)
    {
        _logger?.Debug("MarkDnfAsync called for Bib {Bib}, reason: {Reason}", bib.DisplayValue, reason);
        var skier = _skiers.FirstOrDefault(s => s.Bib.Value == bib.Value);
        if (skier != null)
        {
            skier.Status = SkierStatus.DNF;
            lock (_dnfLock)
            {
                _announcedDnfBibs.Add(bib);
                _logger?.Information("DNF recorded for Bib {Bib}, total DNFs: {Count}", bib.DisplayValue, _announcedDnfBibs.Count);
            }
            _log.LogSkierDnf(bib, reason);
            RaiseStatusMessage($"Bib {bib.DisplayValue} DNF: {reason}");
        }
        else
        {
            _logger?.Warning("MarkDnfAsync: Skier not found for Bib {Bib}", bib.DisplayValue);
        }
    }

    /// <inheritdoc />
    public async Task MarkDnsAsync(Bib bib, string reason, CancellationToken ct)
    {
        _logger?.Debug("MarkDnsAsync called for Bib {Bib}, reason: {Reason}", bib.DisplayValue, reason);
        var skier = _skiers.FirstOrDefault(s => s.Bib.Value == bib.Value);
        if (skier != null)
        {
            skier.Status = SkierStatus.DNS;
            _log.LogSkierDns(bib, reason);
            RaiseStatusMessage($"Bib {bib.DisplayValue} DNS: {reason}");
            _logger?.Information("DNS recorded for Bib {Bib}", bib.DisplayValue);
        }
        else
        {
            _logger?.Warning("MarkDnsAsync: Skier not found for Bib {Bib}", bib.DisplayValue);
        }
    }

    /// <inheritdoc />
    public async Task MarkReRunPendingAsync(Bib bib, string reason, CancellationToken ct)
    {
        _logger?.Debug("MarkReRunPendingAsync called for Bib {Bib}, reason: {Reason}", bib.DisplayValue, reason);
        var skier = _skiers.FirstOrDefault(s => s.Bib.Value == bib.Value);
        if (skier != null)
        {
            skier.Status = SkierStatus.DNF;  // Still DNF internally for race state
            _log.LogSkierDnf(bib, reason);
            RaiseStatusMessage($"Bib {bib.DisplayValue} re-run pending: {reason}");
            _logger?.Information("Re-run pending recorded for Bib {Bib}", bib.DisplayValue);
        }
        else
        {
            _logger?.Warning("MarkReRunPendingAsync: Skier not found for Bib {Bib}", bib.DisplayValue);
        }
    }

    /// <inheritdoc />
    public void RemoveFromCourse(Bib bib)
    {
        if (_currentBibsOnCourse != null)
        {
            lock (_currentBibsOnCourse)
            {
                _currentBibsOnCourse.Remove(bib);
            }
        }
    }

    /// <inheritdoc />
    public void SignalRacerCompleted()
    {
        _waitForFinishTcs?.TrySetResult(true);
    }

    #endregion

    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
        _pauseEvent.Dispose();
        GC.SuppressFinalize(this);
    }
}
