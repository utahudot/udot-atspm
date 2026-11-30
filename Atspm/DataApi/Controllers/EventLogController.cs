#region license
// Copyright 2026 Utah Departement of Transportation
// for DataApi - Utah.Udot.Atspm.DataApi.Controllers/EventLogController.cs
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
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Swashbuckle.AspNetCore.Annotations;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services.DataFormatting;
using Utah.Udot.ATSPM.DataApi.Controllers;

namespace Utah.Udot.Atspm.DataApi.Controllers
{
    /// <summary>
    /// Event log controller
    /// for querying raw device log data
    /// </summary>
    [ApiVersion("1.0")]
    public class EventLogController(
        IEventLogRepository repository,
        ILocationRepository locations,
        IDeviceRepository devices,
        IDataExportService exportService,
        ILogger<EventLogController> log)
        : CompressedDataControllerBase<CompressedEventLogBase, EventLogModelBase>(repository, locations, exportService, log)
    {
        private readonly IEventLogRepository _repository = repository;
        private readonly IDeviceRepository _devices = devices;

        /// <summary>
        /// Streams archived data records for a specific location, device, and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.
        /// </param>
        /// <param name="deviceId">
        /// Unique identifier of the device whose data are requested.
        /// </param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.
        /// </param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.
        /// </param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the stream by aborting the HTTP request.
        /// </param>
        /// <remarks>
        /// ### Response Format
        /// - Content type: <c>application/x-ndjson</c>
        /// - Each line is a JSON object representing a <see cref="CompressedEventLogBase"/> record.
        /// - Clients should parse line-by-line rather than expecting a JSON array.
        ///
        /// ### Example Request
        /// - GET /StreamData/1014/42?start=2024-01-01&amp;end=2024-12-31
        /// </remarks>
        /// <response code="200">Data successfully streamed (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[Action]/{locationIdentifier}/{deviceId:int}")]
        [SwaggerResponse(StatusCodes.Status200OK, "Data successfully streamed", typeof(CompressedDataBase), contentTypes: new[] { "application/x-ndjson" })]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> StreamData(
            [FromRoute] string locationIdentifier,
            [FromRoute] int deviceId,
            [FromQuery, BindRequired] DateTime start,
            [FromQuery, BindRequired] DateTime end,
            CancellationToken cancellationToken)
        {
            var acceptError = ValidateNdjsonAcceptHeader();
            if (acceptError != null) return acceptError;

            var error = await ValidateInputs(locationIdentifier, start, end);
            if (error != null) return error;

            if (!await _devices.DeviceExists(deviceId))
                return CreateProblemResult(StatusCodes.Status404NotFound, "Device not found", $"No device id '{deviceId}' exists.");

            return await StreamNdjsonAsync(_repository.GetData(locationIdentifier, start, end, deviceId), cancellationToken);
        }

        /// <summary>
        /// Retrieves archived data records for a specific location, device, and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.
        /// </param>
        /// <param name="deviceId">
        /// Unique identifier of the device whose data are requested.
        /// </param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.
        /// </param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.
        /// </param>
        /// <param name="formatOptions">
        /// Optional formatting parameters controlling output format, timestamp format, and property/column casing.
        /// </param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the request by aborting the HTTP call.
        /// </param>
        /// <remarks>
        /// ### Response Format
        /// - Content type is selected via <c>?format=</c> or the HTTP <c>Accept</c> header (defaults to <c>application/json</c>).
        /// </remarks>
        /// <response code="200">Data successfully retrieved (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[Action]/{locationIdentifier}/{deviceId:int}")]
        [ProducesResponseType(typeof(IEnumerable<CompressedEventLogBase>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<IEnumerable<CompressedEventLogBase>>> GetData(
            [FromRoute] string locationIdentifier,
            [FromRoute] int deviceId,
            [FromQuery, BindRequired] DateTime start,
            [FromQuery, BindRequired] DateTime end,
            [FromQuery] DataFormatOptions formatOptions,
            CancellationToken cancellationToken)
        {
            var formatter = ResolveFormatter(formatOptions, isHeterogeneous: true);
            if (formatter == null) return StatusCode(StatusCodes.Status406NotAcceptable);

            var error = await ValidateInputs(locationIdentifier, start, end);
            if (error != null) return error;

            if (!await _devices.DeviceExists(deviceId))
                return CreateProblemResult(StatusCodes.Status404NotFound, "Device not found", $"No device id '{deviceId}' exists.");

            return await ExportDataAsync(
                _repository.GetData(locationIdentifier, start, end, deviceId),
                typeof(CompressedEventLogBase),
                isHeterogeneous: true,
                filePrefix: $"EventLog_{deviceId}",
                locationIdentifier,
                start,
                end,
                formatOptions,
                cancellationToken,
                skipInputValidation: true,
                resolvedFormatter: formatter);
        }

        /// <summary>
        /// Streams archived data records for a specific location, device, and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.
        /// </param>
        /// <param name="deviceId">
        /// Unique identifier of the device whose data are requested.
        /// </param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.
        /// </param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.
        /// </param>
        /// <param name="dataType">
        /// Name of the data type. Must map to a valid CLR type.
        /// </param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the stream by aborting the HTTP request.
        /// </param>
        /// <remarks>
        /// ### Response Format
        /// - Content type: <c>application/x-ndjson</c>
        /// - Each line is a JSON object representing a <see cref="CompressedEventLogBase"/> record.
        /// - Clients should parse line-by-line rather than expecting a JSON array.
        ///
        /// ### Example Request
        /// - GET /StreamData/1014/{dataType}/42?start=2024-01-01&amp;end=2024-12-31
        /// </remarks>
        /// <response code="200">Data successfully streamed (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[action]/{locationIdentifier}/{dataType}/{deviceId:int}")]
        [SwaggerResponse(StatusCodes.Status200OK, "Data successfully streamed", typeof(CompressedDataBase), contentTypes: new[] { "application/x-ndjson" })]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> StreamData(
            [FromRoute] string locationIdentifier,
            [FromRoute] string dataType,
            [FromRoute] int deviceId,
            [FromQuery, BindRequired] DateTime start,
            [FromQuery, BindRequired] DateTime end,
            CancellationToken cancellationToken)
        {
            var acceptError = ValidateNdjsonAcceptHeader();
            if (acceptError != null) return acceptError;

            var error = await ValidateInputs(locationIdentifier, start, end);
            if (error != null) return error;

            var typeError = ValidateDataType(dataType, out var type);
            if (typeError != null) return typeError;

            if (!await _devices.DeviceExists(deviceId))
                return CreateProblemResult(StatusCodes.Status404NotFound, "Device not found", $"No device id '{deviceId}' exists.");

            return await StreamNdjsonAsync(_repository.GetData(locationIdentifier, start, end, type!, deviceId), cancellationToken);
        }

        /// <summary>
        /// Retrieves archived data records for a specific location, device, and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.
        /// </param>
        /// <param name="deviceId">
        /// Unique identifier of the device whose data are requested.
        /// </param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.
        /// </param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.
        /// </param>
        /// <param name="dataType">
        /// Name of the data type. Must map to a valid CLR type.
        /// </param>
        /// <param name="formatOptions">
        /// Optional formatting parameters controlling output format, timestamp format, and property/column casing.
        /// </param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the request by aborting the HTTP call.
        /// </param>
        /// <remarks>
        /// ### Response Format
        /// - Content type is selected via <c>?format=</c> or the HTTP <c>Accept</c> header (defaults to <c>application/json</c>).
        /// </remarks>
        /// <response code="200">Data successfully retrieved (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[action]/{locationIdentifier}/{dataType}/{deviceId:int}")]
        [ProducesResponseType(typeof(IEnumerable<CompressedEventLogBase>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<IEnumerable<CompressedEventLogBase>>> GetData(
            [FromRoute] string locationIdentifier,
            [FromRoute] string dataType,
            [FromRoute] int deviceId,
            [FromQuery, BindRequired] DateTime start,
            [FromQuery, BindRequired] DateTime end,
            [FromQuery] DataFormatOptions formatOptions,
            CancellationToken cancellationToken)
        {
            var formatter = ResolveFormatter(formatOptions, isHeterogeneous: false);
            if (formatter == null) return StatusCode(StatusCodes.Status406NotAcceptable);

            var error = await ValidateInputs(locationIdentifier, start, end);
            if (error != null) return error;

            var typeError = ValidateDataType(dataType, out var type);
            if (typeError != null) return typeError;

            if (!await _devices.DeviceExists(deviceId))
                return CreateProblemResult(StatusCodes.Status404NotFound, "Device not found", $"No device id '{deviceId}' exists.");

            return await ExportDataAsync(
                _repository.GetData(locationIdentifier, start, end, type!, deviceId),
                type!,
                isHeterogeneous: false,
                filePrefix: $"{dataType}_{deviceId}",
                locationIdentifier,
                start,
                end,
                formatOptions,
                cancellationToken,
                skipInputValidation: true,
                resolvedFormatter: formatter);
        }
    }
}
