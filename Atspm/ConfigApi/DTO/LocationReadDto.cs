using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models.ConfigurationModels;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.DTO;

/// <summary>Fixed public location response with DTOs for all related data.</summary>
public sealed class LocationReadDto : AtspmConfigModelBase<int>
{
    /// <inheritdoc cref="Domain.Location.Latitude"/>
    public double Latitude { get; init; }

    /// <inheritdoc cref="Domain.Location.Longitude"/>
    public double Longitude { get; init; }

    /// <inheritdoc cref="Domain.Location.PrimaryName"/>
    public string PrimaryName { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Location.SecondaryName"/>
    public string SecondaryName { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Location.ChartEnabled"/>
    public bool ChartEnabled { get; init; }

    /// <inheritdoc cref="Domain.Location.VersionAction"/>
    public LocationVersionActions VersionAction { get; init; }

    /// <inheritdoc cref="Domain.Location.Note"/>
    public string Note { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Location.Start"/>
    public DateTime Start { get; init; }

    /// <inheritdoc cref="Domain.Location.PedsAre1to1"/>
    public bool PedsAre1to1 { get; init; }

    /// <inheritdoc cref="Domain.Location.LocationIdentifier"/>
    public string LocationIdentifier { get; init; } = string.Empty;

    /// <inheritdoc cref="Domain.Location.JurisdictionId"/>
    public int? JurisdictionId { get; init; }

    /// <inheritdoc cref="Domain.Location.LocationTypeId"/>
    public int LocationTypeId { get; init; }

    /// <inheritdoc cref="Domain.Location.RegionId"/>
    public int? RegionId { get; init; }

    /// <inheritdoc cref="Domain.Location.Jurisdiction"/>
    public JurisdictionDto? Jurisdiction { get; init; }

    /// <inheritdoc cref="Domain.Location.LocationType"/>
    public LocationTypeDto? LocationType { get; init; }

    /// <inheritdoc cref="Domain.Location.Region"/>
    public RegionDto? Region { get; init; }

    /// <inheritdoc cref="Domain.Location.Approaches"/>
    public ICollection<ApproachDto> Approaches { get; init; } = [];

    /// <inheritdoc cref="Domain.Location.Areas"/>
    public ICollection<AreaDto> Areas { get; init; } = [];

    /// <inheritdoc cref="Domain.Location.Devices"/>
    public ICollection<DeviceSummaryDto> Devices { get; init; } = [];
}
