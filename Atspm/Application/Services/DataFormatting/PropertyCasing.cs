#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/PropertyCasing.cs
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

using System.Text.Json.Serialization;

namespace Utah.Udot.Atspm.Services.DataFormatting
{
    /// <summary>
    /// Supported property and column naming conventions for exported data.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum PropertyCasing
    {
        /// <summary>
        /// PascalCase naming (e.g., <c>LocationIdentifier</c>).
        /// </summary>
        PascalCase,

        /// <summary>
        /// camelCase naming (e.g., <c>locationIdentifier</c>).
        /// </summary>
        CamelCase,

        /// <summary>
        /// snake_case naming (e.g., <c>location_identifier</c>).
        /// </summary>
        SnakeCase
    }
}
