#nullable enable

using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;

namespace Utah.Udot.Atspm.Business.TurningMovementCounts;

/// <summary>Resolves configured sources while preserving the existing atspm/devices request contract.</summary>
public sealed class TmcCountSourceResolver(IDeviceRepository devices, ITmcSourceRegistry registry)
{
    public (ITurningMovementCountSource Source, TmcCountSourceRequest Request) Resolve(Location location, TurningMovementCountsOptions options)
    {
        var key = options.Source ?? "atspm";
        var request = new TmcCountSourceRequest(location, options);
        if (key == "devices")
        {
            var (deviceSource, selected) = ResolveDevices(location, options.DeviceIds, options.Decoder, allowLegacyDecoder: true);
            return (deviceSource, request with { Devices = selected });
        }

        var source = registry.FindSource(key)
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
        var configured = selected.Select(device =>
        {
            var names = GetConfiguredDecoders(device);
            return allowLegacyDecoder && names.Length == 0 ? GetDeviceNames(device, "TmcDecoder") : names;
        }).ToArray();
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
        if (registry.FindSource(key) is not IDeviceCountSource source)
            throw new ReportException(400, $"Unknown device count source '{key}'.");
        return (source, selected);
    }

    internal string[] GetConfiguredDecoders(Device device, Func<ITurningMovementCountDecoder, bool>? matches = null) =>
        (device.DeviceConfiguration?.Decoders ?? Array.Empty<string>())
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Where(name => registry.FindDecoder(name) is { } decoder && (matches == null || matches(decoder)))
            .ToArray();

    internal static string[] GetDeviceNames(Device device, string property)
        => device.DeviceProperties != null && device.DeviceProperties.TryGetValue(property, out var value)
            ? value?.ToString()?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal).ToArray() ?? Array.Empty<string>()
            : Array.Empty<string>();
}
