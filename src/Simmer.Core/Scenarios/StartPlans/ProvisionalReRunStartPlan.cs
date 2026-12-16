using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Start plan for a racer who was granted a re-run and is now starting provisionally.
/// Handles the special jury announcement and operator confirmation sequence.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProvisionalReRunStartPlan : IStartPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _provisionalBib;
    private readonly Random _random = new();

    /// <summary>
    /// Creates a new provisional re-run start plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="provisionalBib">The bib that will start their provisional re-run.</param>
    public ProvisionalReRunStartPlan(ScenarioContext ctx, Bib provisionalBib)
    {
        _ctx = ctx;
        _provisionalBib = provisionalBib;
    }

    /// <inheritdoc />
    public bool WillStart => true;

    /// <inheritdoc />
    public SkierStatus ExpectedStatusIfNoStart => SkierStatus.NotStarted;

    /// <inheritdoc />
    public async Task<bool> ExecuteAsync(
        SkierState skier,
        SkierState? nextSkier,
        List<Bib> bibsOnCourse,
        Func<Task> startSequence,
        CancellationToken ct)
    {
        _ctx.Log.LogScenarioTriggered(_provisionalBib, "Provisional Re-Run Start");

        // 1. Starter announces provisional racer in gate (confirming skier is physically there)
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Starter",
            Text: $"{_provisionalBib.AnnouncementValue} in the gate",
            Expected: new ExpectedCall
            {
                Type = ParrotType.StartCall,
                PrimaryBib = _provisionalBib,
                ExpectedPhrase = $"{_provisionalBib.AnnouncementValue} in",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = false,
                RequiredChannel = OperatorChannel.NormalMic,
                ExpectedPhraseKeywords = new[] { "in" },
                RequiredBibMentions = 1
            }
        ), ct);

        // 2. Brief pause before jury announcement
        await Task.Delay(TimeSpan.FromSeconds(1), ct);

        // 3. Jury announces they are inserting the provisional re-run
        var juryAnnouncement = GetJuryProvisionalReRunAnnouncement(_provisionalBib.AnnouncementValue);
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: juryAnnouncement,
            Expected: new ExpectedCall
            {
                Type = ParrotType.ProvisionalReRunStartConfirm,
                PrimaryBib = _provisionalBib,
                ExpectedPhrase = $"Timing confirms {_provisionalBib.AnnouncementValue} provisional re-run in gate",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                RequiredChannel = OperatorChannel.JuryRadio,
                ExpectedPhraseKeywords = new[] { "confirm", "re-run" },
                RequiredBibMentions = 1
            }
        ), ct);

        // 4. Brief pause before start sequence
        await Task.Delay(TimeSpan.FromSeconds(1), ct);

        // 5. Execute the normal start sequence (GO command if SL, start pulse, "X on, Y in")
        await startSequence();

        // Update expected status - re-run racer who completes should be expected to finish
        _ctx.Log.LogExpectedStatus(_provisionalBib, ExpectedRaceStatus.Finished);

        _ctx.Log.LogScenarioStepCompleted(_provisionalBib, "Provisional re-run start executed");

        return true;
    }

    private string GetJuryProvisionalReRunAnnouncement(string bib)
    {
        var phrases = new[]
        {
            $"We are inserting a provisional re-run for bib {bib}",
            $"Inserting provisional re-run, bib {bib}",
            $"Provisional re-run for bib {bib} is being inserted"
        };
        return phrases[_random.Next(phrases.Length)];
    }
}
