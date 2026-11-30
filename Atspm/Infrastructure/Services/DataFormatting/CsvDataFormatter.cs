#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DataFormatting/CsvDataFormatter.cs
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

using System.Collections.Concurrent;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Utah.Udot.Atspm.Services.DataFormatting;

namespace Utah.Udot.Atspm.Infrastructure.Services.DataFormatting
{
    /// <summary>
    /// Streams homogeneous records as RFC 4180 CSV (<c>text/csv</c>) using cached compiled property accessors.
    /// </summary>
    public class CsvDataFormatter : IDataFormatter
    {
        private sealed record PropertyAccessor(string Name, Func<object, object?> Getter);

        private static readonly ConcurrentDictionary<Type, PropertyAccessor[]> AccessorCache = new();

        /// <inheritdoc/>
        public string FormatName => "csv";

        /// <inheritdoc/>
        public string ContentType => "text/csv";

        /// <inheritdoc/>
        public string FileExtension => ".csv";

        /// <inheritdoc/>
        public bool SupportsHeterogeneousTypes => false;

        /// <inheritdoc/>
        public bool FlattensCompressedData => true;

        /// <inheritdoc/>
        public bool IsFileDownload => true;

        /// <inheritdoc/>
        public PropertyCasing DefaultCasing => PropertyCasing.PascalCase;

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
            var accessors = AccessorCache.GetOrAdd(recordType, BuildAccessors);

            await using var writer = new StreamWriter(output, new UTF8Encoding(false), bufferSize: 16384, leaveOpen: true);

            var headers = new List<string>(extraColumnNames.Count + accessors.Length);
            foreach (var extra in extraColumnNames)
            {
                headers.Add(EscapeCsvField(DataFormattingHelpers.FormatPropertyName(extra, casing)));
            }
            foreach (var accessor in accessors)
            {
                headers.Add(EscapeCsvField(DataFormattingHelpers.FormatPropertyName(accessor.Name, casing)));
            }

            await writer.WriteLineAsync(string.Join(",", headers).AsMemory(), cancellationToken);

            var rowBuffer = new StringBuilder(256);

            await foreach (var entry in records.WithCancellation(cancellationToken))
            {
                rowBuffer.Clear();
                var isFirst = true;

                if (extraColumnNames.Count > 0)
                {
                    for (var i = 0; i < extraColumnNames.Count; i++)
                    {
                        if (!isFirst) rowBuffer.Append(',');
                        isFirst = false;

                        object? extraVal = null;
                        if (entry.ExtraColumns != null && i < entry.ExtraColumns.Count)
                        {
                            extraVal = entry.ExtraColumns[i].Value;
                        }

                        rowBuffer.Append(FormatCsvValue(extraVal, effectiveOptions.TimestampFormat));
                    }
                }

                for (var i = 0; i < accessors.Length; i++)
                {
                    if (!isFirst) rowBuffer.Append(',');
                    isFirst = false;

                    var val = accessors[i].Getter(entry.Record);
                    rowBuffer.Append(FormatCsvValue(val, effectiveOptions.TimestampFormat));
                }

                await writer.WriteLineAsync(rowBuffer.ToString().AsMemory(), cancellationToken);
            }

            await writer.FlushAsync(cancellationToken);
        }

        private static PropertyAccessor[] BuildAccessors(Type type)
        {
            var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .ToArray();

            var result = new PropertyAccessor[props.Length];
            for (var i = 0; i < props.Length; i++)
            {
                var prop = props[i];
                var instanceParam = Expression.Parameter(typeof(object), "instance");
                var castInstance = Expression.Convert(instanceParam, type);
                var propAccess = Expression.Property(castInstance, prop);
                var castResult = Expression.Convert(propAccess, typeof(object));
                var lambda = Expression.Lambda<Func<object, object?>>(castResult, instanceParam).Compile();

                result[i] = new PropertyAccessor(prop.Name, lambda);
            }

            return result;
        }

        private static string FormatCsvValue(object? value, TimestampFormat timestampFormat)
        {
            if (value == null) return string.Empty;

            if (value is DateTime dt)
            {
                return DataFormattingHelpers.FormatTimestamp(dt, timestampFormat);
            }

            if (value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal or bool)
            {
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            }

            var str = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return EscapeCsvField(SanitizeFormulaPrefix(str));
        }

        private static string SanitizeFormulaPrefix(string value)
        {
            if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            {
                return "'" + value;
            }

            return value;
        }

        private static string EscapeCsvField(string value)
        {
            if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            {
                return $"\"{value.Replace("\"", "\"\"")}\"";
            }

            return value;
        }
    }
}
