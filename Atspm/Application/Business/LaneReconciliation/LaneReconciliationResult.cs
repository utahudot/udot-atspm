using Utah.Udot.Atspm.Business.TurningMovementCounts;

namespace Utah.Udot.Atspm.Business.LaneReconciliation;

public sealed record LaneReconciliationResult(IReadOnlyList<TmcZoneEvidence> ZoneEvidence,
    IReadOnlyList<int> SourceDeviceIds, IReadOnlyList<string> Warnings);
