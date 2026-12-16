namespace Simmer.Core.Simulation;

public enum SimulationEventType
{
    RaceStarted,
    SkierInGate,
    StarterGoCommand,
    StartPulse,
    SightCall,
    FinishCall,
    FinishPulse,
    SkierFinished,
    SkierDNF,
    SkierDNS,
    SkierReRun,
    ScenarioTriggered,
    ScenarioStepCompleted,
    WaitingForCourseClear,
    RaceCompleted,
    FalseStartPulse,
    FalseFinishPulse
}

public class SimulationLogEntry
{
    public DateTime Timestamp { get; set; }
    public SimulationEventType EventType { get; set; }
    public string? Bib { get; set; }
    public string? Message { get; set; }
}

/// <summary>
/// Expected race status for NatFIS verification.
/// </summary>
public enum ExpectedRaceStatus
{
    /// <summary>
    /// Racer finished normally.
    /// </summary>
    Finished,

    /// <summary>
    /// Racer did not finish (DNF).
    /// </summary>
    Dnf,

    /// <summary>
    /// Racer did not start (DNS).
    /// </summary>
    Dns,

    /// <summary>
    /// Racer was disqualified (DSQ).
    /// </summary>
    Dsq,

    /// <summary>
    /// Racer was granted a re-run (will finish after provisional re-run start).
    /// </summary>
    ReRun
}

public class SimulationLog
{
    private readonly List<SimulationLogEntry> _entries = new();
    private readonly Dictionary<string, ExpectedRaceStatus> _expectedStatuses = new();

    public IReadOnlyList<SimulationLogEntry> Entries => _entries;

    public void Log(SimulationEventType eventType, string? bib = null, string? message = null)
    {
        _entries.Add(new SimulationLogEntry
        {
            Timestamp = DateTime.Now,
            EventType = eventType,
            Bib = bib,
            Message = message
        });
    }

    public void LogRaceStarted() => Log(SimulationEventType.RaceStarted, message: "Race started");

    public void LogSkierInGate(Bib bib) => Log(SimulationEventType.SkierInGate, bib.Value, $"Bib {bib} in gate");

    public void LogStarterGoCommand(Bib bib) => Log(SimulationEventType.StarterGoCommand, bib.Value, $"GO command for bib {bib}");

    public void LogStartPulse(Bib bib) => Log(SimulationEventType.StartPulse, bib.Value, $"Start pulse sent for bib {bib}");

    public void LogSightCall(Bib bib) => Log(SimulationEventType.SightCall, bib.Value, $"Sight call for bib {bib}");

    public void LogFinishCall(Bib bib) => Log(SimulationEventType.FinishCall, bib.Value, $"Finish call for bib {bib}");

    public void LogFinishPulse(Bib bib) => Log(SimulationEventType.FinishPulse, bib.Value, $"Finish pulse sent for bib {bib}");

    public void LogSkierFinished(Bib bib, TimeSpan elapsed) =>
        Log(SimulationEventType.SkierFinished, bib.Value, $"Bib {bib} finished in {elapsed:mm\\:ss\\.ff}");

    public void LogSkierDnf(Bib bib, string reason) =>
        Log(SimulationEventType.SkierDNF, bib.Value, $"Bib {bib} DNF: {reason}");

    public void LogSkierDns(Bib bib, string reason) =>
        Log(SimulationEventType.SkierDNS, bib.Value, $"Bib {bib} DNS: {reason}");

    public void LogSkierReRun(Bib bib, string reason) =>
        Log(SimulationEventType.SkierReRun, bib.Value, $"Bib {bib} Re-Run: {reason}");

    public void LogScenarioTriggered(Bib bib, string scenarioName) =>
        Log(SimulationEventType.ScenarioTriggered, bib.Value, $"Scenario triggered for bib {bib}: {scenarioName}");

    public void LogScenarioStepCompleted(Bib bib, string stepDescription) =>
        Log(SimulationEventType.ScenarioStepCompleted, bib.Value, $"Scenario step completed for bib {bib}: {stepDescription}");

    public void LogWaitingForCourseClear(Bib nextBib) =>
        Log(SimulationEventType.WaitingForCourseClear, nextBib.Value, $"Waiting for course clear before bib {nextBib}");

    public void LogRaceCompleted() => Log(SimulationEventType.RaceCompleted, message: "Race completed");

    public void LogFalseStartPulse(string reason) =>
        Log(SimulationEventType.FalseStartPulse, message: $"False start pulse: {reason}");

    public void LogFalseFinishPulse(string reason) =>
        Log(SimulationEventType.FalseFinishPulse, message: $"False finish pulse: {reason}");

    public IEnumerable<SimulationLogEntry> GetEntriesForBib(string bib)
    {
        return _entries.Where(e => e.Bib == bib);
    }

    public int GetExpectedFinishCount()
    {
        return _entries.Count(e => e.EventType == SimulationEventType.FinishPulse);
    }

    public IEnumerable<string> GetExpectedFinishOrder()
    {
        return _entries
            .Where(e => e.EventType == SimulationEventType.FinishPulse && e.Bib != null)
            .Select(e => e.Bib!);
    }

    public IEnumerable<string> GetExpectedFinishOrderBefore(DateTime cutoff)
    {
        return _entries
            .Where(e => e.EventType == SimulationEventType.FinishPulse && e.Bib != null && e.Timestamp <= cutoff)
            .Select(e => e.Bib!);
    }

    /// <summary>
    /// Records the expected status for a bib for NatFIS verification.
    /// </summary>
    /// <param name="bib">The bib number.</param>
    /// <param name="status">The expected status.</param>
    public void LogExpectedStatus(Bib bib, ExpectedRaceStatus status)
    {
        _expectedStatuses[bib.Value] = status;
        Log(SimulationEventType.ScenarioStepCompleted, bib.Value, $"Expected status for bib {bib}: {status}");
    }

    /// <summary>
    /// Gets the expected status for a bib.
    /// </summary>
    /// <param name="bib">The bib number.</param>
    /// <returns>The expected status, or null if not set.</returns>
    public ExpectedRaceStatus? GetExpectedStatus(string bib)
    {
        return _expectedStatuses.TryGetValue(bib, out var status) ? status : null;
    }

    /// <summary>
    /// Gets all expected statuses that have been recorded.
    /// </summary>
    public IReadOnlyDictionary<string, ExpectedRaceStatus> GetExpectedStatuses()
    {
        return _expectedStatuses;
    }

    /// <summary>
    /// Clears all entries and expected statuses.
    /// </summary>
    public void Clear()
    {
        _entries.Clear();
        _expectedStatuses.Clear();
    }
}
