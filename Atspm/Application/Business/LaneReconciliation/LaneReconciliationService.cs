using Utah.Udot.Atspm.Business.TurningMovementCounts;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services;

namespace Utah.Udot.Atspm.Business.LaneReconciliation;

public sealed class LaneReconciliationService(ILocationRepository locations, IDeviceRepository deviceRepository,
    TmcCountSourceResolver resolver, IEnumerable<IDeviceZoneProvider> zoneProviders)
{
    public IReadOnlyList<LaneDeviceCapability> GetCapabilities(int locationId) =>
        deviceRepository.GetList()
            .Where(device => device.LocationId == locationId && device.DeviceStatus == DeviceStatus.Active)
            .OrderBy(device => device.Id)
            .AsEnumerable()
            .Select(GetCapability)
            .ToArray();

    private LaneDeviceCapability GetCapability(Device device)
    {
        var decoders = resolver.GetConfiguredDecoders(device, decoder =>
            decoder.SupportsLaneReconciliation && decoder.CanDecode(device));
        var canReadZones = decoders.Length > 0 && zoneProviders.Count(provider => provider.CanRead(device)) == 1;
        return new LaneDeviceCapability(device.Id, device.DeviceIdentifier, decoders, canReadZones,
            TmcCountSourceResolver.GetDeviceNames(device, "LaneMonitoringZones"));
    }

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
