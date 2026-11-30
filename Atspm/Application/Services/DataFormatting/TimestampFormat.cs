#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/TimestampFormat.cs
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
    /// Supported timestamp formatting presets for exported data.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TimestampFormat
    {
        /// <summary>
        /// ISO 8601 format with millisecond precision (<c>yyyy-MM-ddTHH:mm:ss.fff</c>).
        /// </summary>
        Iso8601,

        /// <summary>
        /// ISO 8601 format with microsecond precision (<c>yyyy-MM-ddTHH:mm:ss.ffffff</c>).
        /// </summary>
        Iso8601HighRes,

        /// <summary>
        /// SQL-friendly space-separated format with millisecond precision (<c>yyyy-MM-dd HH:mm:ss.fff</c>).
        /// </summary>
        Sql,

        /// <summary>
        /// Excel-friendly space-separated format with second precision (<c>yyyy-MM-dd HH:mm:ss</c>).
        /// </summary>
        Excel,

        /// <summary>
        /// Unix epoch timestamp in whole seconds.
        /// </summary>
        UnixSeconds,

        /// <summary>
        /// Unix epoch timestamp in milliseconds.
        /// </summary>
        UnixMilliseconds
    }
}
