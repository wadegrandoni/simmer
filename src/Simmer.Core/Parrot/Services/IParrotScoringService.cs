using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Service for scoring transcriptions against expected operator calls.
/// </summary>
public interface IParrotScoringService
{
    /// <summary>
    /// Scores a transcription against an expected call.
    /// </summary>
    /// <param name="transcription">The transcription result.</param>
    /// <param name="expected">The expected operator call.</param>
    /// <param name="windowDuration">Duration of the capture window.</param>
    /// <returns>The scoring result.</returns>
    ParrotScore Score(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration);

    /// <summary>
    /// Scores a start call transcription ("X on, Y in").
    /// </summary>
    /// <param name="text">Transcribed text.</param>
    /// <param name="onBib">The bib that should be "on".</param>
    /// <param name="inBib">The bib that should be "in".</param>
    /// <returns>The scoring result.</returns>
    ParrotScore ScoreStartCall(string text, Bib onBib, Bib inBib, TimeSpan transcriptionTime, TimeSpan windowDuration);

    /// <summary>
    /// Scores a sight call transcription ("sight X").
    /// </summary>
    /// <param name="text">Transcribed text.</param>
    /// <param name="expectedBib">The expected bib number.</param>
    /// <returns>The scoring result.</returns>
    ParrotScore ScoreSightCall(string text, Bib expectedBib, TimeSpan transcriptionTime, TimeSpan windowDuration);

    /// <summary>
    /// Scores a cross/finish call transcription ("cross X" or "finish X").
    /// </summary>
    /// <param name="text">Transcribed text.</param>
    /// <param name="expectedBib">The expected bib number.</param>
    /// <returns>The scoring result.</returns>
    ParrotScore ScoreCrossCall(string text, Bib expectedBib, TimeSpan transcriptionTime, TimeSpan windowDuration);

    /// <summary>
    /// Scores a Jury radio call transcription with PTT and keyword validation.
    /// </summary>
    /// <param name="transcription">The transcription result including PTT state.</param>
    /// <param name="expected">The expected call with keywords and PTT requirements.</param>
    /// <param name="windowDuration">Duration of the capture window.</param>
    /// <returns>The scoring result.</returns>
    ParrotScore ScoreJuryRadioCall(TranscriptionResult transcription, ExpectedCall expected, TimeSpan windowDuration);
}
