using Utah.Udot.Atspm.Business.TurningMovementCounts;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Exceptions;

namespace Utah.Udot.Atspm.ReportApi.ReportServices;

public sealed record LaneReconciliationOptions(int LocationId, string LocationIdentifier,
    int[] DeviceIds, DateTime Start, DateTime End, int BinSize, string? Decoder = null);

public sealed record LaneReconciliationResult(IReadOnlyList<TmcZoneEvidence> ZoneEvidence,
    IReadOnlyList<int> SourceDeviceIds, IReadOnlyList<string> Warnings);

public sealed class LaneReconciliationService(ILocationRepository locations, TmcCountSourceResolver resolver,
    IEnumerable<IDeviceZoneProvider> zoneProviders)
{
    public IReadOnlyList<TmcCountSourceResolver.LaneDeviceCapability> GetCapabilities(int locationId) =>
        resolver.GetLaneCapabilities(locationId, zoneProviders);

    public async Task<LaneReconciliationResult> GetEvidenceAsync(LaneReconciliationOptions options, CancellationToken token)
    {
        if (options.BinSize is < 1 or > 1440 || options.End <= options.Start || (options.End - options.Start).TotalDays > 31)
            throw new ReportException(400, "Choose a bin size from 1 to 1440 minutes and a positive date range of up to 31 days.");

        // The edited configuration can be newer than the observed counts.
        var location = locations.GetList().FirstOrDefault(site => site.Id == options.LocationId &&
            site.LocationIdentifier == options.LocationIdentifier && site.VersionAction != LocationVersionActions.Delete)
            ?? throw new ReportException(400, "Location version not found.");
        var (source, devices) = resolver.ResolveDevices(location, options.DeviceIds, options.Decoder);
        if (devices.Any(device => device.DeviceStatus != DeviceStatus.Active))
            throw new ReportException(400, "Select active devices for lane reconciliation.");

        var request = new TmcCountSourceRequest(location, new TurningMovementCountsOptions
        {
            LocationIdentifier = options.LocationIdentifier,
            Source = "devices",
            DeviceIds = options.DeviceIds,
            Decoder = options.Decoder,
            Start = options.Start,
            End = options.End,
            BinSize = options.BinSize
        }) { Devices = devices, IncludeZoneEvidence = true };

        var data = await source.ReadAsync(request, token);
        return new(data.ZoneEvidence, data.SourceDeviceIds, data.Warnings);
    }
}
