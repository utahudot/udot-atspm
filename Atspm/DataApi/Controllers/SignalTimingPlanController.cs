#region license
// Copyright 2026 Utah Departement of Transportation
// for DataApi - Utah.Udot.Atspm.DataApi.Controllers/SignalTimingPlanController.cs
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
using System.Reflection;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services.DataFormatting;
using Utah.Udot.ATSPM.DataApi.Controllers;
using Utah.Udot.ATSPM.DataApi.Dtos;
using Utah.Udot.NetStandardToolkit.Common;

namespace Utah.Udot.Atspm.DataApi.Controllers
{
    /// <summary>
    /// Signal timing plan controller
    /// for querying valid signal timing plan data
    /// </summary>
    /// <inheritdoc/>
    [ApiVersion("1.0")]
    public class SignalTimingPlanController(
        ISignalTimingPlanRepository repository,
        ILocationRepository locations,
        IDataExportService exportService,
        ILogger<SignalTimingPlanController> log)
        : LocationDataControllerBase<SignalTimingPlan>(repository, locations, exportService, log)
    {
        private readonly ISignalTimingPlanRepository _repository = repository;

        private static readonly XmlDocReader XmlDocs = new(typeof(SignalTimingPlan).Assembly);
        private static readonly PropertyInfo[] PlanProperties = typeof(SignalTimingPlan).GetProperties();

        /// <summary>
        /// Retrieves the signal timing plan data type with its description and fields,
        /// in the same shape as the event log and aggregation data type lists.
        /// </summary>
        /// <returns>A list with the one signal timing plan data type.</returns>
        /// <response code="200">Call completed successfully and returns the data type.</response>
        /// <response code="500">An unexpected error occurred while retrieving the data type.</response>
        [HttpGet("[Action]")]
        [ProducesResponseType(typeof(IReadOnlyList<DataTypeMeta>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public ActionResult<IReadOnlyList<DataTypeMeta>> GetDataTypes()
        {
            try
            {
                var type = typeof(SignalTimingPlan);

                return Ok(new List<DataTypeMeta>
                {
                    new()
                    {
                        Name = type.Name,
                        Description = XmlDocs.GetTypeComment(type),
                        Properties = PlanProperties
                            .Select(p => new PropertyMeta { Name = p.Name, Description = XmlDocs.GetPropertyComment(p) })
                            .ToList()
                    }
                });
            }
            catch (Exception)
            {
                return Problem(
                    title: "Unexpected error",
                    detail: "An error occurred while retrieving data types.",
                    statusCode: StatusCodes.Status500InternalServerError
                );
            }
        }
    }
}
