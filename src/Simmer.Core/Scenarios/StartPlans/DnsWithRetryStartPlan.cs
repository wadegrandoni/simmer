using System.Runtime.Versioning;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.StartPlans;

/// <summary>
/// DNS start plan that schedules the racer for a provisional start later.
/// Unlike regular DNS, the racer is not marked as DNS - they will start provisionally.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DnsWithRetryStartPlan : IStartPlan
{
    private readonly ScenarioContext _ctx;
    private readonly Bib _targetBib;
    private readonly IDnsRetryTracker _retryTracker;
    private readonly Action<Bib> _markAsProvisional;
    private readonly int _currentPosition;
    private readonly Random _random = new();

    /// <summary>
    /// Creates a new DNS with retry start plan.
    /// </summary>
    /// <param name="ctx">The scenario context.</param>
    /// <param name="targetBib">The bib that will DNS.</param>
    /// <param name="retryTracker">The tracker to enqueue the retry.</param>
    /// <param name="markAsProvisional">Callback to mark the bib as scheduled for provisional start.</param>
    /// <param name="currentPosition">The current position in the start order (0-based).</param>
    public DnsWithRetryStartPlan(
        ScenarioContext ctx,
        Bib targetBib,
        IDnsRetryTracker retryTracker,
        Action<Bib> markAsProvisional,
        int currentPosition)
    {
        _ctx = ctx;
        _targetBib = targetBib;
        _retryTracker = retryTracker;
        _markAsProvisional = markAsProvisional;
        _currentPosition = currentPosition;
    }

    /// <inheritdoc />
    public bool WillStart => false;

    /// <inheritdoc />
    public SkierStatus ExpectedStatusIfNoStart => SkierStatus.NotStarted; // Not DNS - they'll start later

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

        _ctx.Log.LogScenarioTriggered(skier.Bib, "DNS - Will Retry Later");

        // Get the previous racer who is on course (most recently started)
        Bib? previousBib = null;
        lock (bibsOnCourse)
        {
            if (bibsOnCourse.Count > 0)
            {
                previousBib = bibsOnCourse[^1];
            }
        }

        // 1. Starter announces: "[prev bib] on, [DNS bib] missing"
        var starterPhrase = previousBib.HasValue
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
                ExpectedPhrase = starterPhrase,
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = false,
                RequiredChannel = OperatorChannel.NormalMic,
                ExpectedPhraseKeywords = new[] { "missing" },
                RequiredBibMentions = previousBib.HasValue ? 2 : 1
            }
        ), ct);

        // 2. Pause for a few seconds before jury announcement
        await Task.Delay(TimeSpan.FromSeconds(3), ct);

        // 3. Jury announces DNS but notes will start provisionally later
        await _ctx.Prompts.PlayAsync(new PromptRequest(
            Persona: "Jury",
            Text: GetJuryDnsWithRetryPhrase(skier.Bib.AnnouncementValue),
            Expected: new ExpectedCall
            {
                Type = ParrotType.JuryRadio,
                PrimaryBib = skier.Bib,
                ExpectedPhrase = $"Timing confirms {skier.Bib.AnnouncementValue} Did Not Start, provisional later",
                PromptId = Guid.NewGuid(),
                RequiresPttHeld = true,
                RequiredChannel = OperatorChannel.JuryRadio,
                ExpectedPhraseKeywords = new[] { "confirm" },
                RequiredBibMentions = 1
            }
        ), ct);

        // 4. Enqueue for provisional start later
        _retryTracker.EnqueueForRetry(skier.Bib, _currentPosition);
        _markAsProvisional(skier.Bib);

        _ctx.Log.LogScenarioStepCompleted(skier.Bib, "DNS confirmed, scheduled for provisional start");
        _ctx.Log.LogExpectedStatus(skier.Bib, ExpectedRaceStatus.Dns);

        // Don't mark as DNS - status stays NotStarted until provisional start
        // Signal racer completed for this turn (full interval logic)
        _ctx.SimulatorHooks.SignalRacerCompleted();

        return false;
    }

    private string GetJuryDnsWithRetryPhrase(string bib)
    {
        var phrases = new[]
        {
            $"Bib {bib} DNS, will start provisionally later",
            $"Racer {bib} is DNS, we'll slot them in later",
            $"{bib} DNS, provisional start coming later in the race"
        };
        return phrases[_random.Next(phrases.Length)];
    }
}
