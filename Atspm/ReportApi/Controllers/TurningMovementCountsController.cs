#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.Controllers/TurningMovementCountsController.cs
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
using Utah.Udot.Atspm.Business.TurningMovementCounts;
using Utah.Udot.Atspm.ReportApi.ReportServices;

namespace Utah.Udot.Atspm.ReportApi.Controllers
{
    /// <summary>
    /// Turning movement count report controller
    /// </summary>
    [ApiVersion(1.0)]
    public class TurningMovementCountsController : ReportExceptionControllerBase<TurningMovementCountsOptions, TurningMovementCountsResult>
    {
        /// <summary>
        /// Indicates whether device-based TMC report sources are enabled. Uses the standard
        /// configuration providers: Features:TmcDeviceSources in configuration, or
        /// Features__TmcDeviceSources as an environment variable. Defaults to false when absent.
        /// The default ATSPM/Indiana report source and scheduled device logging are unaffected.
        /// </summary>
        [Microsoft.AspNetCore.Mvc.HttpGet("deviceSourcesEnabled")]
        public bool DeviceSourcesEnabled([Microsoft.AspNetCore.Mvc.FromServices] IConfiguration configuration) => configuration.GetValue<bool>("Features:TmcDeviceSources");

        /// <summary>Lists registered device count decoders and their lane evidence capabilities.</summary>
        [Microsoft.AspNetCore.Mvc.HttpGet("decoders")]
        public IEnumerable<TmcDecoderInfo> Decoders([Microsoft.AspNetCore.Mvc.FromServices] IEnumerable<ITurningMovementCountDecoder> decoders) =>
            decoders.Select(decoder => new TmcDecoderInfo(decoder.GetType().Name, decoder.SupportsLaneReconciliation))
                .Distinct().OrderBy(decoder => decoder.Name, StringComparer.Ordinal);

        /// <summary>Lists active devices and their configured lane and zone capabilities for a location version.</summary>
        [Microsoft.AspNetCore.Mvc.HttpGet("laneCapabilities/{locationId:int}")]
        public IReadOnlyList<TmcCountSourceResolver.LaneDeviceCapability> LaneCapabilities(int locationId,
            [Microsoft.AspNetCore.Mvc.FromServices] TmcCountSourceResolver resolver,
            [Microsoft.AspNetCore.Mvc.FromServices] IEnumerable<IDeviceZoneProvider> zoneProviders) =>
            resolver.GetLaneCapabilities(locationId, zoneProviders);

        /// <inheritdoc/>
        public TurningMovementCountsController(IReportService<TurningMovementCountsOptions, TurningMovementCountsResult> reportService, ILogger<TurningMovementCountsController> logger) : base(reportService, logger) { }

        /// <summary>A registered TMC decoder's configuration name and lane evidence support.</summary>
        /// <param name="Name">The class name stored in the device configuration.</param>
        /// <param name="SupportsLaneReconciliation">Whether the decoder can return lane evidence.</param>
        public record TmcDecoderInfo(string Name, bool SupportsLaneReconciliation);
    }
}
