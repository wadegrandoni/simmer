using Simmer.Core.Simulation;

namespace Simmer.Core.Scenarios.FinishPlans;

/// <summary>
/// Information about a DSQ (disqualification) determined by the Jury.
/// DSQ'd racers still finish and get times, but are disqualified for an infraction.
/// </summary>
/// <param name="Bib">The bib number of the disqualified racer.</param>
/// <param name="GateNumber">The gate number where the infraction occurred.</param>
/// <param name="Reason">Description of the DSQ reason (e.g., "straddled gate 23").</param>
public record DsqInfo(Bib Bib, int GateNumber, string Reason);
