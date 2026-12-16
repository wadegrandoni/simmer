using System.Collections.Generic;
using Simmer.Core.Evaluation;
using Simmer.Core.NatFIS.Models;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios.FinishPlans;
using Simmer.Core.Simulation;

namespace Simmer.UI.Wpf.ViewModels;

/// <summary>
/// Shared state between views for the current simulation session.
/// </summary>
public class SimulationState
{
    private readonly List<DsqInfo> _dsqRacers = new();

    public RaceConfiguration? Configuration { get; set; }
    public string? GeneratedNatFISPath { get; set; }
    public SimulationLog? SimulationLog { get; set; }
    public bool IsSimulationComplete { get; set; }

    /// <summary>
    /// List of racers DSQ'd by the Jury during the simulation.
    /// Used to generate the Referee Report.
    /// </summary>
    public IReadOnlyList<DsqInfo> DsqRacers => _dsqRacers;

    /// <summary>
    /// Adds a DSQ'd racer to the list.
    /// </summary>
    public void AddDsqRacer(DsqInfo dsqInfo)
    {
        _dsqRacers.Add(dsqInfo);
    }

    /// <summary>
    /// Clears the DSQ racer list.
    /// </summary>
    public void ClearDsqRacers()
    {
        _dsqRacers.Clear();
    }

    /// <summary>
    /// Call history for Starter role (TTS announcements + transcriptions).
    /// </summary>
    public RoleCallHistory StarterHistory { get; } = new(RoleType.Starter);

    /// <summary>
    /// Call history for Jury role (PTT radio communications).
    /// </summary>
    public RoleCallHistory JuryHistory { get; } = new(RoleType.Jury);

    /// <summary>
    /// Call history for Finish Controller role (TTS announcements + transcriptions).
    /// </summary>
    public RoleCallHistory FinishControllerHistory { get; } = new(RoleType.FinishController);

    /// <summary>
    /// Selected voice for starter communications.
    /// </summary>
    public string? StarterVoiceName { get; set; }

    /// <summary>
    /// Selected voice for finish controller communications.
    /// </summary>
    public string? FinishControllerVoiceName { get; set; }

    /// <summary>
    /// Selected voice for jury communications.
    /// </summary>
    public string? JuryVoiceName { get; set; }

    /// <summary>
    /// Directory where Split Second saves race files.
    /// </summary>
    public string? SplitSecondDirectory { get; set; }

    /// <summary>
    /// Selected key for Jury Radio Push to Talk (Ctrl, Alt, or Win).
    /// </summary>
    public string? JuryRadioPttKey { get; set; }

    /// <summary>
    /// Path to the Split Second race file for real-time monitoring.
    /// Auto-detected from SplitSecondDirectory as the most recently modified file.
    /// </summary>
    public string? SplitSecondFilePath { get; set; }

    /// <summary>
    /// Final evaluation result from the simulation (auto-populated).
    /// </summary>
    public EvaluationResult? FinalEvaluationResult { get; set; }

    /// <summary>
    /// The current race with competitors and forerunners.
    /// </summary>
    public Race? CurrentRace { get; set; }

    /// <summary>
    /// Clears all role call histories and DSQ list.
    /// </summary>
    public void ClearHistories()
    {
        StarterHistory.Clear();
        JuryHistory.Clear();
        FinishControllerHistory.Clear();
        ClearDsqRacers();
    }
}
