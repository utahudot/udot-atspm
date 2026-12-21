using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Public device fields without connection details, free-form properties, or navigation properties.</summary>
public sealed class DeviceSummaryDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.Device.DeviceType"/>
    public DeviceTypes DeviceType { get; init; }

    /// <inheritdoc cref="Domain.Device.DeviceStatus"/>
    public DeviceStatus DeviceStatus { get; init; }

    /// <inheritdoc cref="Domain.Device.LoggingEnabled"/>
    public bool LoggingEnabled { get; init; }
}
