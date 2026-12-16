using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Finish plan that simulates a racer abandoning the course.
/// Plays Jury announcements and expects operator radio confirmations with PTT.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DnfAbandonedFinishPlan : IFinishPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _targetBib;
    private readonly Random _random = new();
    private readonly double _dnfPercent;

    /// <summary>
    /// Creates a new DNF abandoned finish plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="targetBib">The bib that will DNF.</param>
    public DnfAbandonedFinishPlan(ScenarioContext ctx, Bib targetBib)
    {
        _ctx = ctx;
        _targetBib = targetBib;
        // Randomly select when in the run the DNF occurs (0-90% of run time)
        // DNF in the last 10% would result in finishing and being DSQ'd instead
        _dnfPercent = _random.NextDouble() * 0.9;
    }

    /// <inheritdoc />
    public bool WillRecordFinish => false;

    /// <inheritdoc />
    public SkierStatus ExpectedStatus => SkierStatus.DNF;

    /// <inheritdoc />
    public async Task ExecuteAsync(SkierState skier, TimeSpan plannedRunTime, List<Bib> bibsOnCourse, CancellationToken ct)
    {
        // Only execute for the target bib
        if (skier.Bib.Value != _targetBib.Value)
        {
            return;
        }

        // Log that scenario is triggered
        _ctx.Log.LogScenarioTriggered(skier.Bib, "DNF - Abandoned");

        // Wait a random percentage of the planned run time before abandonment announcement
        // This simulates the racer abandoning at any point during the run
        var announceDelay = TimeSpan.FromSeconds(plannedRunTime.TotalSeconds * _dnfPercent);
        await Task.Delay(announceDelay, ct);

        // Jury announcement with randomized phrasing
        var announcementText = GetRandomDnfAnnouncement(skier.Bib.AnnouncementValue, _dnfPercent);
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: announcementText,
            Expected: new ExpectedCall
            {
                Type = ParrotType.JuryRadio,
                PrimaryBib = skier.Bib,
                ExpectedPhrase = $"Timing confirms {skier.Bib.AnnouncementValue} will not finish",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                ExpectedPhraseKeywords = new[] { "confirm" },
                RequiredBibMentions = 1
            }
        ), ct);

        _ctx.Log.LogScenarioStepCompleted(skier.Bib, "DNF confirmed");

        // Mark as DNF and remove from course
        await _ctx.SimulatorHooks.MarkDnfAsync(skier.Bib, "abandoned course", ct);
        _ctx.SimulatorHooks.RemoveFromCourse(skier.Bib);
        _ctx.SimulatorHooks.SignalRacerCompleted();

        // Record expected status for NatFIS verification
        _ctx.Log.LogExpectedStatus(skier.Bib, ExpectedRaceStatus.Dnf);

        // Update skier status
        skier.Status = SkierStatus.DNF;
    }

    private string GetRandomDnfAnnouncement(string bibValue, double dnfPercent)
    {
        var phrases = new List<string>
        {
            $"Racer {bibValue} has abandoned course.",
            $"Bib {bibValue} is a DNF",
            $"Racer {bibValue} Did Not Finish",
            $"Bib {bibValue} completely blew up and is clear of the course",
            $"Racer {bibValue} stopped then decided to leave the course"
        };

        // Add near-finish phrase only if 70%+ through the run
        if (dnfPercent >= 0.70)
        {
            phrases.Add($"Oh wow, Racer {bibValue} just skied completely around the finish");
        }

        return phrases[_random.Next(phrases.Count)];
    }
}
