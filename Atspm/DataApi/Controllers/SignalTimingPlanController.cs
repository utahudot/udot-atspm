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
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services.DataFormatting;
using Utah.Udot.ATSPM.DataApi.Controllers;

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
    }
}
