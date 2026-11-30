#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DataFormatting/JsonDataFormatter.cs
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
using System.Text;
using Utah.Udot.Atspm.Services.DataFormatting;

namespace Utah.Udot.Atspm.Infrastructure.Services.DataFormatting
{
    /// <summary>
    /// Streams records as a JSON array (<c>application/json</c>) while preserving compressed wrapper structures for backward compatibility.
    /// </summary>
    public class JsonDataFormatter : IDataFormatter
    {
        private static readonly IContractResolver PascalResolver = new DefaultContractResolver
        {
            NamingStrategy = CreateNamingStrategy(PropertyCasing.PascalCase)
        };

        private static readonly IContractResolver CamelResolver = new DefaultContractResolver
        {
            NamingStrategy = CreateNamingStrategy(PropertyCasing.CamelCase)
        };

        private static readonly IContractResolver SnakeResolver = new DefaultContractResolver
        {
            NamingStrategy = CreateNamingStrategy(PropertyCasing.SnakeCase)
        };

        private static NamingStrategy CreateNamingStrategy(PropertyCasing casing)
        {
            return casing switch
            {
                PropertyCasing.CamelCase => new CamelCaseNamingStrategy(),
                PropertyCasing.SnakeCase => new SnakeCaseNamingStrategy(),
                _ => new DefaultNamingStrategy()
            };
        }

        /// <inheritdoc/>
        public string FormatName => "json";

        /// <inheritdoc/>
        public string ContentType => "application/json";

        /// <inheritdoc/>
        public string FileExtension => ".json";

        /// <inheritdoc/>
        public bool SupportsHeterogeneousTypes => true;

        /// <inheritdoc/>
        public bool FlattensCompressedData => false;

        /// <inheritdoc/>
        public bool IsFileDownload => false;

        /// <inheritdoc/>
        public PropertyCasing DefaultCasing => PropertyCasing.CamelCase;

        /// <inheritdoc/>
        public async Task WriteAsync(
            IAsyncEnumerable<object> records,
            Type recordType,
            Stream output,
            DataFormatOptions options,
            CancellationToken cancellationToken = default)
        {
            var effectiveOptions = options ?? new DataFormatOptions();
            var casing = effectiveOptions.Casing ?? DefaultCasing;

            var settings = new JsonSerializerSettings
            {
                ContractResolver = casing switch
                {
                    PropertyCasing.CamelCase => CamelResolver,
                    PropertyCasing.SnakeCase => SnakeResolver,
                    _ => PascalResolver
                }
            };
            settings.Converters.Add(new TimestampFormatJsonConverter(effectiveOptions.TimestampFormat));

            await using var streamWriter = new StreamWriter(output, new UTF8Encoding(false), bufferSize: 16384, leaveOpen: true);

            await streamWriter.WriteAsync('[');
            var isFirst = true;

            await foreach (var record in records.WithCancellation(cancellationToken))
            {
                if (!isFirst)
                {
                    await streamWriter.WriteAsync(',');
                }

                isFirst = false;
                var json = JsonConvert.SerializeObject(record, settings);
                await streamWriter.WriteAsync(json.AsMemory(), cancellationToken);
            }

            await streamWriter.WriteAsync(']');
            await streamWriter.FlushAsync(cancellationToken);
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
                    writer.WriteValue(dt.FormatTimestamp(_format));
                    break;
            }
        }
    }
}
