using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// Start plan for a racer who previously DNS'd and is now starting provisionally.
/// Handles the special jury announcement and operator confirmation sequence.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProvisionalDnsStartPlan : IStartPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _provisionalBib;
    private readonly Random _random = new();

    /// <summary>
    /// Creates a new provisional DNS start plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="provisionalBib">The bib that will start provisionally.</param>
    public ProvisionalDnsStartPlan(ScenarioContext ctx, Bib provisionalBib)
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
        _ctx.Log.LogScenarioTriggered(_provisionalBib, "Provisional Start - DNS Retry");

        // 1. Jury announces provisional start coming
        // "We have Bib X who was DNS now starting provisionally"
        var juryAnnouncement = GetJuryProvisionalAnnouncement(_provisionalBib.AnnouncementValue);
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: juryAnnouncement,
            Expected: new ExpectedCall
            {
                Type = ParrotType.ProvisionalStartConfirm,
                PrimaryBib = _provisionalBib,
                ExpectedPhrase = $"Timing confirm {_provisionalBib.AnnouncementValue} provisional start in gate",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                RequiredChannel = OperatorChannel.JuryRadio,
                ExpectedPhraseKeywords = new[] { "confirm", "provisional" },
                RequiredBibMentions = 1
            }
        ), ct);

        // 2. Brief pause for operator to prepare
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        // 3. Starter announces provisional racer in gate
        // "Bib X in the gate"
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

        // 4. Brief pause before start sequence
        await Task.Delay(TimeSpan.FromSeconds(1), ct);

        // 5. Execute the normal start sequence (GO command if SL, start pulse, "X on, Y in")
        await startSequence();

        // Update expected status - racer who DNS'd but retried should now be expected to finish
        _ctx.Log.LogExpectedStatus(_provisionalBib, ExpectedRaceStatus.Finished);

        _ctx.Log.LogScenarioStepCompleted(_provisionalBib, "Provisional start executed");

        return true;
    }

    private string GetJuryProvisionalAnnouncement(string bib)
    {
        var phrases = new[]
        {
            $"We have Bib {bib} who was DNS now starting provisionally",
            $"Bib {bib} is ready for provisional start, was DNS earlier",
            $"DNS Bib {bib} will now start provisionally"
        };
        return phrases[_random.Next(phrases.Length)];
    }
}
