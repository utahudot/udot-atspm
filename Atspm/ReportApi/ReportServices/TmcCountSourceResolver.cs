using Utah.Udot.Atspm.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Utah.Udot.Atspm.Business.TurningMovementCounts;
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.ReportApi.ReportServices;

/// <summary>Resolves configured sources while preserving the existing atspm/devices request contract.</summary>
public sealed class TmcCountSourceResolver(IDeviceRepository devices, IServiceProvider services, IConfiguration configuration)
{
    public (ITurningMovementCountSource Source, TmcCountSourceRequest Request) Resolve(Location location, TurningMovementCountsOptions options)
    {
        var key = options.Source ?? "atspm";
        if (options.ReconcileLanes && key != "devices")
            throw new ReportException(400, "Lane reconciliation requires a device source.");
        var request = new TmcCountSourceRequest(location, options);
        if (key == "devices")
        {
            if (!options.ReconcileLanes && !configuration.GetValue<bool>("Features:TmcDeviceSources")) throw new ReportException(400, "Device TMC sources are disabled.");
            var ids = options.DeviceIds?.Distinct().ToArray() ?? Array.Empty<int>();
            if (ids.Length == 0) throw new ReportException(400, "Select at least one device.");
            var selected = devices.GetList().Where(d => ids.Contains(d.Id)).OrderBy(d => d.Id).ToList();
            if (selected.Count != ids.Length || selected.Any(d => d.LocationId != location.Id))
                throw new ReportException(400, "Every requested device must belong to the requested location version.");
            // Infer only an unambiguous common decoder so old single-decoder requests still work.
            var configured = selected.Select(GetConfiguredDecoders).ToArray();
            var common = configured.Skip(1).Aggregate(configured[0].AsEnumerable(),
                (names, next) => names.Intersect(next, StringComparer.Ordinal)).ToArray();
            key = options.Decoder?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                if (common.Length != 1) throw new ReportException(400, "Select a decoder configured on every requested device.");
                key = common[0];
            }
            if (!common.Contains(key, StringComparer.Ordinal))
                throw new ReportException(400, "The selected decoder must be configured on every requested device.");
            request = request with { Devices = selected };
        }
        var source = services.GetKeyedService<ITurningMovementCountSource>(key)
            ?? throw new ReportException(400, $"Unknown count source '{key}'.");
        // Directly naming a device source must not bypass its feature gate or validated device selection.
        if (source is IDeviceCountSource && (options.Source != "devices" || request.Devices.Count == 0))
            throw new ReportException(400, "Device sources require source=devices and configured device IDs.");
        return (source, request);
    }

    public IReadOnlyList<LaneDeviceCapability> GetLaneCapabilities(int locationId, IEnumerable<IDeviceZoneProvider> zoneProviders)
    {
        var active = devices.GetList()
            .Where(device => device.LocationId == locationId && device.DeviceStatus == DeviceStatus.Active)
            .OrderBy(device => device.Id).ToList();

        return active.Select(device =>
        {
            var decoders = GetConfiguredDecoders(device).Where(name =>
                services.GetKeyedService<ITurningMovementCountDecoder>(name) is { SupportsLaneReconciliation: true } decoder
                && decoder.CanDecode(device)).ToArray();
            var canReadZones = decoders.Length > 0 && zoneProviders.Count(provider => provider.CanRead(device)) == 1;
            return new LaneDeviceCapability(device.Id, device.DeviceIdentifier, decoders, canReadZones,
                GetDeviceNames(device, "LaneMonitoringZones"));
        }).ToArray();
    }

    public record LaneDeviceCapability(int Id, string DeviceIdentifier, string[] LaneDecoders, bool CanReadZones,
        string[] MonitoringZoneNames);

    private string[] GetConfiguredDecoders(Device device)
    {
        var configured = (device.DeviceConfiguration?.Decoders ?? Array.Empty<string>())
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Where(name => services.GetKeyedService<ITurningMovementCountDecoder>(name) != null)
            .ToArray();
        if (configured.Length > 0)
            return configured;

        return GetDeviceNames(device, "TmcDecoder");
    }

    private static string[] GetDeviceNames(Device device, string property)
        => device.DeviceProperties != null && device.DeviceProperties.TryGetValue(property, out var value)
            ? value?.ToString()?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()
            : Array.Empty<string>();
}
