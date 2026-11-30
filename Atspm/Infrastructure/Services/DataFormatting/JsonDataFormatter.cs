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
            NamingStrategy = DataFormattingHelpers.CreateNamingStrategy(PropertyCasing.PascalCase)
        };

        private static readonly IContractResolver CamelResolver = new DefaultContractResolver
        {
            NamingStrategy = DataFormattingHelpers.CreateNamingStrategy(PropertyCasing.CamelCase)
        };

        private static readonly IContractResolver SnakeResolver = new DefaultContractResolver
        {
            NamingStrategy = DataFormattingHelpers.CreateNamingStrategy(PropertyCasing.SnakeCase)
        };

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
            IAsyncEnumerable<DataExportRecord> records,
            Type recordType,
            IReadOnlyList<string> extraColumnNames,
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

            await foreach (var entry in records.WithCancellation(cancellationToken))
            {
                if (!isFirst)
                {
                    await streamWriter.WriteAsync(',');
                }

                isFirst = false;
                var json = JsonConvert.SerializeObject(entry.Record, settings);
                await streamWriter.WriteAsync(json.AsMemory(), cancellationToken);
            }

            await streamWriter.WriteAsync(']');
            await streamWriter.FlushAsync(cancellationToken);
        }
    }
}
