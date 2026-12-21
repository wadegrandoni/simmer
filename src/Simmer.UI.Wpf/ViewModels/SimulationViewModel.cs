using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using Simmer.Core.Audio;
using Simmer.Core.Data.Repositories;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Scenarios.FalseEvents;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Scenarios.StartPlans;
using IReRunRetryTracker = Simmer.Core.Scenarios.FinishPlans.IReRunRetryTracker;
using ReRunRetryTracker = Simmer.Core.Scenarios.FinishPlans.ReRunRetryTracker;
using Simmer.Core.Simulation;
using Simmer.Core.Speech;
using Simmer.Core.Timing;
using Simmer.UI.Wpf.Diagnostics;
using Simmer.UI.Wpf.Visualization;

namespace Simmer.UI.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public partial class SimulationViewModel : ViewModelBase, IDisposable
{
    private readonly IRaceSpeechService _speechService;
    private readonly ITimingProvider _timingProvider;
    private readonly NatFISParser _natFISParser;
    private readonly ScoringEngine _scoringEngine;
    private readonly SimulationState _sharedState;
    private readonly IParrotOrchestrator? _parrotOrchestrator;
    private readonly IEchoCancelService? _echoCancelService;
    private readonly IPttStateProvider? _pttStateProvider;
    private readonly ILogger _logger;

    private RaceSimulator? _simulator;
    private CancellationTokenSource? _cts;
    private RaceFileWatcher? _fileWatcher;
    private RealTimeScorer? _realTimeScorer;
    private ScenarioContext? _scenarioContext;
    private FalseEventOrchestrator? _falseEventOrchestrator;

    // Visualization components
    private RaceProjection? _raceProjection;
    private SimulationClock? _simulationClock;
    private RaceRenderLoop? _renderLoop;

    // Track last started/finished skiers for hand time requests
    private SkierState? _lastStartedSkier;
    private SkierState? _lastFinishedSkier;

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseButtonText))]
    private bool _isPaused;

    [ObservableProperty]
    private bool _canStart = true;

    public string PauseButtonText => IsPaused ? "Resume" : "Pause";

    [ObservableProperty]
    private string _currentBibInGate = "";

    [ObservableProperty]
    private string _bibsOnCourse = "None";

    [ObservableProperty]
    private string _lastFinishedBib = "";

    [ObservableProperty]
    private int _totalCompetitors;

    [ObservableProperty]
    private int _completedCompetitors;

    [ObservableProperty]
    private string _statusMessage = "Ready to start simulation.";

    [ObservableProperty]
    private string _elapsedTime = "00:00:00";

    [ObservableProperty]
    private string _raceName = "No race configured";

    [ObservableProperty]
    private string _raceInfo = "";

    // Real-time scoring properties
    [ObservableProperty]
    private bool _isRealTimeScoringEnabled;

    [ObservableProperty]
    private string _watchingFilePath = "";

    [ObservableProperty]
    private double _currentScore;

    [ObservableProperty]
    private string _currentGrade = "";

    [ObservableProperty]
    private int _correctFinishes;

    [ObservableProperty]
    private int _recordedFinishes;

    [ObservableProperty]
    private string _scoringStatus = "";

    // Countdown timer properties
    [ObservableProperty]
    private int _countdownSeconds;

    [ObservableProperty]
    private bool _showCountdown;

    // Visualization frame for course view binding
    [ObservableProperty]
    private RaceVizFrame? _currentVizFrame;

    /// <summary>
    /// System diagnostics view model for CPU/RAM/thread monitoring.
    /// </summary>
    public DiagnosticsViewModel Diagnostics { get; } = new();

    public ObservableCollection<DiscrepancyItem> LiveDiscrepancies { get; } = new();

    public ObservableCollection<string> AnnouncedDnfs { get; } = new();

    public string SimulationState => IsRunning ? (IsPaused ? "Paused" : "Running") : "Stopped";

    /// <summary>
    /// Feedback section for Starter role.
    /// </summary>
    public RoleFeedbackViewModel? StarterFeedback { get; private set; }

    /// <summary>
    /// Feedback section for Jury role.
    /// </summary>
    public RoleFeedbackViewModel? JuryFeedback { get; private set; }

    /// <summary>
    /// Feedback section for Finish Controller role.
    /// </summary>
    public RoleFeedbackViewModel? FinishControllerFeedback { get; private set; }

    /// <summary>
    /// Whether role feedback sections should be shown.
    /// </summary>
    public bool ShowRoleFeedback => _parrotOrchestrator != null;

    public SimulationViewModel(
        IRaceSpeechService speechService,
        ITimingProvider timingProvider,
        NatFISParser natFISParser,
        ScoringEngine scoringEngine,
        SimulationState sharedState,
        ISessionRepository sessionRepository,
        ILogger logger,
        IParrotOrchestrator? parrotOrchestrator = null,
        IAudioCaptureService? audioCaptureService = null,
        IEchoCancelService? echoCancelService = null,
        IPttStateProvider? pttStateProvider = null)
    {
        _speechService = speechService;
        _timingProvider = timingProvider;
        _natFISParser = natFISParser;
        _scoringEngine = scoringEngine;
        _sharedState = sharedState;
        _parrotOrchestrator = parrotOrchestrator;
        _echoCancelService = echoCancelService;
        _pttStateProvider = pttStateProvider;
        _logger = logger.ForContext<SimulationViewModel>();

        _logger.Information("SimulationViewModel initialized");

        // Initialize role feedback sections if orchestrator is available
        if (_parrotOrchestrator != null)
        {
            StarterFeedback = new RoleFeedbackViewModel(RoleType.Starter, "Starter", showPttIndicator: false);
            JuryFeedback = new RoleFeedbackViewModel(RoleType.Jury, "Jury Radio", showPttIndicator: true);
            FinishControllerFeedback = new RoleFeedbackViewModel(RoleType.FinishController, "Finish Controller", showPttIndicator: false);

            // Configure hand time buttons for Starter and Finish Controller (not Jury)
            StarterFeedback.ShowHandTimeButton = true;
            StarterFeedback.RequestHandTimeCommand = RequestStartHandTimeCommand;

            FinishControllerFeedback.ShowHandTimeButton = true;
            FinishControllerFeedback.RequestHandTimeCommand = RequestFinishHandTimeCommand;

            // Set the PTT key tooltip for Jury Radio
            var pttKey = _sharedState.JuryRadioPttKey ?? "Ctrl";
            JuryFeedback.PttKeyTooltip = $"Hold {pttKey} key to transmit";

            // Subscribe to orchestrator events
            _parrotOrchestrator.ScoreReady += OnScoreReady;
            _parrotOrchestrator.Error += OnOrchestratorError;
            _parrotOrchestrator.PttStateChanged += OnPttStateChanged;

            // Wire up speech service events to parrot orchestrator
            _speechService.PromptStarted += OnPromptStarted;
            _speechService.PromptEnded += OnPromptEnded;
        }
    }

    private static PttKeyCode GetPttKeyCode(string? keyName)
    {
        return keyName switch
        {
            "Alt" => PttKeyCode.LeftAlt,
            "Win" => PttKeyCode.LeftWin,
            _ => PttKeyCode.LeftControl // Default to Ctrl
        };
    }

    private void OnPromptStarted(object? sender, PromptLifecycleEventArgs e)
    {
        if (_parrotOrchestrator == null || !_parrotOrchestrator.IsEnabled)
            return;

        // Notify echo cancel service that TTS is starting
        _echoCancelService?.NotifyTtsStarted(e.TimestampTicks);

        // Create expected call for parrot
        var expectedCall = new ExpectedCall
        {
            Type = e.CallType,
            ExpectedPhrase = e.ExpectedPhrase,
            PrimaryBib = e.PrimaryBib,
            SecondaryBib = e.SecondaryBib,
            PromptId = e.PromptId
        };

        // Add "Said" entry to the appropriate role feedback VM
        var (feedbackVm, history) = GetFeedbackForCallType(e.CallType);
        if (feedbackVm != null)
        {
            var bibStr = e.SecondaryBib.HasValue
                ? $"{e.PrimaryBib}, {e.SecondaryBib}"
                : e.PrimaryBib.ToString();

            // Generate description based on call type
            var description = GenerateDescription(e.CallType, e.PrimaryBib, e.SecondaryBib, e.ExpectedPhrase);

            // Add Said entry to VM
            feedbackVm.AddSaidEntry(e.ExpectedPhrase, bibStr, description);

            // Also add to shared state history
            var entry = new RoleCallEntry
            {
                Timestamp = DateTime.Now,
                MessageType = MessageType.Said,
                Text = e.ExpectedPhrase,
                Bib = bibStr,
                Description = description
            };
            history?.AddEntry(entry);
        }

        // Duration not known at start - will be provided at end
        _parrotOrchestrator.OnPromptStarted(expectedCall, TimeSpan.Zero);
    }

    private void OnPromptEnded(object? sender, PromptLifecycleEventArgs e)
    {
        if (_parrotOrchestrator == null || !_parrotOrchestrator.IsEnabled)
            return;

        // Notify orchestrator that prompt ended, with the specific promptId
        _parrotOrchestrator.OnPromptEnded(e.TimestampTicks, e.PromptId);
    }

    /// <summary>
    /// Gets the appropriate feedback ViewModel and history for a call type.
    /// </summary>
    private (RoleFeedbackViewModel? ViewModel, RoleCallHistory? History) GetFeedbackForCallType(ParrotType callType)
    {
        return callType switch
        {
            ParrotType.StartCall => (StarterFeedback, _sharedState.StarterHistory),
            ParrotType.JuryRadio => (JuryFeedback, _sharedState.JuryHistory),
            ParrotType.FinishSight or ParrotType.FinishCross => (FinishControllerFeedback, _sharedState.FinishControllerHistory),
            ParrotType.FalseStartInquiry => (StarterFeedback, _sharedState.StarterHistory),
            ParrotType.FalseFinishInquiry => (FinishControllerFeedback, _sharedState.FinishControllerHistory),
            ParrotType.HandTimeStart => (StarterFeedback, _sharedState.StarterHistory),
            ParrotType.HandTimeFinish => (FinishControllerFeedback, _sharedState.FinishControllerHistory),
            _ => (null, null)
        };
    }

    /// <summary>
    /// Generates a plain language description of what happened for a call.
    /// </summary>
    private static string GenerateDescription(ParrotType callType, Bib primaryBib, Bib? secondaryBib, string expectedPhrase)
    {
        var primary = primaryBib.DisplayValue;
        var secondary = secondaryBib?.DisplayValue;

        return callType switch
        {
            ParrotType.StartCall => secondary != null
                ? $"Bib {primary} started, {secondary} in gate"
                : $"Bib {primary} started",
            ParrotType.FinishSight => $"{primary} in sight",
            ParrotType.FinishCross => $"{primary} finished",
            ParrotType.JuryRadio => expectedPhrase.Contains("DNF", StringComparison.OrdinalIgnoreCase)
                ? $"{primary} DNF'd"
                : $"Jury: {expectedPhrase}",
            ParrotType.FalseStartInquiry => "False start pulse - ask starter",
            ParrotType.FalseFinishInquiry => "False finish pulse - ask finish",
            ParrotType.HandTimeStart => $"Hand time request - start {primary}",
            ParrotType.HandTimeFinish => $"Hand time request - finish {primary}",
            _ => expectedPhrase
        };
    }

    private void OnScoreReady(object? sender, ParrotScoreEventArgs e)
    {
        var score = e.Score;

        // Get the appropriate feedback VM and history for this score
        var (feedbackVm, history) = GetFeedbackForCallType(score.CallType);
        if (feedbackVm == null)
            return;

        var bibStr = score.ExpectedCall.PrimaryBib.ToString();

        // Generate description based on call type
        var description = GenerateDescription(
            score.CallType,
            score.ExpectedCall.PrimaryBib,
            score.ExpectedCall.SecondaryBib,
            score.ExpectedCall.ExpectedPhrase);

        if (score.Skipped)
        {
            // Add "Skipped" entry for overlapping comms
            feedbackVm.AddSkippedEntry(bibStr);

            var entry = new RoleCallEntry
            {
                Timestamp = DateTime.Now,
                MessageType = MessageType.Skipped,
                Text = "Overlapping comms",
                Bib = bibStr,
                Description = description
            };
            history?.AddEntry(entry);
        }
        else
        {
            // Add "Heard" entry with the transcription result
            feedbackVm.AddHeardEntry(
                score.TranscribedText ?? "(no audio)",
                score.Passed,
                score.Passed ? null : score.Reason,
                bibStr,
                description);

            var entry = new RoleCallEntry
            {
                Timestamp = DateTime.Now,
                MessageType = MessageType.Heard,
                Text = score.TranscribedText ?? "(no audio)",
                Passed = score.Passed,
                Reason = score.Passed ? null : score.Reason,
                Bib = bibStr,
                Description = description
            };
            history?.AddEntry(entry);
        }
    }

    private void OnOrchestratorError(object? sender, ParrotErrorEventArgs e)
    {
        // Show error on all role feedback sections
        App.SafeInvoke(() =>
        {
            StarterFeedback?.SetError(e.Message);
            JuryFeedback?.SetError(e.Message);
            FinishControllerFeedback?.SetError(e.Message);
        });
    }

    private void OnPttStateChanged(object? sender, PttStateChangedEventArgs e)
    {
        // Only jury role has PTT indicator
        JuryFeedback?.SetPttHeld(e.IsPressed);
    }

    public void LoadConfiguration()
    {
        // Never reset a run in progress: this used to re-enable Start, so a second simulation could be
        // started on top of the first and both sent pulses.
        if (IsRunning)
            return;

        if (_sharedState.Configuration != null)
        {
            var config = _sharedState.Configuration;
            RaceName = config.RaceName;
            TotalCompetitors = config.CompetitorCount;
            RaceInfo = $"{config.RaceType} - {config.Gender}";
            var timerWarning = Simmer.Core.Interop.SplitSecondSettings.CurrentWarning();
            StatusMessage = timerWarning == null
                ? "Configuration loaded. Press Start to begin simulation."
                : $"Configuration loaded. WARNING: {timerWarning}";
            if (timerWarning != null) _logger.Warning("Split Second is not in practice mode: {Warning}", timerWarning);
            CanStart = true;

            // Check for real-time scoring
            IsRealTimeScoringEnabled = !string.IsNullOrEmpty(_sharedState.SplitSecondFilePath);
            if (IsRealTimeScoringEnabled)
            {
                WatchingFilePath = System.IO.Path.GetFileName(_sharedState.SplitSecondFilePath!);
                ScoringStatus = "Ready to monitor";
            }
            else
            {
                WatchingFilePath = "";
                ScoringStatus = "Scoring available after race";
            }

            // Reset scoring display
            CurrentScore = 0;
            CurrentGrade = "";
            CorrectFinishes = 0;
            RecordedFinishes = 0;
            LiveDiscrepancies.Clear();
        }
        else
        {
            StatusMessage = "No configuration available. Please configure the race in Setup first.";
            CanStart = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartSimulationAsync()
    {
        _logger.Information("StartSimulationAsync called");

        if (_sharedState.Configuration == null)
        {
            _logger.Warning("No configuration available");
            StatusMessage = "No configuration available. Please configure the race in Setup.";
            return;
        }

        _logger.Information("Starting simulation: {RaceName}, {CompetitorCount} competitors, {Speed}x speed, DNF%={DnfPct}, DNS%={DnsPct}",
            _sharedState.Configuration.RaceName,
            _sharedState.Configuration.CompetitorCount,
            _sharedState.Configuration.SimulationSpeed,
            _sharedState.Configuration.DnfPercentage,
            _sharedState.Configuration.DnsPercentage);

        IsRunning = true;
        IsPaused = false;
        CanStart = false;
        CompletedCompetitors = 0;
        LastFinishedBib = "";
        CurrentBibInGate = "";
        BibsOnCourse = "None";
        LiveDiscrepancies.Clear();
        AnnouncedDnfs.Clear();

        // Start system diagnostics monitoring
        Diagnostics.Start();

        // Clear role feedback histories
        _sharedState.ClearHistories();
        StarterFeedback?.ClearHistoryCommand.Execute(null);
        JuryFeedback?.ClearHistoryCommand.Execute(null);
        FinishControllerFeedback?.ClearHistoryCommand.Execute(null);

        // Configure voices from shared state
        _speechService.SetStarterVoice(_sharedState.StarterVoiceName);
        _speechService.SetFinishControllerVoice(_sharedState.FinishControllerVoiceName);
        _speechService.SetJuryVoice(_sharedState.JuryVoiceName);

        _simulator = new RaceSimulator(_speechService, _timingProvider, _sharedState.Configuration, _logger);
        if (_sharedState.CurrentRace != null)
        {
            _simulator.InitializeFromRace(_sharedState.CurrentRace);
        }
        else
        {
            _simulator.InitializeWithBibCount(_sharedState.Configuration.CompetitorCount);
        }

        _speechService.PrepareRace(_simulator.Skiers.Select(s => s.Bib).ToList());

        _simulator.StateChanged += OnSimulatorStateChanged;
        _simulator.StatusMessageChanged += OnSimulatorStatusChanged;
        _simulator.CountdownChanged += OnCountdownChanged;

        // Initialize visualization components
        InitializeVisualization();

        // Show countdown for GS/SG/DH (not SL)
        ShowCountdown = _sharedState.Configuration.ShowCountdownTimer;
        CountdownSeconds = _sharedState.Configuration.InterStartIntervalSeconds;

        _cts = new CancellationTokenSource();

        // Apply the selected PTT key setting
        if (_pttStateProvider != null)
        {
            var pttKey = GetPttKeyCode(_sharedState.JuryRadioPttKey);
            _pttStateProvider.SetPttKey(pttKey);
            _logger.Information("PTT key set to {PttKey}", pttKey);
        }

        // Initialize parrot mode if available
        if (_parrotOrchestrator != null)
        {
            try
            {
                StatusMessage = "Initializing speech recognition...";
                await _parrotOrchestrator.InitializeAsync(_cts.Token);

                // Set up scenario finish plan provider for DNF and DSQ scenarios
                var promptPlayer = new PromptPlayer(_speechService, _parrotOrchestrator);
                var scenarioConfig = new ScenarioConfiguration
                {
                    DnfPercentage = _sharedState.Configuration?.DnfPercentage ?? 0,
                    DsqPercentage = _sharedState.Configuration?.JuryDsqPercentage ?? 0,
                    ReRunCount = _sharedState.Configuration?.ReRunCount ?? 0
                };

                _scenarioContext = new ScenarioContext
                {
                    Parrot = _parrotOrchestrator,
                    Prompts = promptPlayer,
                    Log = _simulator.Log,
                    SimulatorHooks = _simulator,
                    CancellationToken = _cts.Token,
                    TargetBib = new Bib("0") // Not used for percentage-based DNF/DSQ
                };

                // Get list of all racer bibs from start list
                var allRacers = _sharedState.CurrentRace?.Competitors
                    .Select(c => new Bib(c.Bib))
                    .ToList() ?? [];

                // Create re-run tracker if feature is enabled
                IReRunRetryTracker? reRunTracker = null;
                Action<Bib>? markAsProvisionalReRun = null;
                if (scenarioConfig.ReRunCount > 0)
                {
                    var racerCount = allRacers.Count(b => !b.IsForerunner);
                    reRunTracker = new ReRunRetryTracker(racerCount);
                    _simulator.SetReRunRetryTracker(reRunTracker);
                }

                // Set up scenario start plan provider for DNS and re-run scenarios
                var startScenarioConfig = new StartScenarioConfiguration
                {
                    DnsPercentage = _sharedState.Configuration?.DnsPercentage ?? 0,
                    ResendDnsLater = _sharedState.Configuration?.ResendDnsLater ?? false
                };

                // Create DNS retry tracker if feature is enabled
                IDnsRetryTracker? dnsRetryTracker = null;
                if (startScenarioConfig.ResendDnsLater && startScenarioConfig.DnsPercentage > 0)
                {
                    var racerCount = allRacers.Count(b => !b.IsForerunner);
                    dnsRetryTracker = new DnsRetryTracker(racerCount);
                    _simulator.SetDnsRetryTracker(dnsRetryTracker);
                }

                var startPlanProvider = new ScenarioStartPlanProvider(
                    _scenarioContext,
                    startScenarioConfig,
                    allRacers,
                    dnsRetryTracker);

                _simulator.SetStartPlanProvider(startPlanProvider);

                // Set markAsProvisionalReRun action to wire finish plan to start plan
                if (reRunTracker != null)
                {
                    markAsProvisionalReRun = startPlanProvider.MarkAsProvisionalReRun;
                }

                var finishPlanContext = _simulator.CreateFinishPlanContext();
                var scenarioProvider = new ScenarioFinishPlanProvider(
                    _scenarioContext,
                    finishPlanContext,
                    scenarioConfig,
                    allRacers,
                    reRunTracker,
                    markAsProvisionalReRun);

                _simulator.SetFinishPlanProvider(scenarioProvider);

                // Initialize false event orchestrator if configured
                if (_sharedState.Configuration?.FalseStartFinishCount > 0)
                {
                    _falseEventOrchestrator = new FalseEventOrchestrator(
                        _timingProvider,
                        promptPlayer,
                        _parrotOrchestrator,
                        _simulator.Log,
                        _sharedState.Configuration,
                        _cts.Token);

                    _simulator.StateChanged += (s, e) => _falseEventOrchestrator?.OnStateChanged(e);
                    _ = _falseEventOrchestrator.StartAsync(); // Run concurrently with simulation
                }
            }
            catch (FileNotFoundException ex)
            {
                // Speech recognition model not found - parrot mode won't work but continue
                StatusMessage = $"Parrot mode unavailable: {ex.Message}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Parrot initialization error: {ex.Message}";
            }
        }

        // Start real-time scoring if enabled
        StartRealTimeScoring();

        try
        {
            StatusMessage = "Simulation starting...";
            await _simulator.RunAsync(_cts.Token);
            StatusMessage = "Simulation completed successfully!";
            _sharedState.SimulationLog = _simulator.Log;
            _sharedState.IsSimulationComplete = true;

            // Transfer DSQ info from scenario context to shared state for referee report
            if (_scenarioContext != null)
            {
                foreach (var dsqInfo in _scenarioContext.DsqInfos)
                {
                    _sharedState.AddDsqRacer(dsqInfo);
                }
            }

            // Perform final scoring
            await PerformFinalScoringAsync();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Simulation was stopped.";
            _sharedState.SimulationLog = _simulator.Log;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            StopVisualization();
            StopRealTimeScoring();
            Diagnostics.Stop();
            _falseEventOrchestrator?.Dispose();
            _falseEventOrchestrator = null;
            IsRunning = false;
            CanStart = true;
            ShowCountdown = false;
            _simulator.StateChanged -= OnSimulatorStateChanged;
            _simulator.StatusMessageChanged -= OnSimulatorStatusChanged;
            _simulator.CountdownChanged -= OnCountdownChanged;
        }
    }

    private void StartRealTimeScoring()
    {
        if (!IsRealTimeScoringEnabled || string.IsNullOrEmpty(_sharedState.SplitSecondFilePath))
            return;

        try
        {
            _realTimeScorer = new RealTimeScorer(
                _natFISParser,
                _scoringEngine,
                _simulator!.Log,
                _sharedState.Configuration?.SkipForerunners ?? false);
            _realTimeScorer.ScoreUpdated += OnScoreUpdated;

            // Create pending finish checker: returns true when there are expected finishes not yet recorded
            var simulatorLog = _simulator!.Log;
            Func<bool> hasPendingFinishes = () =>
                simulatorLog.GetExpectedFinishOrder().Count() > RecordedFinishes;

            _fileWatcher = new RaceFileWatcher(
                _sharedState.SplitSecondFilePath,
                _timingProvider,
                hasPendingFinishes);
            _fileWatcher.FileChanged += OnFileChanged;
            _fileWatcher.Error += OnFileWatcherError;
            _fileWatcher.Start();

            ScoringStatus = "Monitoring file...";

            // Trigger initial read
            _fileWatcher.TriggerRead();
        }
        catch (Exception ex)
        {
            ScoringStatus = $"Error starting monitor: {ex.Message}";
        }
    }

    private void StopRealTimeScoring()
    {
        if (_fileWatcher != null)
        {
            _fileWatcher.FileChanged -= OnFileChanged;
            _fileWatcher.Error -= OnFileWatcherError;
            _fileWatcher.Stop();
            _fileWatcher.Dispose();
            _fileWatcher = null;
        }

        if (_realTimeScorer != null)
        {
            _realTimeScorer.ScoreUpdated -= OnScoreUpdated;
            _realTimeScorer = null;
        }
    }

    private void OnFileChanged(object? sender, RaceFileChangedEventArgs e)
    {
        if (_realTimeScorer == null) return;

        try
        {
            _realTimeScorer.UpdateFromContent(e.Content, e.FileLastWriteTime);
        }
        catch (Exception ex)
        {
            App.SafeInvoke(() =>
            {
                ScoringStatus = $"Parse error: {ex.Message}";
            });
        }
    }

    private void OnFileWatcherError(object? sender, string error)
    {
        App.SafeInvoke(() =>
        {
            ScoringStatus = error;
        });
    }

    private void OnScoreUpdated(object? sender, RealTimeScoringEventArgs e)
    {
        App.SafeInvoke(() =>
        {
            CurrentScore = e.Result.Score;
            CurrentGrade = e.Result.Grade;
            CorrectFinishes = e.Result.CorrectBibs;
            RecordedFinishes = e.TotalRecordedFinishes;
            ScoringStatus = $"Updated at {e.Timestamp:HH:mm:ss}";

            // Update discrepancies
            LiveDiscrepancies.Clear();
            foreach (var disc in e.Result.Discrepancies)
            {
                LiveDiscrepancies.Add(new DiscrepancyItem
                {
                    Bib = disc.Bib,
                    Issue = disc.Issue,
                    Details = FormatDiscrepancyDetails(disc)
                });
            }

            // Store the latest result
            _sharedState.FinalEvaluationResult = e.Result;
        });
    }

    private async Task PerformFinalScoringAsync()
    {
        // Live results can be up to one polling interval old, so always score once more at the end.
        _fileWatcher?.Stop();

        if (!string.IsNullOrEmpty(_sharedState.SplitSecondFilePath) &&
            System.IO.File.Exists(_sharedState.SplitSecondFilePath))
        {
            try
            {
                ScoringStatus = "Calculating final score...";
                var scorer = _realTimeScorer ?? new RealTimeScorer(
                    _natFISParser,
                    _scoringEngine,
                    _simulator!.Log,
                    _sharedState.Configuration?.SkipForerunners ?? false);
                var result = await scorer.ScoreFinalAsync(_sharedState.SplitSecondFilePath, _timingProvider);
                _sharedState.FinalEvaluationResult = result;

                CurrentScore = result.Score;
                CurrentGrade = result.Grade;
                CorrectFinishes = result.CorrectBibs;
                ScoringStatus = "Final score calculated";
            }
            catch (Exception ex)
            {
                ScoringStatus = $"Could not calculate final score: {ex.Message}";
            }
        }
    }

    private static string FormatDiscrepancyDetails(BibDiscrepancy disc)
    {
        if (disc.ExpectedPosition.HasValue && disc.ActualPosition.HasValue)
            return $"Expected #{disc.ExpectedPosition}, got #{disc.ActualPosition}";
        if (disc.ExpectedPosition.HasValue)
            return $"Expected #{disc.ExpectedPosition}";
        if (disc.ActualPosition.HasValue)
            return $"Position #{disc.ActualPosition}";
        return "";
    }

    private void OnSimulatorStateChanged(object? sender, SimulationStateChangedEventArgs e)
    {
        _logger.Debug("StateChanged: InGate={InGate}, OnCourse={OnCourse}, Completed={Completed}/{Total}, DNFs={DnfCount}",
            e.CurrentBibInGate, e.BibsOnCourse.Count, e.CompletedCount, e.TotalCount, e.AnnouncedDnfBibs.Count);

        // Update visualization projection
        if (_raceProjection != null && _simulationClock != null)
        {
            _raceProjection.OnStateChanged(e, _simulationClock.SimElapsed);
        }

        // Track last started/finished skiers for hand time requests
        var lastStarted = e.Skiers
            .Where(s => s.Status == SkierStatus.OnCourse || s.Status == SkierStatus.Finished)
            .Where(s => s.StartTimeOfDay.HasValue)
            .OrderByDescending(s => s.StartTime)
            .FirstOrDefault();

        var lastFinished = e.Skiers
            .Where(s => s.Status == SkierStatus.Finished)
            .Where(s => s.FinishTimeOfDay.HasValue)
            .OrderByDescending(s => s.FinishTime)
            .FirstOrDefault();

        _lastStartedSkier = lastStarted;
        _lastFinishedSkier = lastFinished;

        App.SafeInvoke(() =>
        {
            try
            {
                CurrentBibInGate = e.CurrentBibInGate ?? "";
                BibsOnCourse = e.BibsOnCourse.Count > 0
                    ? string.Join(", ", e.BibsOnCourse.AsEnumerable().Reverse())
                    : "None";
                LastFinishedBib = e.LastFinishedBib ?? "";
                CompletedCompetitors = e.CompletedCount;
                TotalCompetitors = e.TotalCount;

                // Update announced DNFs (most recent first)
                AnnouncedDnfs.Clear();
                foreach (var bib in e.AnnouncedDnfBibs.AsEnumerable().Reverse())
                {
                    AnnouncedDnfs.Add(bib);
                }

                // Update hand time button enabled state
                if (StarterFeedback != null)
                {
                    StarterFeedback.CanRequestHandTime = _lastStartedSkier != null;
                }
                if (FinishControllerFeedback != null)
                {
                    FinishControllerFeedback.CanRequestHandTime = _lastFinishedSkier != null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating UI state");
            }
        });
    }

    private void OnSimulatorStatusChanged(object? sender, string message)
    {
        App.SafeInvoke(() => StatusMessage = message);
    }

    private void OnCountdownChanged(object? sender, int seconds)
    {
        _raceProjection?.OnCountdownChanged(seconds);
        App.SafeInvoke(() => CountdownSeconds = seconds);
    }

    private void InitializeVisualization()
    {
        // Create projection
        _raceProjection = new RaceProjection();

        // Configure expected run time and discipline from configuration
        if (_sharedState.Configuration != null)
        {
            _raceProjection.SetExpectedRunTime(_sharedState.Configuration.GetRunTime());
            _raceProjection.SetDiscipline(_sharedState.Configuration.RaceType);
        }

        // Create and start simulation clock
        _simulationClock = new SimulationClock();
        _simulationClock.Start(_sharedState.Configuration?.SimulationSpeed ?? 1.0);

        // Create and start render loop (60 fps)
        _renderLoop = new RaceRenderLoop(OnRenderTick, 60);
        _renderLoop.Start();
    }

    private void StopVisualization()
    {
        // Stop render loop
        _renderLoop?.Stop();
        _renderLoop?.Dispose();
        _renderLoop = null;

        // Stop clock
        _simulationClock?.Stop();
        _simulationClock = null;

        // Clear projection
        _raceProjection?.OnRaceCompleted();
        _raceProjection = null;
    }

    private void OnRenderTick()
    {
        if (_raceProjection == null || _simulationClock == null)
            return;

        // Build frame from projection
        var frame = _raceProjection.BuildFrame(_simulationClock.SimElapsed);

        // Update the bound property (will trigger UI update)
        CurrentVizFrame = frame;
    }

    [RelayCommand]
    private void PauseSimulation()
    {
        if (!IsRunning || _simulator == null) return;

        if (IsPaused)
        {
            _simulator.Resume();
            _simulationClock?.Resume();
            _raceProjection?.OnPauseChanged(false);
            IsPaused = false;
            StatusMessage = "Simulation resumed.";
        }
        else
        {
            _simulator.Pause();
            _simulationClock?.Pause();
            _raceProjection?.OnPauseChanged(true);
            IsPaused = true;
            StatusMessage = "Simulation paused.";
        }
    }

    [RelayCommand]
    private void StopSimulation()
    {
        if (!IsRunning) return;

        _simulator?.Stop();
        _cts?.Cancel();
        _speechService.Stop(); // cut off any announcement still playing
        IsPaused = false;
        StatusMessage = "Stopping simulation...";
        // IsRunning and CanStart are reset by StartSimulationAsync once the run has actually unwound,
        // so Start cannot be pressed while the old run is still sending its last pulses.
    }

    [RelayCommand]
    private async Task RequestStartHandTimeAsync()
    {
        if (_lastStartedSkier == null || !_lastStartedSkier.StartTimeOfDay.HasValue)
        {
            StatusMessage = "No racer has started yet.";
            return;
        }

        if (_parrotOrchestrator == null || !_parrotOrchestrator.IsEnabled)
        {
            StatusMessage = "Parrot mode not enabled.";
            return;
        }

        var skier = _lastStartedSkier;
        var tod = skier.StartTimeOfDay!.Value;
        var minutes = (int)tod.TotalMinutes % 60;
        var seconds = tod.Seconds;
        var hundredths = tod.Milliseconds / 10;

        // Format: "Hand time for last bib X, minutes: MM, seconds: SS, hundredths: HH"
        var announcement = $"Hand time for last bib {skier.Bib.AnnouncementValue}, minutes: {minutes}, seconds: {seconds}, hundredths: {hundredths}";

        await _speechService.SpeakWithParrotAsync(
            announcement,
            VoiceProfile.Starter,
            ParrotType.HandTimeStart,
            skier.Bib,
            announcement);
    }

    [RelayCommand]
    private async Task RequestFinishHandTimeAsync()
    {
        if (_lastFinishedSkier == null || !_lastFinishedSkier.FinishTimeOfDay.HasValue)
        {
            StatusMessage = "No racer has finished yet.";
            return;
        }

        if (_parrotOrchestrator == null || !_parrotOrchestrator.IsEnabled)
        {
            StatusMessage = "Parrot mode not enabled.";
            return;
        }

        var skier = _lastFinishedSkier;
        var tod = skier.FinishTimeOfDay!.Value;
        var minutes = (int)tod.TotalMinutes % 60;
        var seconds = tod.Seconds;
        var hundredths = tod.Milliseconds / 10;

        // Format: "Hand time for last bib X, minutes: MM, seconds: SS, hundredths: HH"
        var announcement = $"Hand time for last bib {skier.Bib.AnnouncementValue}, minutes: {minutes}, seconds: {seconds}, hundredths: {hundredths}";

        await _speechService.SpeakWithParrotAsync(
            announcement,
            VoiceProfile.FinishController,
            ParrotType.HandTimeFinish,
            skier.Bib,
            announcement);
    }

    public void Dispose()
    {
        // Unsubscribe from speech service events
        _speechService.PromptStarted -= OnPromptStarted;
        _speechService.PromptEnded -= OnPromptEnded;

        // Unsubscribe from orchestrator events
        if (_parrotOrchestrator != null)
        {
            _parrotOrchestrator.ScoreReady -= OnScoreReady;
            _parrotOrchestrator.Error -= OnOrchestratorError;
            _parrotOrchestrator.PttStateChanged -= OnPttStateChanged;
        }

        _cts?.Dispose();
        _simulator?.Dispose();
        Diagnostics.Dispose();
        GC.SuppressFinalize(this);
    }
}
