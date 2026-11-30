#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DataFormatting/ParquetDataFormatter.cs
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

using Parquet;
using Parquet.Data;
using Parquet.Schema;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Utah.Udot.Atspm.Services.DataFormatting;

namespace Utah.Udot.Atspm.Infrastructure.Services.DataFormatting
{
    /// <summary>
    /// Streams homogeneous records as Apache Parquet (<c>application/vnd.apache.parquet</c>)
    /// using Snappy compression, bounded row-group batching, and cached compiled property accessors.
    /// </summary>
    public class ParquetDataFormatter : IDataFormatter
    {
        private const int DefaultRowGroupSize = 50_000;

        private sealed record PropertyMeta(
            string Name,
            Type PropertyType,
            Type UnderlyingType,
            bool IsNullable,
            Func<object, object?> Getter);

        private sealed record ResolvedColumn(
            DataField Field,
            Type ArrayElementType,
            Func<object, object?> Getter,
            Func<object?, object?>? ValueConverter);

        private static readonly ConcurrentDictionary<Type, PropertyMeta[]> PropertyCache = new();

        private static readonly HashSet<Type> NativeParquetTypes =
        [
            typeof(string),
            typeof(bool),
            typeof(byte),
            typeof(sbyte),
            typeof(short),
            typeof(ushort),
            typeof(int),
            typeof(uint),
            typeof(long),
            typeof(ulong),
            typeof(float),
            typeof(double),
            typeof(decimal),
            typeof(Guid),
            typeof(DateTimeOffset),
            typeof(DateOnly),
            typeof(TimeSpan),
            typeof(byte[])
        ];

        /// <summary>
        /// Maximum number of rows buffered per Parquet row group. Defaults to 50,000.
        /// </summary>
        public int RowGroupSize { get; init; } = DefaultRowGroupSize;

        /// <inheritdoc/>
        public string FormatName => "parquet";

        /// <inheritdoc/>
        public string ContentType => "application/vnd.apache.parquet";

        /// <inheritdoc/>
        public string FileExtension => ".parquet";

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
            IAsyncEnumerable<object> records,
            Type recordType,
            Stream output,
            DataFormatOptions options,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(records);
            ArgumentNullException.ThrowIfNull(recordType);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(RowGroupSize);

            cancellationToken.ThrowIfCancellationRequested();

            var effectiveOptions = options ?? new DataFormatOptions();
            var casing = effectiveOptions.Casing ?? DefaultCasing;
            var properties = PropertyCache.GetOrAdd(recordType, BuildPropertyMetadata);
            var columns = BuildResolvedColumns(properties, casing, effectiveOptions.TimestampFormat);
            var schema = new ParquetSchema(columns.Select(c => (Field)c.Field).ToArray());

            using var guardedStream = new NonClosingWriteStream(output);
            await using (var writer = await ParquetWriter.CreateAsync(schema, guardedStream, cancellationToken: cancellationToken))
            {
                writer.CompressionMethod = CompressionMethod.Snappy;

                var batch = new List<object>(Math.Min(RowGroupSize, 1024));

                await foreach (var record in records.WithCancellation(cancellationToken))
                {
                    batch.Add(record);

                    if (batch.Count >= RowGroupSize)
                    {
                        await WriteRowGroupAsync(writer, columns, batch, cancellationToken);
                        await output.FlushAsync(cancellationToken);
                        batch.Clear();
                    }
                }

                if (batch.Count > 0)
                {
                    await WriteRowGroupAsync(writer, columns, batch, cancellationToken);
                    await output.FlushAsync(cancellationToken);
                    batch.Clear();
                }
            }

            await output.FlushAsync(cancellationToken);
        }

        private static async Task WriteRowGroupAsync(
            ParquetWriter writer,
            ResolvedColumn[] columns,
            List<object> batch,
            CancellationToken cancellationToken)
        {
            using var groupWriter = writer.CreateRowGroup();

            foreach (var column in columns)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var values = Array.CreateInstance(column.ArrayElementType, batch.Count);

                for (var i = 0; i < batch.Count; i++)
                {
                    var raw = column.Getter(batch[i]);
                    var converted = column.ValueConverter != null ? column.ValueConverter(raw) : raw;
                    values.SetValue(converted, i);
                }

                var dataColumn = new DataColumn(column.Field, values);
                await groupWriter.WriteColumnAsync(dataColumn, cancellationToken);
            }
        }

        private static PropertyMeta[] BuildPropertyMetadata(Type type)
        {
            var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .ToArray();

            var result = new PropertyMeta[props.Length];
            for (var i = 0; i < props.Length; i++)
            {
                var prop = props[i];
                var instanceParam = Expression.Parameter(typeof(object), "instance");
                var castInstance = Expression.Convert(instanceParam, type);
                var propAccess = Expression.Property(castInstance, prop);
                var castResult = Expression.Convert(propAccess, typeof(object));
                var lambda = Expression.Lambda<Func<object, object?>>(castResult, instanceParam).Compile();

                var underlying = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                var isNullable = !prop.PropertyType.IsValueType || Nullable.GetUnderlyingType(prop.PropertyType) != null;

                result[i] = new PropertyMeta(prop.Name, prop.PropertyType, underlying, isNullable, lambda);
            }

            return result;
        }

        private static ResolvedColumn[] BuildResolvedColumns(
            PropertyMeta[] properties,
            PropertyCasing casing,
            TimestampFormat timestampFormat)
        {
            var result = new ResolvedColumn[properties.Length];

            for (var i = 0; i < properties.Length; i++)
            {
                var prop = properties[i];
                var columnName = prop.Name.ToCase(casing);

                if (prop.UnderlyingType == typeof(DateTime))
                {
                    result[i] = BuildDateTimeColumn(columnName, prop, timestampFormat);
                    continue;
                }

                if (NativeParquetTypes.Contains(prop.UnderlyingType))
                {
                    var field = new DataField(columnName, prop.PropertyType);
                    result[i] = new ResolvedColumn(field, prop.PropertyType, prop.Getter, null);
                    continue;
                }

                var fallbackField = new DataField<string>(columnName);
                result[i] = new ResolvedColumn(
                    fallbackField,
                    typeof(string),
                    prop.Getter,
                    static v => v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture));
            }

            return result;
        }

        private static ResolvedColumn BuildDateTimeColumn(
            string columnName,
            PropertyMeta prop,
            TimestampFormat timestampFormat)
        {
            if (timestampFormat == TimestampFormat.UnixSeconds)
            {
                var targetType = prop.IsNullable ? typeof(long?) : typeof(long);
                return new ResolvedColumn(
                    new DataField(columnName, targetType),
                    targetType,
                    prop.Getter,
                    static v => v is DateTime dt ? dt.ToUnixSeconds() : null);
            }

            if (timestampFormat == TimestampFormat.UnixMilliseconds)
            {
                var targetType = prop.IsNullable ? typeof(long?) : typeof(long);
                return new ResolvedColumn(
                    new DataField(columnName, targetType),
                    targetType,
                    prop.Getter,
                    static v => v is DateTime dt ? dt.ToUnixMilliseconds() : null);
            }

            var nativeType = prop.IsNullable ? typeof(DateTime?) : typeof(DateTime);
            return new ResolvedColumn(
                new DataField(columnName, nativeType),
                nativeType,
                prop.Getter,
                static v => v is DateTime dt ? NormalizeDateTime(dt) : null);
        }

        private static DateTime NormalizeDateTime(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : value;
        }

        private sealed class NonClosingWriteStream(Stream inner) : Stream
        {
            private readonly Stream _inner = inner;
            private long _position = inner.CanSeek ? inner.Position : 0;

            public override bool CanRead => false;

            public override bool CanSeek => false;

            public override bool CanWrite => _inner.CanWrite;

            public override long Length => _inner.CanSeek ? _inner.Length : _position;

            public override long Position
            {
                get => _inner.CanSeek ? _inner.Position : _position;
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
            }

            public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count)
            {
                _inner.Write(buffer, offset, count);
                _position += count;
            }

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                _inner.Write(buffer);
                _position += buffer.Length;
            }

            public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                await _inner.WriteAsync(buffer.AsMemory(offset, count), cancellationToken);
                _position += count;
            }

            public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            {
                await _inner.WriteAsync(buffer, cancellationToken);
                _position += buffer.Length;
            }

            protected override void Dispose(bool disposing)
            {
            }

            public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
