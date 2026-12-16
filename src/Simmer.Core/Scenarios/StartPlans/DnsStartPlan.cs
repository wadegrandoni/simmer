using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// DNS start plan - racer never enters gate and is marked DNS.
/// Handles starter and jury announcements with operator confirmation.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DnsStartPlan : IStartPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _targetBib;
    private readonly Random _random = new();

    /// <summary>
    /// Creates a new DNS start plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="targetBib">The bib that will DNS.</param>
    public DnsStartPlan(ScenarioContext ctx, Bib targetBib)
    {
        _ctx = ctx;
        _targetBib = targetBib;
    }

    /// <inheritdoc />
    public bool WillStart => false;

    /// <inheritdoc />
    public SkierStatus ExpectedStatusIfNoStart => SkierStatus.DNS;

    /// <inheritdoc />
    public async Task<bool> ExecuteAsync(
        SkierState skier,
        SkierState? nextSkier,
        List<Bib> bibsOnCourse,
        Func<Task> startSequence,
        CancellationToken ct)
    {
        // Only execute DNS for the target bib
        if (skier.Bib.Value != _targetBib.Value)
        {
            await startSequence();
            return true;
        }

        // Log scenario trigger
        _ctx.Log.LogScenarioTriggered(skier.Bib, "DNS - Did Not Start");

        // Get the previous racer who is on course (most recently started)
        Bib? previousBib = null;
        lock (bibsOnCourse)
        {
            if (bibsOnCourse.Count > 0)
            {
                previousBib = bibsOnCourse[^1]; // Last one added is most recent
            }
        }

        // 1. Starter announces: "[prev bib] on, [DNS bib] missing"
        var starterPhrase = previousBib.HasValue
            ? $"{previousBib.Value.AnnouncementValue} on, {skier.Bib.AnnouncementValue} missing"
            : $"{skier.Bib.AnnouncementValue} missing";

        var expectedStarterResponse = previousBib.HasValue
            ? $"{previousBib.Value.AnnouncementValue} on, {skier.Bib.AnnouncementValue} missing"
            : $"{skier.Bib.AnnouncementValue} missing";

        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Starter",
            Text: starterPhrase,
            Expected: new ExpectedCall
            {
                Type = ParrotType.StartCall,
                PrimaryBib = previousBib ?? skier.Bib,
                SecondaryBib = skier.Bib,
                ExpectedPhrase = expectedStarterResponse,
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = false,
                RequiredChannel = OperatorChannel.NormalMic,
                ExpectedPhraseKeywords = new[] { "missing" },
                RequiredBibMentions = previousBib.HasValue ? 2 : 1
            }
        ), ct);

        // 2. Pause for a few seconds before jury announcement
        await Task.Delay(TimeSpan.FromSeconds(3), ct);

        // 3. Jury announces DNS with operator confirmation expected via PTT
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: GetJuryDnsPhrase(skier.Bib.AnnouncementValue),
            Expected: new ExpectedCall
            {
                Type = ParrotType.JuryRadio,
                PrimaryBib = skier.Bib,
                ExpectedPhrase = $"Timing confirms {skier.Bib.AnnouncementValue} Did Not Start",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                RequiredChannel = OperatorChannel.JuryRadio,
                ExpectedPhraseKeywords = new[] { "confirm" },
                RequiredBibMentions = 1
            }
        ), ct);

        _ctx.Log.LogScenarioStepCompleted(skier.Bib, "DNS confirmed");

        // 4. Mark as DNS
        skier.Status = SkierStatus.DNS;
        _ctx.Log.LogSkierDns(skier.Bib, "did not appear at start");
        _ctx.Log.LogExpectedStatus(skier.Bib, ExpectedRaceStatus.Dns);
        _ctx.SimulatorHooks.SignalRacerCompleted();

        return false;
    }

    private string GetJuryDnsPhrase(string bib)
    {
        var phrases = new[]
        {
            $"Racer {bib} is DNS, Did Not Start",
            $"Bib {bib} DNS",
            $"{bib} has withdrawn, mark as DNS",
            $"Confirming {bib} as DNS, moving to next racer"
        };
        return phrases[_random.Next(phrases.Length)];
    }
}
