using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;

namespace Simmer.Core.Parrot.Types;

/// <summary>
/// Represents an expected operator call with all required parameters.
/// </summary>
public readonly record struct ExpectedCall
{
    /// <summary>
    /// The type of call expected.
    /// </summary>
    public required ParrotType Type { get; init; }

    /// <summary>
    /// For StartCall: the bib that is "on" (started/starting).
    /// For FinishSight/FinishCross/JuryRadio: the expected bib number.
    /// </summary>
    public required Bib PrimaryBib { get; init; }

    /// <summary>
    /// For StartCall only: the bib that is "in" (in the gate next).
    /// Null for FinishSight/FinishCross/JuryRadio.
    /// </summary>
    public Bib? SecondaryBib { get; init; }

    /// <summary>
    /// The canonical expected phrase for display/logging.
    /// </summary>
    public required string ExpectedPhrase { get; init; }

    /// <summary>
    /// Reference to the prompt that triggered this expected call.
    /// </summary>
    public required Guid PromptId { get; init; }

    /// <summary>
    /// The required operator channel for this call.
    /// Defaults to NormalMic for most calls, JuryRadio for JuryRadio type.
    /// </summary>
    public OperatorChannel RequiredChannel { get; init; }

    /// <summary>
    /// Whether the operator must hold PTT (Push-To-Talk) for this call.
    /// Required for JuryRadio calls.
    /// </summary>
    public bool RequiresPttHeld { get; init; }

    /// <summary>
    /// Keywords that must appear in the operator's response.
    /// Used for keyword-based scoring of JuryRadio calls.
    /// </summary>
    public string[]? ExpectedPhraseKeywords { get; init; }

    /// <summary>
    /// Number of times the bib must be mentioned in the response.
    /// Defaults to 1 if not specified.
    /// </summary>
    public int RequiredBibMentions { get; init; }

    /// <summary>
    /// Whether the operator should NOT respond to this call.
    /// Used for Jury DSQ announcements - any PTT activation is a failure.
    /// The operator should remain silent and ensure the skier still gets a time.
    /// </summary>
    public bool RequiresNoResponse { get; init; }
}
