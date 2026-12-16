using System.Runtime.Versioning;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Speech;

namespace Simmer.Core.Scenarios;

/// <summary>
/// Bridges TTS speech service and Parrot orchestrator for scenario prompts.
/// Plays TTS and registers expected operator responses with Parrot.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PromptPlayer : IPromptPlayer
{
    private readonly IRaceSpeechService _speechService;
    private readonly IParrotOrchestrator _parrot;
    private readonly IPttStateProvider? _pttProvider;

    /// <summary>
    /// Creates a new prompt player.
    /// </summary>
    /// <param name="speechService">The speech service for TTS.</param>
    /// <param name="parrot">The parrot orchestrator for expected responses.</param>
    /// <param name="pttProvider">Optional PTT state provider for capturing PTT state.</param>
    public PromptPlayer(
        IRaceSpeechService speechService,
        IParrotOrchestrator parrot,
        IPttStateProvider? pttProvider = null)
    {
        _speechService = speechService;
        _parrot = parrot;
        _pttProvider = pttProvider;
    }

    /// <inheritdoc />
    public async Task PlayAsync(PromptRequest request, CancellationToken ct = default)
    {
        // Generate a prompt ID if we have an expected response
        var promptId = request.Expected?.PromptId ?? Guid.NewGuid();

        // Register expected response with Parrot before speaking
        if (request.Expected is not null)
        {
            var expected = request.Expected.Value;

            // Update the expected call with the prompt ID if not already set
            if (expected.PromptId == Guid.Empty)
            {
                expected = expected with { PromptId = promptId };
            }

            // Estimate prompt duration (rough approximation: ~100ms per word)
            var wordCount = request.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            var estimatedDuration = TimeSpan.FromMilliseconds(wordCount * 150);

            _parrot.OnPromptStarted(expected, estimatedDuration);
        }

        // Speak the prompt using the appropriate persona voice
        var profile = GetVoiceProfile(request.Persona);
        await _speechService.SpeakAsync(request.Text, profile);

        // Notify Parrot that the prompt has ended
        if (request.Expected is not null)
        {
            _parrot.OnPromptEnded(DateTime.UtcNow.Ticks, promptId);
        }
    }

    /// <summary>
    /// Gets the voice profile for a persona, using configured voice names from the speech service.
    /// </summary>
    private VoiceProfile GetVoiceProfile(string persona)
    {
        return persona.ToLowerInvariant() switch
        {
            "starter" => GetConfiguredProfile(VoiceProfile.Starter, _speechService.StarterVoiceName),
            "finish" => GetConfiguredProfile(VoiceProfile.FinishController, _speechService.FinishControllerVoiceName),
            "jury" => GetConfiguredProfile(VoiceProfile.Jury, _speechService.JuryVoiceName),
            _ => VoiceProfile.FinishController
        };
    }

    private static VoiceProfile GetConfiguredProfile(VoiceProfile baseProfile, string? voiceName)
    {
        if (!string.IsNullOrEmpty(voiceName))
        {
            return baseProfile with { VoiceName = voiceName };
        }
        return baseProfile;
    }
}
