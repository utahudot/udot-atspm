using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Region information without location or user navigation properties.</summary>
public sealed class RegionDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.Region.Description"/>
    public string Description { get; init; } = string.Empty;
}
