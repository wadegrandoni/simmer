using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Finish plan for a racer who will be DSQ'd by the Jury.
/// DSQ'd racers still finish and get times - the DSQ is announced during their run.
/// The timing operator should NOT respond to the jury DSQ announcement.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DsqFinishPlan : IFinishPlan
{
    private readonly ScenarioContext _ctx;
    private readonly FinishPlanContext _finishPlanContext;
    private readonly DsqInfo _dsqInfo;
    private readonly Random _random = new();

    /// <summary>
    /// Creates a new DSQ finish plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="finishPlanContext">The finish plan context for the normal finish.</param>
    /// <param name="dsqInfo">Information about the DSQ including gate number and reason.</param>
    public DsqFinishPlan(ScenarioContext ctx, FinishPlanContext finishPlanContext, DsqInfo dsqInfo)
    {
        _ctx = ctx;
        _finishPlanContext = finishPlanContext;
        _dsqInfo = dsqInfo;
    }

    /// <inheritdoc />
    /// <remarks>DSQ'd racers still cross the finish and get a time.</remarks>
    public bool WillRecordFinish => true;

    /// <inheritdoc />
    /// <remarks>DSQ'd racers finish but are disqualified by the Jury.</remarks>
    public SkierStatus ExpectedStatus => SkierStatus.Finished;

    /// <inheritdoc />
    public async Task ExecuteAsync(SkierState skier, TimeSpan plannedRunTime, List<Bib> bibsOnCourse, CancellationToken ct)
    {
        // Only execute for the target bib
        if (skier.Bib.Value != _dsqInfo.Bib.Value)
        {
            return;
        }

        // Log that scenario is triggered
        _ctx.Log.LogScenarioTriggered(skier.Bib, $"DSQ - {_dsqInfo.Reason}");

        // Wait 30-80% of the run before the jury DSQ announcement
        // This happens while the skier is still on course
        var announcePercent = 0.30 + (_random.NextDouble() * 0.50);
        var announceDelay = TimeSpan.FromSeconds(plannedRunTime.TotalSeconds * announcePercent);
        await Task.Delay(announceDelay, ct);

        // Get random DSQ announcement text
        var announcementText = GetRandomDsqAnnouncement(skier.Bib.AnnouncementValue, _dsqInfo.GateNumber);

        // Play jury announcement - operator should NOT respond
        // Using JuryNoResponse type means any PTT activation is a failure
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: announcementText,
            Expected: new ExpectedCall
            {
                Type = ParrotType.JuryNoResponse,
                PrimaryBib = skier.Bib,
                ExpectedPhrase = "(no response expected)",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = false,
                RequiresNoResponse = true
            }
        ), ct);

        _ctx.Log.LogScenarioStepCompleted(skier.Bib, $"DSQ announced at gate {_dsqInfo.GateNumber}");

        // Record expected DSQ status for NatFIS verification
        // Note: Skier still finishes, but should be marked as DSQ in Split Second
        _ctx.Log.LogExpectedStatus(skier.Bib, ExpectedRaceStatus.Dsq);

        // Store DSQ info in context for the referee report
        _ctx.AddDsqInfo(_dsqInfo);

        // Now let the skier finish normally - they still get a time
        // The DefaultFinishPlan handles sight/finish calls and timing
        // IMPORTANT: Pass the original plannedRunTime, not remainingRunTime!
        // DefaultFinishPlan calculates timing relative to skier.StartTime,
        // so it needs the full planned run time to compute correct delays.
        var defaultPlan = new DefaultFinishPlan(_finishPlanContext);
        await defaultPlan.ExecuteAsync(skier, plannedRunTime, bibsOnCourse, ct);
    }

    /// <summary>
    /// Gets a random DSQ announcement from the Jury.
    /// These are the phrases the Jury would say when disqualifying a racer.
    /// </summary>
    private string GetRandomDsqAnnouncement(string bibValue, int gateNumber)
    {
        var phrases = new[]
        {
            $"Racer {bibValue} straddled but continued, going to DSQ.",
            $"Skier {bibValue} just went the wrong way through the delay, will DSQ.",
            $"Racer {bibValue} straddled but went through finish after, we will DSQ.",
            $"Skier {bibValue} missed gate {gateNumber}, going to DSQ."
        };

        // Special case: profanity notice (doesn't need gate number, happens near finish)
        if (_random.Next(10) == 0) // 10% chance
        {
            return $"Skier {bibValue} has profane words on their uniform, just noticed this at the finish, we will DSQ.";
        }

        return phrases[_random.Next(phrases.Length)];
    }
}
