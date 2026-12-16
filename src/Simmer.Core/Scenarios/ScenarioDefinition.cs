namespace Simmer.Core.Scenarios;

/// <summary>
/// Persona types for scenario prompts.
/// </summary>
public enum Persona
{
    Starter,
    Finish,
    Jury
}

/// <summary>
/// Operator communication channels.
/// </summary>
public enum OperatorChannel
{
    /// <summary>
    /// Normal microphone communication (starter/finish).
    /// </summary>
    NormalMic,

    /// <summary>
    /// Jury radio channel - requires PTT to be held.
    /// </summary>
    JuryRadio
}

/// <summary>
/// Defines a scenario with its steps and expected outcomes.
/// </summary>
/// <param name="Id">Unique identifier for the scenario.</param>
/// <param name="Name">Display name for the scenario.</param>
/// <param name="Steps">Ordered list of scenario steps to execute.</param>
/// <param name="Outcomes">Expected outcomes to verify after scenario completes.</param>
public sealed record ScenarioDefinition(
    string Id,
    string Name,
    IReadOnlyList<IScenarioStep> Steps,
    IReadOnlyList<IOutcomeExpectation> Outcomes
);
