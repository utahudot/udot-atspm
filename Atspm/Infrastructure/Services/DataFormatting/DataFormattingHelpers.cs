#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DataFormatting/DataFormattingHelpers.cs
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

using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using System.Globalization;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Services.DataFormatting;

namespace Utah.Udot.Atspm.Infrastructure.Services.DataFormatting
{
    /// <summary>
    /// Shared formatting utilities for property naming and timestamp conversion across <see cref="IDataFormatter"/> implementations.
    /// </summary>
    public static class DataFormattingHelpers
    {
        /// <summary>
        /// Converts a CLR property name into the requested <see cref="PropertyCasing"/>.
        /// </summary>
        /// <param name="name">The original CLR property name.</param>
        /// <param name="casing">Target naming convention.</param>
        /// <returns>The formatted property or column name.</returns>
        public static string FormatPropertyName(string name, PropertyCasing casing)
        {
            if (string.IsNullOrEmpty(name)) return name;

            return casing switch
            {
                PropertyCasing.PascalCase => name.ToPascalCase(),
                PropertyCasing.CamelCase => name.ToCamelCase(),
                PropertyCasing.SnakeCase => name.ToSnakeCase(),
                _ => name
            };
        }

        /// <summary>
        /// Creates a Newtonsoft.Json <see cref="NamingStrategy"/> matching <paramref name="casing"/>.
        /// </summary>
        /// <param name="casing">Target naming convention.</param>
        /// <returns>A configured <see cref="NamingStrategy"/>.</returns>
        public static NamingStrategy CreateNamingStrategy(PropertyCasing casing)
        {
            return casing switch
            {
                PropertyCasing.CamelCase => new CamelCaseNamingStrategy(),
                PropertyCasing.SnakeCase => new SnakeCaseNamingStrategy(),
                _ => new DefaultNamingStrategy()
            };
        }

        /// <summary>
        /// Formats a <see cref="DateTime"/> value according to <paramref name="format"/>.
        /// </summary>
        /// <param name="value">The timestamp to format.</param>
        /// <param name="format">The target timestamp preset.</param>
        /// <returns>The formatted string representation.</returns>
        public static string FormatTimestamp(DateTime value, TimestampFormat format)
        {
            return format switch
            {
                TimestampFormat.Iso8601 => value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
                TimestampFormat.Iso8601HighRes => value.ToString("yyyy-MM-ddTHH:mm:ss.ffffff", CultureInfo.InvariantCulture),
                TimestampFormat.Sql => value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                TimestampFormat.Excel => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                TimestampFormat.UnixSeconds => value.ToUnixSeconds().ToString(CultureInfo.InvariantCulture),
                TimestampFormat.UnixMilliseconds => value.ToUnixMilliseconds().ToString(CultureInfo.InvariantCulture),
                _ => value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)
            };
        }
    }

    /// <summary>
    /// Newtonsoft.Json converter that formats <see cref="DateTime"/> values using a <see cref="TimestampFormat"/> preset.
    /// </summary>
    /// <param name="format">The timestamp format preset to apply.</param>
    public sealed class TimestampFormatJsonConverter(TimestampFormat format) : JsonConverter
    {
        private readonly TimestampFormat _format = format;

        /// <inheritdoc/>
        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(DateTime) || objectType == typeof(DateTime?);
        }

        /// <inheritdoc/>
        public override bool CanRead => false;

        /// <inheritdoc/>
        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            if (value is not DateTime dt)
            {
                writer.WriteNull();
                return;
            }

            switch (_format)
            {
                case TimestampFormat.UnixSeconds:
                    writer.WriteValue(dt.ToUnixSeconds());
                    break;
                case TimestampFormat.UnixMilliseconds:
                    writer.WriteValue(dt.ToUnixMilliseconds());
                    break;
                default:
                    writer.WriteValue(DataFormattingHelpers.FormatTimestamp(dt, _format));
                    break;
            }
        }
    }
}
