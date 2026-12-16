using Simmer.Core.Scenarios;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Fake prompt player that records prompts without playing audio.
/// </summary>
public sealed class FakePromptPlayer : IPromptPlayer
{
    /// <summary>
    /// Record of a played prompt.
    /// </summary>
    public sealed record PlayedPrompt(string Persona, string Text, bool HasExpectedResponse);

    /// <summary>
    /// List of prompts that have been played.
    /// </summary>
    public List<PlayedPrompt> Prompts { get; } = new();

    /// <inheritdoc />
    public Task PlayAsync(PromptRequest request, CancellationToken ct = default)
    {
        Prompts.Add(new PlayedPrompt(
            request.Persona,
            request.Text,
            request.Expected is not null
        ));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Clears all recorded prompts.
    /// </summary>
    public void Clear() => Prompts.Clear();
}
