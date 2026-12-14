#nullable enable

namespace Utah.Udot.Atspm.Business.LaneReconciliation;

public sealed record LaneReconciliationOptions(int LocationId, string LocationIdentifier,
    int[] DeviceIds, DateTime Start, DateTime End, int BinSize, string? Decoder = null);
