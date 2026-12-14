#region license
// Copyright 2026 Utah Departement of Transportation
// for ConfigApi - Utah.Udot.Atspm.ConfigApi.Controllers/ApproachController.cs
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Utah.Udot.Atspm.ConfigApi.Services;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Attributes;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.ATSPM.ConfigApi.DTO;
using Utah.Udot.NetStandardToolkit.Authentication;
using Utah.Udot.NetStandardToolkit.Services;
using static Microsoft.AspNetCore.Http.StatusCodes;
using static Microsoft.AspNetCore.OData.Query.AllowedQueryOptions;

namespace Utah.Udot.Atspm.ConfigApi.Controllers
{
    /// <summary>
    /// Approaches Controller
    /// </summary>
    [ApiVersion(1.0)]
    public class ApproachController : LocationPolicyControllerBase<Approach, int>
    {
        private readonly IApproachService approachService;

        /// <inheritdoc/>
        public ApproachController(IApproachRepository repository, IApproachService approachService) : base(repository)
        {
            this.approachService = approachService;
        }

        #region NavigationProperties

        /// <summary>
        /// <see cref="Detector"/> navigation property action
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        [EnableQuery(AllowedQueryOptions = Count | Filter | Select | OrderBy | Top | Skip)]
        [ProducesResponseType(Status200OK)]
        [ProducesResponseType(Status404NotFound)]
        [ProducesResponseType(Status400BadRequest)]
        public ActionResult<IEnumerable<Detector>> GetDetectors([FromRoute] int key)
        {
            return GetNavigationProperty<IEnumerable<Detector>>(key);
        }

        #endregion

        #region Actions

        [AuthorizePermission(AtspmAuthorization.Permissions.LocationConfigurationsEdit)]
        [HttpPost("api/v1/Approach/{sourceApproachId:int}/TransferPermissiveDetectors")]
        public async Task<IActionResult> TransferPermissiveDetectors(int sourceApproachId, [FromBody] PermissiveDetectorTransfer transfer,
            [FromServices] DetectorTransferService transferService,
            [FromServices] ICurrentUserService<JwtUserSession> currentUserService, CancellationToken cancellationToken)
        {
            if (transfer is null || sourceApproachId <= 0 || transfer.TargetApproachId <= 0 ||
                transfer.TargetApproachId == sourceApproachId ||
                transfer.DetectorIds is not { Length: > 0 } || transfer.DetectorIds.Any(id => id <= 0) ||
                transfer.DetectorIdsToDelete?.Any(id => id <= 0) == true)
                return BadRequest("Select a different saved through approach and review the detectors to move.");

            var phases = new PermissivePhases(transfer.SourcePhase, transfer.TargetPhase, transfer.OpposingPhase, transfer.KeepPermissive);
            if (!phases.IsValid)
                return BadRequest("Review the source and destination phase assignments.");

            var user = currentUserService.GetCurrentUser();
            var name = $"{user?.FirstName} {user?.LastName}".Trim();
            var request = new DetectorTransferRequest(sourceApproachId, transfer.TargetApproachId,
                transfer.DetectorIds, transfer.DetectorIdsToDelete);
            if (!await transferService.ConvertToPermissiveAsync(request, phases,
                string.IsNullOrEmpty(name) ? "System" : name, cancellationToken))
                return Conflict("The configuration or opposing phase changed, or the destination has a conflicting detector channel or permissive assignment. Refresh and review the approaches.");

            return NoContent();
        }

        public record PermissiveDetectorTransfer(int SourcePhase, int TargetApproachId, int TargetPhase, int? OpposingPhase, int[] DetectorIds,
            int[]? DetectorIdsToDelete = null, ExistingPermissive? KeepPermissive = null);

        #endregion

        #region Functions

        [HttpPost("api/v1/UpsertApproach")]
        [ProducesResponseType(Status200OK)]
        [ProducesResponseType(Status400BadRequest)]
        public async Task<IActionResult> UpsertApproach([FromBody] ApproachDto approach)
        {
            if (approach == null)
            {
                return BadRequest();
            }
            try
            {
                var approachResult = await approachService.UpsertApproachAsync(approach);
                return Ok(approachResult);
            }
            catch (Exception ex)
            {
                return StatusCode(Status500InternalServerError, ex.Message);
            }
        }

        [HttpGet("api/v1/GetApproachDto/{id}")]
        [ProducesResponseType(Status200OK)]
        [ProducesResponseType(Status400BadRequest)]
        public async Task<IActionResult> GetApproachDto(int id)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            try
            {
                var approachResult = await approachService.GetApproachDtoByIdAsync(id);
                return Ok(approachResult);
            }
            catch (Exception ex)
            {
                return StatusCode(Status500InternalServerError, ex.Message);
            }
        }

        #endregion
    }
}
