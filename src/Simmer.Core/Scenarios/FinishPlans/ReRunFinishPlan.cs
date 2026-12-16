using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Finish plan that simulates a racer stopping mid-run due to an uncontrollable event
/// and being granted a provisional re-run.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ReRunFinishPlan : IFinishPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _targetBib;
    private readonly IReRunRetryTracker _reRunTracker;
    private readonly Action<Bib> _markAsProvisionalReRun;
    private readonly int _originalPosition;
    private readonly Random _random = new();
    private readonly double _reRunPercent;

    private static readonly string[] ReRunReasons = new[]
    {
        "broken gate",
        "bear on course",
        "course crew interference",
        "debris on course",
        "timing malfunction"
    };

    /// <summary>
    /// Creates a new re-run finish plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="targetBib">The bib that will get a re-run.</param>
    /// <param name="reRunTracker">The tracker to schedule the re-run.</param>
    /// <param name="markAsProvisionalReRun">Action to mark the bib for provisional re-run start.</param>
    /// <param name="originalPosition">The racer's original position in the start order.</param>
    public ReRunFinishPlan(
        ScenarioContext ctx,
        Bib targetBib,
        IReRunRetryTracker reRunTracker,
        Action<Bib> markAsProvisionalReRun,
        int originalPosition)
    {
        _ctx = ctx;
        _targetBib = targetBib;
        _reRunTracker = reRunTracker;
        _markAsProvisionalReRun = markAsProvisionalReRun;
        _originalPosition = originalPosition;
        // Randomly select when in the run the re-run event occurs (0-90% of run time)
        _reRunPercent = _random.NextDouble() * 0.9;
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
        _ctx.Log.LogScenarioTriggered(skier.Bib, "Re-Run - External Interference");

        // Wait a random percentage of the planned run time before the re-run event
        var announceDelay = TimeSpan.FromSeconds(plannedRunTime.TotalSeconds * _reRunPercent);
        await Task.Delay(announceDelay, ct);

        // Select a random reason for the re-run
        var reason = ReRunReasons[_random.Next(ReRunReasons.Length)];

        // Jury announcement with randomized phrasing
        var announcementText = GetRandomReRunAnnouncement(skier.Bib.AnnouncementValue, reason);
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: announcementText,
            Expected: new ExpectedCall
            {
                Type = ParrotType.ReRunConfirm,
                PrimaryBib = skier.Bib,
                ExpectedPhrase = $"Timing confirms {skier.Bib.AnnouncementValue} to be granted provisional re-run",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                RequiredChannel = OperatorChannel.JuryRadio,
                ExpectedPhraseKeywords = new[] { "confirm", "re-run" },
                RequiredBibMentions = 1
            }
        ), ct);

        _ctx.Log.LogScenarioStepCompleted(skier.Bib, $"Re-run granted for {reason}");

        // Log the re-run event
        _ctx.Log.LogSkierReRun(skier.Bib, reason);

        // Schedule the provisional re-run for later
        _reRunTracker.EnqueueForReRun(skier.Bib, _originalPosition);
        _markAsProvisionalReRun(skier.Bib);

        // Mark as re-run pending (does not add to DNF list)
        await _ctx.SimulatorHooks.MarkReRunPendingAsync(skier.Bib, $"re-run pending ({reason})", ct);
        _ctx.SimulatorHooks.RemoveFromCourse(skier.Bib);
        _ctx.SimulatorHooks.SignalRacerCompleted();

        // Record expected status - re-run racer will eventually finish
        _ctx.Log.LogExpectedStatus(skier.Bib, ExpectedRaceStatus.ReRun);

        // Update skier status
        skier.Status = SkierStatus.DNF;
    }

    private string GetRandomReRunAnnouncement(string bibValue, string reason)
    {
        var phrases = new List<string>
        {
            $"Racer {bibValue} left course and requested a re-run for {reason}. They will cycle around for provisional re-run.",
            $"Bib {bibValue} has requested re-run due to {reason}. Provisional re-run approved.",
            $"Racer {bibValue} stopped due to {reason}. They will re-run provisionally.",
            $"We're granting bib {bibValue} a provisional re-run for {reason}."
        };

        return phrases[_random.Next(phrases.Count)];
    }
}
