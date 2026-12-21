using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Location type information without location navigation properties.</summary>
public sealed class LocationTypeDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.LocationType.Name"/>
    public string Name { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.LocationType.Icon"/>
    public string Icon { get; init; } = string.Empty;
}
