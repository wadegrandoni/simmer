using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Speech;

/// <summary>
/// Event args for prompt lifecycle events (start/end).
/// </summary>
public class PromptLifecycleEventArgs : EventArgs
{
    /// <summary>
    /// Unique identifier for this prompt.
    /// </summary>
    public required Guid PromptId { get; init; }

    /// <summary>
    /// The type of call this prompt represents.
    /// </summary>
    public required ParrotType CallType { get; init; }

    /// <summary>
    /// The expected phrase for operator parrot.
    /// </summary>
    public required string ExpectedPhrase { get; init; }

    /// <summary>
    /// Primary bib number for this call.
    /// </summary>
    public required Bib PrimaryBib { get; init; }

    /// <summary>
    /// Secondary bib number (for start calls only).
    /// </summary>
    public Bib? SecondaryBib { get; init; }

    /// <summary>
    /// Timestamp in ticks when the event occurred.
    /// </summary>
    public required long TimestampTicks { get; init; }

    /// <summary>
    /// Duration of the prompt (only set on PromptEnded).
    /// </summary>
    public TimeSpan? Duration { get; init; }
}

public interface IRaceSpeechService
{
    /// <summary>
    /// Raised when a TTS prompt starts.
    /// </summary>
    event EventHandler<PromptLifecycleEventArgs>? PromptStarted;

    /// <summary>
    /// Raised when a TTS prompt ends.
    /// </summary>
    event EventHandler<PromptLifecycleEventArgs>? PromptEnded;

    void Speak(string text, VoiceProfile profile);
    Task SpeakAsync(string text, VoiceProfile profile);
    void SpeakStarterCall(Bib bibOn, Bib bibIn);
    Task SpeakStarterCallAsync(Bib bibOn, Bib bibIn);
    Task SpeakStarterOnAsync(Bib bib);
    Task SpeakStarterInAsync(Bib bib);

    /// <summary>
    /// Speaks the "GO!" command for Slalom starts (Start Referee command).
    /// </summary>
    Task SpeakStarterGoAsync();
    void SpeakFinishSight(Bib bib);
    Task SpeakFinishSightAsync(Bib bib);
    void SpeakFinishConfirm(Bib bib);
    Task SpeakFinishConfirmAsync(Bib bib);
    void Stop();
    IReadOnlyList<string> GetAvailableVoices();

    /// <summary>
    /// Generates the routine calls for a race in the background, so that they play without delay.
    /// Set the voices first. Replaces any preparation still running.
    /// </summary>
    /// <param name="startOrder">Bibs in the order they will start.</param>
    void PrepareRace(IReadOnlyList<Bib> startOrder);

    /// <summary>
    /// Sets the voice to use for starter communications.
    /// </summary>
    void SetStarterVoice(string? voiceName);

    /// <summary>
    /// Sets the voice to use for finish controller communications.
    /// </summary>
    void SetFinishControllerVoice(string? voiceName);

    /// <summary>
    /// Sets the voice to use for jury communications.
    /// </summary>
    void SetJuryVoice(string? voiceName);

    /// <summary>
    /// Gets the currently configured starter voice name.
    /// </summary>
    string? StarterVoiceName { get; }

    /// <summary>
    /// Gets the currently configured finish controller voice name.
    /// </summary>
    string? FinishControllerVoiceName { get; }

    /// <summary>
    /// Gets the currently configured jury voice name.
    /// </summary>
    string? JuryVoiceName { get; }

    /// <summary>
    /// Speaks a custom message with parrot scoring events.
    /// Used for hand time requests and other custom prompts.
    /// </summary>
    /// <param name="text">The text to speak.</param>
    /// <param name="profile">The voice profile to use.</param>
    /// <param name="callType">The parrot call type for scoring.</param>
    /// <param name="primaryBib">The primary bib number.</param>
    /// <param name="expectedPhrase">The expected phrase for scoring.</param>
    Task SpeakWithParrotAsync(string text, VoiceProfile profile, ParrotType callType, Bib primaryBib, string expectedPhrase);
}
