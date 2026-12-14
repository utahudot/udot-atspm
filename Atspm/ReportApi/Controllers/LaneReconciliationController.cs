using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.ReportApi.ReportServices;

namespace Utah.Udot.Atspm.ReportApi.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class LaneReconciliationController(LaneReconciliationService service) : ControllerBase
{
    /// <summary>Lists the active devices and lane capabilities of a saved location version.</summary>
    [HttpGet("capabilities/{locationId:int}")]
    public IReadOnlyList<TmcCountSourceResolver.LaneDeviceCapability> Capabilities(int locationId) =>
        service.GetCapabilities(locationId);

    /// <summary>Reads unfiltered zone counts for the configuration under review.</summary>
    [HttpPost("evidence")]
    public async Task<ActionResult<LaneReconciliationResult>> Evidence(LaneReconciliationOptions options, CancellationToken token)
    {
        try
        {
            return await service.GetEvidenceAsync(options, token);
        }
        catch (ReportException error)
        {
            return StatusCode(error.StatusCode, error.Message);
        }
    }
}
