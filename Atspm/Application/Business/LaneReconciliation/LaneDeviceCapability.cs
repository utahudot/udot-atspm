namespace Utah.Udot.Atspm.Business.LaneReconciliation;

public sealed record LaneDeviceCapability(int Id, string DeviceIdentifier, string[] LaneDecoders,
    bool CanReadZones, string[] MonitoringZoneNames);
