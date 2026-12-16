using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Fake parrot orchestrator that records expected calls without transcription.
/// </summary>
#pragma warning disable CS0067 // Events required by interface but not used in fake
public sealed class FakeParrotOrchestrator : IParrotOrchestrator
{
    /// <inheritdoc />
    public event EventHandler<ParrotScoreEventArgs>? ScoreReady;

    /// <inheritdoc />
    public event EventHandler<ParrotTranscribingEventArgs>? Transcribing;

    /// <inheritdoc />
    public event EventHandler<ParrotErrorEventArgs>? Error;

    /// <inheritdoc />
    public event EventHandler<PttStateChangedEventArgs>? PttStateChanged;
#pragma warning restore CS0067

    /// <inheritdoc />
    public bool IsEnabled { get; set; } = true;

    /// <inheritdoc />
    public bool IsReady => true;

    /// <inheritdoc />
    public bool IsPttHeld { get; set; }

    /// <inheritdoc />
    public ParrotStatistics Statistics { get; } = new();

    /// <summary>
    /// List of expected calls that have been registered.
    /// </summary>
    public List<ExpectedCall> PromptsStarted { get; } = new();

    /// <summary>
    /// List of prompt IDs that have ended.
    /// </summary>
    public List<Guid> PromptsEnded { get; } = new();

    /// <inheritdoc />
    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc />
    public void OnPromptStarted(ExpectedCall expectedCall, TimeSpan promptDuration)
    {
        PromptsStarted.Add(expectedCall);
    }

    /// <inheritdoc />
    public void OnPromptEnded(long timestampTicks, Guid promptId)
    {
        PromptsEnded.Add(promptId);
    }

    /// <inheritdoc />
    public void Reset()
    {
        PromptsStarted.Clear();
        PromptsEnded.Clear();
        Statistics.Reset();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Nothing to dispose
    }

    /// <summary>
    /// Simulates a score being ready.
    /// </summary>
    public void SimulateScore(ParrotScore score)
    {
        Statistics.RecordScore(score);
        ScoreReady?.Invoke(this, new ParrotScoreEventArgs { Score = score });
    }
}
