using AutoMapper;
using Utah.Udot.ATSPM.ConfigApi.DTO;
using Domain = Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.ATSPM.ConfigApi.Mappings;

/// <summary>Database projections for the public location DTO response.</summary>
public sealed class LocationReadMappingProfile : Profile
{
    /// <summary>Maps matching properties, including nested public DTOs.</summary>
    public LocationReadMappingProfile()
    {
        CreateProjection<Domain.Location, LocationReadDto>();
        CreateProjection<Domain.Area, AreaDto>();
        CreateProjection<Domain.Jurisdiction, JurisdictionDto>();
        CreateProjection<Domain.Region, RegionDto>();
        CreateProjection<Domain.LocationType, LocationTypeDto>();
        CreateProjection<Domain.Approach, ApproachDto>();
        CreateProjection<Domain.DirectionType, DirectionTypeDto>();
        CreateProjection<Domain.Detector, DetectorDto>();
        // Keep report definitions and comments outside the public location response.
        CreateProjection<Domain.DetectionType, DetectionTypeDto>()
            .ForMember(dto => dto.MeasureTypes, options => options.Ignore());
        CreateProjection<Domain.DetectorComment, DetectorCommentDto>();
        CreateProjection<Domain.Device, DeviceSummaryDto>();
    }
}
