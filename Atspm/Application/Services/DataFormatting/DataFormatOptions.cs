#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/DataFormatOptions.cs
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

using Utah.Udot.Atspm.Extensions;

namespace Utah.Udot.Atspm.Services.DataFormatting
{
    /// <summary>
    /// Options controlling how exported data is formatted and serialized.
    /// </summary>
    public class DataFormatOptions
    {
        /// <summary>
        /// Optional output format name (e.g., <c>json</c>, <c>csv</c>). Overrides the HTTP <c>Accept</c> header when specified.
        /// </summary>
        public string? Format { get; set; }

        /// <summary>
        /// Timestamp formatting preset applied to <see cref="DateTime"/> values. Defaults to <see cref="TimestampFormat.Iso8601"/>.
        /// </summary>
        public TimestampFormat TimestampFormat { get; set; } = TimestampFormat.Iso8601;

        /// <summary>
        /// Optional property or column name casing. When omitted, each <see cref="IDataFormatter"/> uses its <see cref="IDataFormatter.DefaultCasing"/>.
        /// </summary>
        public PropertyCasing? Casing { get; set; }
    }
}
