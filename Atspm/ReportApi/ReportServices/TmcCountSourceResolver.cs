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
        var request = new TmcCountSourceRequest(location, options);
        if (key == "devices")
        {
            if (!configuration.GetValue<bool>("Features:TmcDeviceSources"))
                throw new ReportException(400, "Device TMC sources are disabled.");
            var (deviceSource, selected) = ResolveDevices(location, options.DeviceIds, options.Decoder, allowLegacyDecoder: true);
            return (deviceSource, request with { Devices = selected });
        }

        var source = services.GetKeyedService<ITurningMovementCountSource>(key)
            ?? throw new ReportException(400, $"Unknown count source '{key}'.");
        if (source is IDeviceCountSource)
            throw new ReportException(400, "Device sources require source=devices and configured device IDs.");
        return (source, request);
    }

    internal (IDeviceCountSource Source, IReadOnlyList<Device> Devices) ResolveDevices(
        Location location, int[] deviceIds, string? decoder, bool allowLegacyDecoder = false)
    {
        var ids = deviceIds?.Distinct().ToArray() ?? Array.Empty<int>();
        if (ids.Length == 0) throw new ReportException(400, "Select at least one device.");
        var selected = devices.GetList().Where(d => ids.Contains(d.Id)).OrderBy(d => d.Id).ToList();
        if (selected.Count != ids.Length || selected.Any(d => d.LocationId != location.Id))
            throw new ReportException(400, "Every requested device must belong to the requested location version.");
        // Infer only an unambiguous common decoder so old single-decoder requests still work.
        var configured = selected.Select(device => GetConfiguredDecoders(device, allowLegacyDecoder)).ToArray();
        var common = configured.Skip(1).Aggregate(configured[0].AsEnumerable(),
            (names, next) => names.Intersect(next, StringComparer.Ordinal)).ToArray();
        var key = decoder?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            if (common.Length != 1) throw new ReportException(400, "Select a decoder configured on every requested device.");
            key = common[0];
        }
        if (!common.Contains(key, StringComparer.Ordinal))
            throw new ReportException(400, "The selected decoder must be configured on every requested device.");
        if (services.GetKeyedService<ITurningMovementCountSource>(key) is not IDeviceCountSource source)
            throw new ReportException(400, $"Unknown device count source '{key}'.");
        return (source, selected);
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

    private string[] GetConfiguredDecoders(Device device, bool allowLegacyDecoder = false)
    {
        var configured = (device.DeviceConfiguration?.Decoders ?? Array.Empty<string>())
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Where(name => services.GetKeyedService<ITurningMovementCountDecoder>(name) != null)
            .ToArray();
        return allowLegacyDecoder && configured.Length == 0
            ? GetDeviceNames(device, "TmcDecoder")
            : configured;
    }

    private static string[] GetDeviceNames(Device device, string property)
        => device.DeviceProperties != null && device.DeviceProperties.TryGetValue(property, out var value)
            ? value?.ToString()?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()
            : Array.Empty<string>();
}
