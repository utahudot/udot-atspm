#region license
// Copyright 2026 Utah Departement of Transportation
// for Data - Utah.Udot.Atspm.Data.Utility/NormalizedStringListToJsonValueConverter.cs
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

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Newtonsoft.Json;
using System.Globalization;

namespace Utah.Udot.Atspm.Data.Utility
{
    /// <summary>
    /// Converts a <see cref="List{T}"/> of <see cref="string"/> values to a normalized JSON array string and back.
    /// Entries are trimmed, deduplicated case-insensitively, and sorted numerically first then ordinally on write.
    /// </summary>
    public class NormalizedStringListToJsonValueConverter : ValueConverter<List<string>, string>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="NormalizedStringListToJsonValueConverter"/>.
        /// </summary>
        public NormalizedStringListToJsonValueConverter() : base(
            v => Serialize(v),
            v => Deserialize(v))
        { }

        private static string Serialize(List<string>? values) => JsonConvert.SerializeObject(Normalize(values));

        /// <summary>
        /// Applies the persisted identifier rules to a list in memory.
        /// </summary>
        public static List<string> Normalize(IEnumerable<string>? values)
        {
            return (values ?? [])
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ? 0 : 1)
                .ThenBy(v => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numericValue) ? numericValue : int.MaxValue)
                .ThenBy(v => v, StringComparer.OrdinalIgnoreCase)
                .ThenBy(v => v, StringComparer.Ordinal)
                .ToList();
        }

        private static List<string> Deserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            try
            {
                return JsonConvert.DeserializeObject<List<string>>(json) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }
}
