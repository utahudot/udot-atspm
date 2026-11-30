#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/ParquetDataFormatterTests.cs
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
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Infrastructure.Services.DataFormatting;
using Utah.Udot.Atspm.Services.DataFormatting;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting
{
    /// <summary>
    /// Wire-format and streaming tests for <see cref="ParquetDataFormatter"/>.
    /// </summary>
    public class ParquetDataFormatterTests
    {
        private readonly ParquetDataFormatter _formatter = new();

        [Fact]
        public async Task WriteAsync_DefaultsToPascalCase_AndRoundTripsTypedValues()
        {
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 7,
                Start = new DateTime(2026, 11, 1, 9, 15, 0),
                End = new DateTime(2026, 11, 1, 19, 0, 0)
            };

            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([plan]),
                typeof(SignalTimingPlan),
                ms,
                new DataFormatOptions());

            var bytes = ms.ToArray();
            Assert.Equal("PAR1", Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal("PAR1", Encoding.ASCII.GetString(bytes, bytes.Length - 4, 4));

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            var fieldNames = reader.Schema.DataFields.Select(f => f.Name).ToArray();

            Assert.Contains("LocationIdentifier", fieldNames);
            Assert.Contains("PlanNumber", fieldNames);
            Assert.Contains("Start", fieldNames);
            Assert.Contains("End", fieldNames);
            Assert.Equal(1, reader.RowGroupCount);

            using var groupReader = reader.OpenRowGroupReader(0);
            var locationCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "LocationIdentifier"));
            var planNumCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "PlanNumber"));
            var startCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "Start"));

            Assert.Equal("7115", ((string[])locationCol.Data)[0]);
            Assert.Equal((short)7, ((short[])planNumCol.Data)[0]);
            Assert.Equal(new DateTime(2026, 11, 1, 9, 15, 0, DateTimeKind.Utc), ((DateTime[])startCol.Data)[0]);
        }

        [Theory]
        [InlineData(PropertyCasing.CamelCase, "locationIdentifier", "planNumber")]
        [InlineData(PropertyCasing.SnakeCase, "location_identifier", "plan_number")]
        public async Task WriteAsync_AppliesRequestedColumnCasing(
            PropertyCasing casing,
            string expectedLocationColumn,
            string expectedPlanColumn)
        {
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 3,
                Start = new DateTime(2026, 11, 1, 8, 0, 0),
                End = new DateTime(2026, 11, 1, 12, 0, 0)
            };

            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([plan]),
                typeof(SignalTimingPlan),
                ms,
                new DataFormatOptions { Casing = casing });

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            var fieldNames = reader.Schema.DataFields.Select(f => f.Name).ToArray();

            Assert.Contains(expectedLocationColumn, fieldNames);
            Assert.Contains(expectedPlanColumn, fieldNames);
        }

        [Fact]
        public async Task WriteAsync_PedestrianCounter_RoundTripsUnsignedShortColumns()
        {
            var counter = new PedestrianCounter
            {
                LocationIdentifier = "7115",
                Timestamp = new DateTime(2026, 11, 1, 12, 0, 0),
                In = 42,
                Out = 17
            };

            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([counter]),
                typeof(PedestrianCounter),
                ms,
                new DataFormatOptions());

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            using var groupReader = reader.OpenRowGroupReader(0);

            var inCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "In"));
            var outCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "Out"));

            Assert.Equal((ushort)42, ((ushort[])inCol.Data)[0]);
            Assert.Equal((ushort)17, ((ushort[])outCol.Data)[0]);
        }

        [Fact]
        public async Task WriteAsync_EmptyStream_ProducesValidReadableParquetWithSchemaAndLeavesStreamOpen()
        {
            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([]),
                typeof(IndianaEvent),
                ms,
                new DataFormatOptions());

            Assert.True(ms.CanWrite);
            Assert.True(ms.Length > 0);

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            var fieldNames = reader.Schema.DataFields.Select(f => f.Name).ToArray();

            Assert.Equal(0, reader.RowGroupCount);
            Assert.Contains("LocationIdentifier", fieldNames);
            Assert.Contains("Timestamp", fieldNames);
            Assert.Contains("EventCode", fieldNames);
            Assert.Contains("EventParam", fieldNames);
        }

        [Fact]
        public async Task WriteAsync_MultipleRowGroups_StreamsAndRoundTripsAllRows()
        {
            var batchedFormatter = new ParquetDataFormatter { RowGroupSize = 2 };
            var events = Enumerable.Range(1, 5).Select(i => (object)new IndianaEvent
            {
                LocationIdentifier = "7115",
                Timestamp = new DateTime(2026, 11, 1, 12, 0, i),
                EventCode = (short)i,
                EventParam = (short)(i * 10)
            }).ToArray();

            using var ms = new MemoryStream();
            await batchedFormatter.WriteAsync(
                ToAsync(events),
                typeof(IndianaEvent),
                ms,
                new DataFormatOptions());

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            Assert.Equal(3, reader.RowGroupCount);

            var codes = new List<short>();
            var codeField = reader.Schema.DataFields.Single(f => f.Name == "EventCode");

            for (var g = 0; g < reader.RowGroupCount; g++)
            {
                using var groupReader = reader.OpenRowGroupReader(g);
                var col = await groupReader.ReadColumnAsync(codeField);
                codes.AddRange((short[])col.Data);
            }

            Assert.Equal(new short[] { 1, 2, 3, 4, 5 }, codes);
        }

        [Fact]
        public async Task WriteAsync_NonSeekableAsyncOnlyStream_ProducesValidParquet()
        {
            var speedEvent = new SpeedEvent
            {
                LocationIdentifier = "7115",
                Timestamp = new DateTime(2026, 11, 1, 14, 30, 0),
                DetectorId = "D1",
                Mph = 45,
                Kph = 72
            };

            using var backing = new MemoryStream();
            using var nonSeekable = new NonSeekableAsyncOnlyStream(backing);

            await _formatter.WriteAsync(
                ToAsync<object>([speedEvent]),
                typeof(SpeedEvent),
                nonSeekable,
                new DataFormatOptions());

            Assert.True(backing.CanWrite);

            backing.Position = 0;
            using var reader = await ParquetReader.CreateAsync(backing);
            Assert.Equal(1, reader.RowGroupCount);

            using var groupReader = reader.OpenRowGroupReader(0);
            var detectorCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "DetectorId"));
            var mphCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "Mph"));

            Assert.Equal("D1", ((string[])detectorCol.Data)[0]);
            Assert.Equal(45, ((int[])mphCol.Data)[0]);
        }

        [Fact]
        public async Task WriteAsync_TimestampPresets_UsesNativeDateTimeOrUnixInt64()
        {
            var ts = new DateTime(2026, 11, 1, 12, 30, 45, 500, DateTimeKind.Utc);
            var ev = new IndianaEvent
            {
                LocationIdentifier = "7115",
                Timestamp = ts,
                EventCode = 1,
                EventParam = 2
            };

            using var unixSecMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([ev]),
                typeof(IndianaEvent),
                unixSecMs,
                new DataFormatOptions { TimestampFormat = TimestampFormat.UnixSeconds });

            unixSecMs.Position = 0;
            using (var reader = await ParquetReader.CreateAsync(unixSecMs))
            {
                var tsField = reader.Schema.DataFields.Single(f => f.Name == "Timestamp");
                Assert.Equal(typeof(long), tsField.ClrType);

                using var groupReader = reader.OpenRowGroupReader(0);
                var col = await groupReader.ReadColumnAsync(tsField);
                Assert.Equal(ts.ToUnixSeconds(), ((long[])col.Data)[0]);
            }

            using var unixMsMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([ev]),
                typeof(IndianaEvent),
                unixMsMs,
                new DataFormatOptions { TimestampFormat = TimestampFormat.UnixMilliseconds });

            unixMsMs.Position = 0;
            using (var reader = await ParquetReader.CreateAsync(unixMsMs))
            {
                var tsField = reader.Schema.DataFields.Single(f => f.Name == "Timestamp");
                Assert.Equal(typeof(long), tsField.ClrType);

                using var groupReader = reader.OpenRowGroupReader(0);
                var col = await groupReader.ReadColumnAsync(tsField);
                Assert.Equal(ts.ToUnixMilliseconds(), ((long[])col.Data)[0]);
            }

            using var sqlMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([ev]),
                typeof(IndianaEvent),
                sqlMs,
                new DataFormatOptions { TimestampFormat = TimestampFormat.Sql });

            sqlMs.Position = 0;
            using (var reader = await ParquetReader.CreateAsync(sqlMs))
            {
                var tsField = reader.Schema.DataFields.Single(f => f.Name == "Timestamp");
                Assert.Equal(typeof(DateTime), tsField.ClrType);

                using var groupReader = reader.OpenRowGroupReader(0);
                var col = await groupReader.ReadColumnAsync(tsField);
                Assert.Equal(ts, ((DateTime[])col.Data)[0]);
            }
        }

        private static async IAsyncEnumerable<T> ToAsync<T>(IEnumerable<T> items)
        {
            foreach (var item in items)
            {
                yield return item;
                await Task.CompletedTask;
            }
        }

        private sealed class NonSeekableAsyncOnlyStream(Stream inner) : Stream
        {
            private readonly Stream _inner = inner;

            public override bool CanRead => false;

            public override bool CanSeek => false;

            public override bool CanWrite => _inner.CanWrite;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush() => throw new InvalidOperationException("Synchronous operations are disallowed.");

            public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) =>
                throw new InvalidOperationException("Synchronous operations are disallowed.");

            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
                _inner.WriteAsync(buffer, offset, count, cancellationToken);

            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
                _inner.WriteAsync(buffer, cancellationToken);
        }
    }
}
