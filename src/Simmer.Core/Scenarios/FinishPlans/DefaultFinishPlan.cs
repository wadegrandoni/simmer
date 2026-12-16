using System.Runtime.Versioning;
using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Default finish plan that executes normal sight call, finish call, and finish pulse.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DefaultFinishPlan : IFinishPlan
{
    private readonly FinishPlanContext _ctx;

    public DefaultFinishPlan(FinishPlanContext ctx)
    {
        _ctx = ctx;
    }

    /// <inheritdoc />
    public bool WillRecordFinish => true;

    /// <inheritdoc />
    public SkierStatus ExpectedStatus => SkierStatus.Finished;

    /// <inheritdoc />
    public async Task ExecuteAsync(SkierState skier, TimeSpan plannedRunTime, List<Bib> bibsOnCourse, CancellationToken ct)
    {
        // Key timing: BEEP must sound exactly when visual skier crosses finish line
        // Visual crosses at plannedRunTime after skier.StartTime
        // Sight call happens before, finish call happens after beep

        // Use skier's actual start time as reference for ALL timing
        // (ProcessFinishAsync starts after starter announcements, so time has already elapsed)
        var startTime = skier.StartTime ?? DateTime.Now;
        var elapsedSinceStart = DateTime.Now - startTime;

        var sightDelay = _ctx.Config.GetSightToFinishDelay(_ctx.Random);
        var estimatedSightTtsDuration = TimeSpan.FromSeconds(1.5); // Conservative estimate

        // Calculate when sight call should happen (relative to race start)
        var targetSightTime = plannedRunTime - sightDelay - estimatedSightTtsDuration;

        // Calculate how long to wait from NOW (accounting for time already elapsed)
        var timeToSight = targetSightTime - elapsedSinceStart;
        if (timeToSight < TimeSpan.Zero) timeToSight = TimeSpan.Zero;

        await Task.Delay(timeToSight, ct);

        await _ctx.WaitIfPaused();
        ct.ThrowIfCancellationRequested();

        // Sight call - "sight X" when skier comes into view
        _ctx.RaiseStatusMessage($"Finish: sight {skier.Bib.DisplayValue}");
        await _ctx.SpeechService.SpeakFinishSightAsync(skier.Bib);
        _ctx.Log.LogSightCall(skier.Bib);

        // Calculate remaining time until beep (beep at exactly plannedRunTime)
        var elapsed = DateTime.Now - startTime;
        var timeToBeep = plannedRunTime - elapsed;
        if (timeToBeep > TimeSpan.Zero)
        {
            await Task.Delay(timeToBeep, ct);
        }

        // BEEP - this is the key timing point, aligned with visual crossing
        skier.FinishTimeOfDay = DateTime.Now.TimeOfDay;
        Console.Beep(800, 100);

        // Finish call happens AFTER beep (acceptable per user feedback)
        _ctx.RaiseStatusMessage($"Finish: finish {skier.Bib.DisplayValue}");
        await _ctx.SpeechService.SpeakFinishConfirmAsync(skier.Bib);
        _ctx.Log.LogFinishCall(skier.Bib);

        // Send finish pulse
        var pulseSuccess = await _ctx.TimingProvider.SendFinishPulseAsync();
        skier.FinishTime = DateTime.Now;
        skier.Status = SkierStatus.Finished;
        _ctx.Log.LogFinishPulse(skier.Bib);
        if (!pulseSuccess)
        {
            System.Diagnostics.Debug.WriteLine($"Warning: Failed to send finish pulse for bib {skier.Bib.DisplayValue} - focus acquisition failed");
        }

        _ctx.Log.LogSkierFinished(skier.Bib, skier.ElapsedTime ?? TimeSpan.Zero);

        // Note: bibsOnCourse removal and state change notifications are handled by RaceSimulator
    }
}
