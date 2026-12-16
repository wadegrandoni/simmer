using Simmer.Core.Scenarios;
using Simmer.Core.Simulation;

namespace Simmer.Core.Tests.Fakes;

/// <summary>
/// Fake race simulator hooks for testing.
/// </summary>
public sealed class FakeRaceSimulatorHooks : IRaceSimulatorHooks
{
    /// <summary>
    /// Record of a DNF marking.
    /// </summary>
    public sealed record DnfRecord(Bib Bib, string Reason);

    /// <summary>
    /// Record of a DNS marking.
    /// </summary>
    public sealed record DnsRecord(Bib Bib, string Reason);

    /// <summary>
    /// Record of a re-run pending marking.
    /// </summary>
    public sealed record ReRunPendingRecord(Bib Bib, string Reason);

    /// <summary>
    /// DNF markings that have been made.
    /// </summary>
    public List<DnfRecord> DnfMarkings { get; } = new();

    /// <summary>
    /// DNS markings that have been made.
    /// </summary>
    public List<DnsRecord> DnsMarkings { get; } = new();

    /// <summary>
    /// Re-run pending markings that have been made.
    /// </summary>
    public List<ReRunPendingRecord> ReRunPendingMarkings { get; } = new();

    /// <summary>
    /// Bibs that have been removed from course.
    /// </summary>
    public List<Bib> RemovedFromCourse { get; } = new();

    /// <summary>
    /// Number of times SignalRacerCompleted was called.
    /// </summary>
    public int RacerCompletedSignals { get; private set; }

    /// <inheritdoc />
    public Task MarkDnfAsync(Bib bib, string reason, CancellationToken ct)
    {
        DnfMarkings.Add(new DnfRecord(bib, reason));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkDnsAsync(Bib bib, string reason, CancellationToken ct)
    {
        DnsMarkings.Add(new DnsRecord(bib, reason));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkReRunPendingAsync(Bib bib, string reason, CancellationToken ct)
    {
        ReRunPendingMarkings.Add(new ReRunPendingRecord(bib, reason));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void RemoveFromCourse(Bib bib)
    {
        RemovedFromCourse.Add(bib);
    }

    /// <inheritdoc />
    public void SignalRacerCompleted()
    {
        RacerCompletedSignals++;
    }

    /// <summary>
    /// Resets all recorded data.
    /// </summary>
    public void Reset()
    {
        DnfMarkings.Clear();
        DnsMarkings.Clear();
        ReRunPendingMarkings.Clear();
        RemovedFromCourse.Clear();
        RacerCompletedSignals = 0;
    }
}
