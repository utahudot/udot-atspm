#region license
// Copyright 2026 Utah Departement of Transportation
// for DataApi - Utah.Udot.Atspm.DataApi.CustomOperations/DataFormatterOperationFilter.cs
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

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Services.DataFormatting;
using Utah.Udot.ATSPM.DataApi.Controllers;

namespace Utah.Udot.Atspm.DataApi.CustomOperations
{
    /// <summary>
    /// Enriches OpenAPI operations with dynamically discovered <see cref="IDataFormatter"/> media types
    /// and dropdown values for <see cref="DataFormatOptions"/> query parameters.
    /// </summary>
    /// <param name="formatters">All registered <see cref="IDataFormatter"/> implementations.</param>
    public class DataFormatterOperationFilter(IEnumerable<IDataFormatter> formatters) : IOperationFilter
    {
        private readonly IReadOnlyList<IDataFormatter> _formatters = formatters.ToList();

        /// <inheritdoc/>
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            if (operation.Parameters == null || operation.Parameters.Count == 0) return;

            var formatParam = operation.Parameters.FirstOrDefault(p =>
                string.Equals(p.Name, nameof(DataFormatOptions.Format), StringComparison.OrdinalIgnoreCase));

            if (formatParam == null) return;

            var isHeterogeneous = IsHeterogeneousEndpoint(operation, context);
            var eligible = isHeterogeneous
                ? _formatters.Where(f => f.SupportsHeterogeneousTypes).ToList()
                : _formatters;

            formatParam.Name = formatParam.Name.ToCase(PropertyCasing.CamelCase);
            formatParam.Required = false;
            formatParam.Description = isHeterogeneous
                ? "Output format (defaults to json). Tabular formats such as csv and parquet require a specific dataType endpoint."
                : "Output format (overrides the HTTP Accept header; defaults to json).";
            formatParam.Schema = new OpenApiSchema
            {
                Type = "string",
                Nullable = true,
                Enum = eligible
                    .Select(f => (IOpenApiAny)new OpenApiString(f.FormatName))
                    .ToList()
            };

            ConfigureEnumParameter<TimestampFormat>(operation, nameof(DataFormatOptions.TimestampFormat), nullable: false, defaultValue: nameof(TimestampFormat.Iso8601));
            ConfigureEnumParameter<PropertyCasing>(operation, nameof(DataFormatOptions.Casing), nullable: true, defaultValue: null);

            if (operation.Responses.TryGetValue("200", out var okResponse))
            {
                OpenApiSchema? jsonSchema = null;
                if (okResponse.Content.TryGetValue("application/json", out var existingJson))
                {
                    jsonSchema = existingJson.Schema;
                }

                okResponse.Content.Clear();
                foreach (var formatter in eligible)
                {
                    var schema = string.Equals(formatter.ContentType, "application/json", StringComparison.OrdinalIgnoreCase) && jsonSchema != null
                        ? jsonSchema
                        : new OpenApiSchema { Type = "string", Format = formatter.IsFileDownload ? "binary" : null };

                    okResponse.Content[formatter.ContentType] = new OpenApiMediaType { Schema = schema };
                }
            }
        }

        private static void ConfigureEnumParameter<TEnum>(
            OpenApiOperation operation,
            string paramName,
            bool nullable,
            string? defaultValue) where TEnum : struct, Enum
        {
            var param = operation.Parameters.FirstOrDefault(p =>
                string.Equals(p.Name, paramName, StringComparison.OrdinalIgnoreCase));

            if (param == null) return;

            param.Name = param.Name.ToCase(PropertyCasing.CamelCase);
            param.Required = false;
            param.Schema = new OpenApiSchema
            {
                Type = "string",
                Nullable = nullable,
                Default = defaultValue != null ? new OpenApiString(defaultValue) : null,
                Enum = Enum.GetNames<TEnum>()
                    .Select(name => (IOpenApiAny)new OpenApiString(name))
                    .ToList()
            };
        }

        private static bool IsHeterogeneousEndpoint(OpenApiOperation operation, OperationFilterContext context)
        {
            var hasDataTypeParam = operation.Parameters.Any(p =>
                string.Equals(p.Name, "dataType", StringComparison.OrdinalIgnoreCase));

            if (hasDataTypeParam) return false;

            var type = (context.ApiDescription.ActionDescriptor as ControllerActionDescriptor)?.ControllerTypeInfo.AsType()
                ?? context.MethodInfo.DeclaringType;
            while (type != null)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(CompressedDataControllerBase<,>))
                {
                    return true;
                }

                type = type.BaseType;
            }

            return false;
        }
    }
}
