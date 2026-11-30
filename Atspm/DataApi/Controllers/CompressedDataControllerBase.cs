#region license
// Copyright 2026 Utah Departement of Transportation
// for DataApi - Utah.Udot.ATSPM.DataApi.Controllers/CompressedDataControllerBase.cs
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

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Swashbuckle.AspNetCore.Annotations;
using System.Collections.Concurrent;
using System.Reflection;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services.DataFormatting;
using Utah.Udot.ATSPM.DataApi.Dtos;
using Utah.Udot.NetStandardToolkit.Common;

namespace Utah.Udot.ATSPM.DataApi.Controllers
{
    /// <summary>
    /// Provides a base implementation for API controllers that handle compressed polymorphic data operations.
    /// </summary>
    /// <typeparam name="T1">The compressed data wrapper type.</typeparam>
    /// <typeparam name="T2">The base model type whose derived types are exposed via <c>dataType</c>.</typeparam>
    /// <remarks>
    /// This abstract base class extends <see cref="LocationDataControllerBase{T}"/> with data type discovery
    /// and type-filtered query endpoints for compressed data tables.
    /// </remarks>
    public abstract class CompressedDataControllerBase<T1, T2>(
        ICompressedDataRepository<T1> repository,
        ILocationRepository locations,
        IDataExportService exportService,
        ILogger log)
        : LocationDataControllerBase<T1>(repository, locations, exportService, log) where T1 : CompressedDataBase where T2 : class
    {
        private readonly ICompressedDataRepository<T1> _repository = repository;

        /// <inheritdoc/>
        protected override bool IsBaseGetDataHeterogeneous => true;

        private static readonly XmlDocReader XmlDocs = new XmlDocReader(typeof(T2).Assembly);
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _propertyCache = new();
        private static PropertyInfo[] GetCachedProperties(Type t) => _propertyCache.GetOrAdd(t, x => x.GetProperties());

        /// <summary>
        /// Retrieves the available derived data types defined in the system.
        /// </summary>
        /// <returns>
        /// A list of derived type names.
        /// </returns>
        /// <response code="200">
        /// Call completed successfully and returns the list of data types.
        /// </response>
        /// <response code="500">
        /// An unexpected error occurred while retrieving data types.
        /// </response>
        [HttpGet("[Action]")]
        [ProducesResponseType(typeof(IReadOnlyList<DataTypeMeta>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public ActionResult<IReadOnlyList<DataTypeMeta>> GetDataTypes()
        {
            try
            {
                var xml = XmlDocs;
                var types = typeof(T2).ToDictionary();

                var result = types.Where(t => !t.Value.IsAbstract)
                    .Select(t =>
                    {
                        var type = t.Value;
                        var typeComment = xml.GetTypeComment(type);
                        var props = GetCachedProperties(type)
                        .Select(p => new PropertyMeta { Name = p.Name, Description = xml.GetPropertyComment(p) })
                        .ToList();

                        return new DataTypeMeta
                        {
                            Name = t.Key,
                            Description = typeComment,
                            Properties = props
                        };
                    }).ToList();

                return Ok(result);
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

        /// <summary>
        /// Streams archived data records for a specific location and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.</param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.</param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.</param>
        /// <param name="dataType">
        /// Name of the data type. Must map to a valid CLR type.</param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the stream by aborting the HTTP request.</param>
        /// <remarks>
        /// ### Response Format
        /// - Content type: <c>application/x-ndjson</c>
        /// - Each line is a JSON object representing a CompressedDataBase record.
        /// - Clients should parse line-by-line rather than expecting a JSON array.
        ///
        /// ### Example Request
        /// - GET /StreamData/1014/{dataType}?start=2024-01-01&amp;end=2024-12-31
        ///
        /// ### Example Response (NDJSON)
        /// ```
        /// {"locationId":"1014","start":"2024-01-01T00:00:00Z","end":"2024-01-01T23:59:59Z"}
        /// {"locationId":"1014","start":"2024-01-02T00:00:00Z","end":"2024-01-02T23:59:59Z"}
        /// ```
        /// </remarks>
        /// <response code="200">Data successfully streamed (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[action]/{locationIdentifier}/{dataType}")]
        [SwaggerResponse(StatusCodes.Status200OK, "Data successfully streamed", typeof(CompressedDataBase), contentTypes: new[] { "application/x-ndjson" })]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> StreamData(
            [FromRoute] string locationIdentifier,
            [FromRoute] string dataType,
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

            return await StreamNdjsonAsync(_repository.GetData(locationIdentifier, start, end, type!), cancellationToken);
        }

        /// <summary>
        /// Retrieves archived data records for a specific location and data type within a given date range.
        /// </summary>
        /// <param name="locationIdentifier">
        /// Unique identifier of the location whose data are requested.</param>
        /// <param name="start">
        /// Inclusive start date of the archive range. Must be less than or equal to <paramref name="end"/>.</param>
        /// <param name="end">
        /// Inclusive end date of the archive range. Must be greater than or equal to <paramref name="start"/>.</param>
        /// <param name="dataType">
        /// Name of the data type. Must map to a valid CLR type.</param>
        /// <param name="formatOptions">
        /// Optional formatting parameters controlling output format, timestamp format, and property/column casing.</param>
        /// <param name="cancellationToken">
        /// Token automatically provided by ASP.NET Core. Consumers can cancel the request by aborting the HTTP call.</param>
        /// <remarks>
        /// ### Response Format
        /// - Content type is selected via <c>?format=</c> or the HTTP <c>Accept</c> header (defaults to <c>application/json</c>).
        ///
        /// ### Example Request
        /// - GET /GetData/1014/{dataType}?start=2024-01-01&amp;end=2024-12-31
        /// </remarks>
        /// <response code="200">Data successfully retrieved (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [HttpGet("[action]/{locationIdentifier}/{dataType}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<IEnumerable<T1>>> GetData(
            [FromRoute] string locationIdentifier,
            [FromRoute] string dataType,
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

            return await ExportDataAsync(
                _repository.GetData(locationIdentifier, start, end, type!),
                type!,
                isHeterogeneous: false,
                filePrefix: dataType,
                locationIdentifier,
                start,
                end,
                formatOptions,
                cancellationToken,
                skipInputValidation: true,
                resolvedFormatter: formatter);
        }

        /// <summary>
        /// Retrieves the distinct days that contain data for a specific location and data type
        /// within the given date range.
        /// </summary>
        /// <remarks>
        /// This endpoint allows anonymous access and returns a JSON array of <see cref="DateOnly"/> values.
        /// Each value represents a day for which data exists. The request must specify a valid
        /// location identifier, data type, and date range. If the inputs are invalid or the location/data type
        /// cannot be resolved, an appropriate error response is returned.
        /// </remarks>
        /// <param name="locationIdentifier">
        /// The unique identifier of the location whose data is requested.
        /// </param>
        /// <param name="dataType">
        /// The name of the data type. Must map to a valid derived type of <typeparamref name="T2"/>.
        /// </param>
        /// <param name="start">
        /// The inclusive start date/time of the range. Must be less than or equal to <paramref name="end"/>.
        /// </param>
        /// <param name="end">
        /// The inclusive end date/time of the range. Must be greater than or equal to <paramref name="start"/>.
        /// </param>
        /// <response code="200">Data successfully retrieved (may be empty).</response>
        /// <response code="400">Invalid date range, malformed request, or invalid data type.</response>
        /// <response code="404">Location not found.</response>
        [AllowAnonymous]
        [HttpGet("[action]/{locationIdentifier}/{dataType}")]
        [ProducesResponseType(typeof(IEnumerable<DateOnly>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
        public async Task<ActionResult<IEnumerable<DateOnly>>> GetDaysWithData(
            [FromRoute] string locationIdentifier,
            [FromRoute] string dataType,
            [FromQuery, BindRequired] DateTime start,
            [FromQuery, BindRequired] DateTime end)
        {
            var error = await ValidateInputs(locationIdentifier, start, end);
            if (error != null) return error;

            var typeError = ValidateDataType(dataType, out var type);
            if (typeError != null) return typeError;

            var result = _repository.GetDaysWithData(locationIdentifier, type!, start, end);

            return Ok(result);
        }

        /// <summary>
        /// Validates that the requested data type maps to a known CLR type.
        /// </summary>
        /// <param name="dataType">
        /// The name of the data type requested.
        /// </param>
        /// <param name="type">
        /// When validation succeeds, contains the resolved CLR <see cref="Type"/>.
        /// </param>
        /// <returns>
        /// Returns <see cref="BadRequestObjectResult"/> if the data type is invalid,
        /// or <c>null</c> if validation succeeds.
        /// </returns>
        protected ActionResult? ValidateDataType(string dataType, out Type? type)
        {
            if (!typeof(T2).ToDictionary().TryGetValue(dataType, out type))
            {
                return CreateProblemResult(
                    StatusCodes.Status400BadRequest,
                    "Invalid data type",
                    $"The specified data type '{dataType}' is not recognized."
                );
            }

            return null;
        }
    }
}
