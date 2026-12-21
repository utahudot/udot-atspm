using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Area information without location or user navigation properties.</summary>
public sealed class AreaDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.Area.Name"/>
    public string Name { get; init; } = string.Empty;
}
