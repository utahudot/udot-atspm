using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Jurisdiction information without location or user navigation properties.</summary>
public sealed class JurisdictionDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.Jurisdiction.Name"/>
    public string Name { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Jurisdiction.Mpo"/>
    public string Mpo { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Jurisdiction.CountyParish"/>
    public string CountyParish { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Jurisdiction.OtherPartners"/>
    public string OtherPartners { get; init; } = string.Empty;
}
