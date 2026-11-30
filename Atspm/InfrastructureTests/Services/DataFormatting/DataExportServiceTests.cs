#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/DataExportServiceTests.cs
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
using System.Text.Json;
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
    /// Orchestration tests for <see cref="DataExportService"/>.
    /// </summary>
    public class DataExportServiceTests
    {
        private readonly DataExportService _service = new(DataFormatterTestDataAttribute.DiscoverFormatters());

        [Fact]
        public void ResolveFormatter_DefaultsToJson_WhenFormatAndAcceptOmitted()
        {
            var formatter = _service.ResolveFormatter(null, null, isHeterogeneous: false);

            Assert.NotNull(formatter);
            Assert.Equal("json", formatter.FormatName);
            Assert.Equal("application/json", formatter.ContentType);
        }

        [Fact]
        public void ResolveFormatter_SelectsCsv_FromAcceptHeader_OnHomogeneousEndpoint()
        {
            var formatter = _service.ResolveFormatter(null, ["text/csv"], isHeterogeneous: false);

            Assert.NotNull(formatter);
            Assert.Equal("csv", formatter.FormatName);
            Assert.True(formatter.IsFileDownload);
            Assert.Equal(PropertyCasing.PascalCase, formatter.DefaultCasing);
        }

        [Fact]
        public void ResolveFormatter_HandlesWildcardAcceptHeaders()
        {
            var any = _service.ResolveFormatter(null, ["*/*"], isHeterogeneous: false);
            var textWildcard = _service.ResolveFormatter(null, ["text/*"], isHeterogeneous: false);

            Assert.NotNull(any);
            Assert.Equal("json", any.FormatName);
            Assert.NotNull(textWildcard);
            Assert.Equal("csv", textWildcard.FormatName);
        }

        [Fact]
        public void ResolveFormatter_ReturnsNull_ForCsv_OnHeterogeneousEndpoint()
        {
            var fromAccept = _service.ResolveFormatter(null, ["text/csv"], isHeterogeneous: true);
            var fromQuery = _service.ResolveFormatter("csv", ["application/json"], isHeterogeneous: true);

            Assert.Null(fromAccept);
            Assert.Null(fromQuery);
        }

        [Fact]
        public void ResolveFormatter_QueryFormatOverridesAcceptHeader()
        {
            var formatter = _service.ResolveFormatter("csv", ["application/json"], isHeterogeneous: false);

            Assert.NotNull(formatter);
            Assert.Equal("csv", formatter.FormatName);
        }

        [Fact]
        public async Task ExportAsync_CompressedEventLogs_Csv_FlattensWithoutDeviceId()
        {
            var batch = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 8505,
                DataType = typeof(IndianaEvent),
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 2, 0, 0, 0),
                Data =
                [
                    new IndianaEvent
                    {
                        LocationIdentifier = "7115",
                        Timestamp = new DateTime(2026, 11, 1, 12, 30, 45, 500),
                        EventCode = 1,
                        EventParam = 2
                    }
                ]
            };

            var formatter = _service.ResolveFormatter("csv", null, isHeterogeneous: false)!;
            using var ms = new MemoryStream();

            await _service.ExportAsync(
                ToAsync<CompressedEventLogBase>([batch]),
                typeof(IndianaEvent),
                formatter,
                ms);

            var lines = Encoding.UTF8.GetString(ms.ToArray())
                .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal(2, lines.Length);
            Assert.DoesNotContain("DeviceId", lines[0]);
            Assert.Contains("LocationIdentifier", lines[0]);
            Assert.DoesNotContain("8505", lines[1]);
            Assert.Contains("7115", lines[1]);
        }

        [Fact]
        public async Task ExportAsync_CompressedEventLogs_Json_PreservesWrapperStructure()
        {
            var batch = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 8505,
                DataType = typeof(IndianaEvent),
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 2, 0, 0, 0),
                Data =
                [
                    new IndianaEvent
                    {
                        LocationIdentifier = "7115",
                        Timestamp = new DateTime(2026, 11, 1, 12, 30, 45, 500),
                        EventCode = 1,
                        EventParam = 2
                    }
                ]
            };

            var formatter = _service.ResolveFormatter("json", null, isHeterogeneous: false)!;
            using var ms = new MemoryStream();

            await _service.ExportAsync(
                ToAsync<CompressedEventLogBase>([batch]),
                typeof(IndianaEvent),
                formatter,
                ms);

            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(ms.ToArray()));
            Assert.Equal(1, doc.RootElement.GetArrayLength());
            Assert.Equal(8505, doc.RootElement[0].GetProperty("deviceId").GetInt32());
            Assert.Equal(1, doc.RootElement[0].GetProperty("data").GetArrayLength());
        }

        [Fact]
        public async Task ExportAsync_CompressedAggregations_Csv_FlattensRows()
        {
            var batch = new CompressedAggregations<PhaseCycleAggregation>
            {
                LocationIdentifier = "7115",
                DataType = typeof(PhaseCycleAggregation),
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 0, 15, 0),
                Data =
                [
                    new PhaseCycleAggregation
                    {
                        LocationIdentifier = "7115",
                        Start = new DateTime(2026, 11, 1, 0, 0, 0),
                        End = new DateTime(2026, 11, 1, 0, 15, 0),
                        PhaseNumber = 2,
                        TotalRedToRedCycles = 12
                    }
                ]
            };

            var formatter = _service.ResolveFormatter("csv", null, isHeterogeneous: false)!;
            using var ms = new MemoryStream();

            await _service.ExportAsync(
                ToAsync<CompressedAggregationBase>([batch]),
                typeof(PhaseCycleAggregation),
                formatter,
                ms);

            var lines = Encoding.UTF8.GetString(ms.ToArray())
                .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal(2, lines.Length);
            Assert.Contains("LocationIdentifier", lines[0]);
            Assert.Contains("PhaseNumber", lines[0]);
            Assert.Contains("TotalRedToRedCycles", lines[0]);
            Assert.Contains("7115", lines[1]);
        }

        [Fact]
        public void ResolveFormatter_SelectsParquet_FromQueryAndAcceptHeader_OnHomogeneousEndpoint()
        {
            var fromQuery = _service.ResolveFormatter("parquet", ["application/json"], isHeterogeneous: false);
            var fromAccept = _service.ResolveFormatter(null, ["application/vnd.apache.parquet"], isHeterogeneous: false);

            Assert.NotNull(fromQuery);
            Assert.Equal("parquet", fromQuery.FormatName);
            Assert.Equal("application/vnd.apache.parquet", fromQuery.ContentType);
            Assert.True(fromQuery.IsFileDownload);
            Assert.Equal(PropertyCasing.PascalCase, fromQuery.DefaultCasing);

            Assert.NotNull(fromAccept);
            Assert.Equal("parquet", fromAccept.FormatName);
        }

        [Fact]
        public void ResolveFormatter_ReturnsNull_ForParquet_OnHeterogeneousEndpoint()
        {
            var fromAccept = _service.ResolveFormatter(null, ["application/vnd.apache.parquet"], isHeterogeneous: true);
            var fromQuery = _service.ResolveFormatter("parquet", ["application/json"], isHeterogeneous: true);

            Assert.Null(fromAccept);
            Assert.Null(fromQuery);
        }

        [Fact]
        public async Task ExportAsync_CompressedEventLogs_Parquet_FlattensWithoutDeviceId()
        {
            var batch = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 8505,
                DataType = typeof(IndianaEvent),
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 2, 0, 0, 0),
                Data =
                [
                    new IndianaEvent
                    {
                        LocationIdentifier = "7115",
                        Timestamp = new DateTime(2026, 11, 1, 12, 30, 45, 500),
                        EventCode = 1,
                        EventParam = 2
                    }
                ]
            };

            var formatter = _service.ResolveFormatter("parquet", null, isHeterogeneous: false)!;
            using var ms = new MemoryStream();

            await _service.ExportAsync(
                ToAsync<CompressedEventLogBase>([batch]),
                typeof(IndianaEvent),
                formatter,
                ms);

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            var fieldNames = reader.Schema.DataFields.Select(f => f.Name).ToArray();

            Assert.DoesNotContain("DeviceId", fieldNames);
            Assert.Contains("LocationIdentifier", fieldNames);
            Assert.Contains("EventCode", fieldNames);
            Assert.Equal(1, reader.RowGroupCount);

            using var groupReader = reader.OpenRowGroupReader(0);
            var locCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "LocationIdentifier"));
            var codeCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "EventCode"));

            Assert.Equal("7115", ((string[])locCol.Data)[0]);
            Assert.Equal((short)1, ((short[])codeCol.Data)[0]);
        }

        [Fact]
        public async Task ExportAsync_CompressedAggregations_Parquet_FlattensRows()
        {
            var batch = new CompressedAggregations<PhaseCycleAggregation>
            {
                LocationIdentifier = "7115",
                DataType = typeof(PhaseCycleAggregation),
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 0, 15, 0),
                Data =
                [
                    new PhaseCycleAggregation
                    {
                        LocationIdentifier = "7115",
                        Start = new DateTime(2026, 11, 1, 0, 0, 0),
                        End = new DateTime(2026, 11, 1, 0, 15, 0),
                        PhaseNumber = 2,
                        TotalRedToRedCycles = 12
                    }
                ]
            };

            var formatter = _service.ResolveFormatter("parquet", null, isHeterogeneous: false)!;
            using var ms = new MemoryStream();

            await _service.ExportAsync(
                ToAsync<CompressedAggregationBase>([batch]),
                typeof(PhaseCycleAggregation),
                formatter,
                ms);

            ms.Position = 0;
            using var reader = await ParquetReader.CreateAsync(ms);
            var fieldNames = reader.Schema.DataFields.Select(f => f.Name).ToArray();

            Assert.Contains("LocationIdentifier", fieldNames);
            Assert.Contains("PhaseNumber", fieldNames);
            Assert.Contains("TotalRedToRedCycles", fieldNames);

            using var groupReader = reader.OpenRowGroupReader(0);
            var phaseCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "PhaseNumber"));
            var cyclesCol = await groupReader.ReadColumnAsync(reader.Schema.DataFields.Single(f => f.Name == "TotalRedToRedCycles"));

            Assert.Equal(2, ((int[])phaseCol.Data)[0]);
            Assert.Equal(12, ((int[])cyclesCol.Data)[0]);
        }

        private static async IAsyncEnumerable<T> ToAsync<T>(IEnumerable<T> items)
        {
            foreach (var item in items)
            {
                yield return item;
                await Task.CompletedTask;
            }
        }
    }
}
