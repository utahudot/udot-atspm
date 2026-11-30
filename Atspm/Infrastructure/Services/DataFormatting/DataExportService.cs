#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DataFormatting/DataExportService.cs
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

using System.Runtime.CompilerServices;
using Utah.Udot.Atspm.Services.DataFormatting;

namespace Utah.Udot.Atspm.Infrastructure.Services.DataFormatting
{
    /// <inheritdoc cref="IDataExportService"/>
    public class DataExportService(IEnumerable<IDataFormatter> formatters) : IDataExportService
    {
        private static readonly IReadOnlyList<string> EmptyColumns = Array.Empty<string>();
        private static readonly IReadOnlyList<string> DeviceIdColumn = ["DeviceId"];

        private readonly IReadOnlyList<IDataFormatter> _formatters = formatters.ToList();

        /// <inheritdoc/>
        public IReadOnlyList<IDataFormatter> Formatters => _formatters;

        /// <inheritdoc/>
        public IDataFormatter? ResolveFormatter(
            string? requestedFormat,
            IReadOnlyList<string>? acceptedMediaTypes,
            bool isHeterogeneous)
        {
            var eligible = isHeterogeneous
                ? _formatters.Where(f => f.SupportsHeterogeneousTypes).ToList()
                : _formatters;

            if (!string.IsNullOrWhiteSpace(requestedFormat))
            {
                var trimmed = requestedFormat.Trim();
                return eligible.FirstOrDefault(f =>
                    string.Equals(f.FormatName, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(f.ContentType, trimmed, StringComparison.OrdinalIgnoreCase));
            }

            if (acceptedMediaTypes == null || acceptedMediaTypes.Count == 0)
            {
                return GetDefaultFormatter(eligible);
            }

            foreach (var raw in acceptedMediaTypes)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;

                var mediaType = raw.Split(';')[0].Trim();
                if (mediaType == "*/*")
                {
                    return GetDefaultFormatter(eligible);
                }

                var exact = eligible.FirstOrDefault(f =>
                    string.Equals(f.ContentType, mediaType, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;

                if (mediaType.EndsWith("/*", StringComparison.Ordinal))
                {
                    var prefix = mediaType[..^1];
                    var wildcard = eligible.FirstOrDefault(f =>
                        f.ContentType.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                    if (wildcard != null) return wildcard;
                }
            }

            return null;
        }

        /// <inheritdoc/>
        public Task ExportAsync<T>(
            IAsyncEnumerable<T> data,
            Type recordType,
            IDataFormatter formatter,
            Stream output,
            DataFormatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var effectiveOptions = options ?? new DataFormatOptions();

            if (formatter.FlattensCompressedData && typeof(CompressedDataBase).IsAssignableFrom(typeof(T)))
            {
                var extraColumns = typeof(CompressedEventLogBase).IsAssignableFrom(typeof(T))
                    ? DeviceIdColumn
                    : EmptyColumns;

                return formatter.WriteAsync(
                    FlattenCompressedBatchesAsync(data, cancellationToken),
                    recordType,
                    extraColumns,
                    output,
                    effectiveOptions,
                    cancellationToken);
            }

            return formatter.WriteAsync(
                WrapRecordsAsync(data, cancellationToken),
                recordType,
                EmptyColumns,
                output,
                effectiveOptions,
                cancellationToken);
        }

        private static IDataFormatter? GetDefaultFormatter(IReadOnlyList<IDataFormatter> eligible)
        {
            return eligible.FirstOrDefault(f => string.Equals(f.FormatName, "json", StringComparison.OrdinalIgnoreCase))
                ?? eligible.FirstOrDefault();
        }

        private static async IAsyncEnumerable<DataExportRecord> WrapRecordsAsync<T>(
            IAsyncEnumerable<T> data,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var item in data.WithCancellation(cancellationToken))
            {
                if (item != null)
                {
                    yield return new DataExportRecord(item);
                }
            }
        }

        private static async IAsyncEnumerable<DataExportRecord> FlattenCompressedBatchesAsync<T>(
            IAsyncEnumerable<T> data,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var batch in data.WithCancellation(cancellationToken))
            {
                if (batch is not CompressedDataBase compressed) continue;

                IReadOnlyList<KeyValuePair<string, object?>>? extra = compressed is CompressedEventLogBase eventBatch
                    ? [new KeyValuePair<string, object?>("DeviceId", eventBatch.DeviceId)]
                    : null;

                var items = compressed.Data;
                if (items == null) continue;

                foreach (var item in items)
                {
                    if (item != null)
                    {
                        yield return new DataExportRecord(item, extra);
                    }
                }
            }
        }
    }
}
