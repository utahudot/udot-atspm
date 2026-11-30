#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/DataFormatterContractTests.cs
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Services.DataFormatting;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting
{
    /// <summary>
    /// Universal contract tests executed automatically against every discovered <see cref="IDataFormatter"/> implementation.
    /// </summary>
    public class DataFormatterContractTests
    {
        [Fact]
        public void DiscoveredFormatters_HaveUniqueFormatNamesAndContentTypes()
        {
            var formatters = DataFormatterTestDataAttribute.DiscoverFormatters();

            Assert.NotEmpty(formatters);
            Assert.Equal(
                formatters.Count,
                formatters.Select(f => f.FormatName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(
                formatters.Count,
                formatters.Select(f => f.ContentType).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Theory]
        [DataFormatterTestData]
        public void Metadata_IsValid(IDataFormatter formatter)
        {
            Assert.False(string.IsNullOrWhiteSpace(formatter.FormatName));
            Assert.False(string.IsNullOrWhiteSpace(formatter.ContentType));
            Assert.Contains("/", formatter.ContentType);
            Assert.False(string.IsNullOrWhiteSpace(formatter.FileExtension));
            Assert.StartsWith(".", formatter.FileExtension);
        }

        [Theory]
        [DataFormatterTestData]
        public async Task WriteAsync_EmptyStream_SucceedsAndLeavesStreamOpen(IDataFormatter formatter)
        {
            using var ms = new MemoryStream();

            await formatter.WriteAsync(
                EmptyAsync<DataExportRecord>(),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                ms,
                new DataFormatOptions());

            Assert.True(ms.CanWrite);
            Assert.True(ms.Length > 0);
        }

        [Theory]
        [DataFormatterTestData]
        public async Task WriteAsync_AllCasingAndTimestampPresets_SucceedsForAllModelShapes(IDataFormatter formatter)
        {
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 7,
                Start = new DateTime(2026, 11, 1, 9, 15, 0),
                End = new DateTime(2026, 11, 1, 19, 0, 0)
            };

            var agg = new PhaseCycleAggregation
            {
                LocationIdentifier = "7115",
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 0, 15, 0),
                PhaseNumber = 2,
                TotalRedToRedCycles = 12
            };

            var ev = new IndianaEvent
            {
                LocationIdentifier = "7115",
                Timestamp = new DateTime(2026, 11, 1, 12, 30, 45, 500),
                EventCode = 1,
                EventParam = 2
            };

            IReadOnlyList<KeyValuePair<string, object?>> deviceExtra = [new KeyValuePair<string, object?>("DeviceId", 8505)];

            foreach (var casing in Enum.GetValues<PropertyCasing>())
            {
                foreach (var ts in Enum.GetValues<TimestampFormat>())
                {
                    var options = new DataFormatOptions { Casing = casing, TimestampFormat = ts };

                    using var planMs = new MemoryStream();
                    await formatter.WriteAsync(SingleAsync(new DataExportRecord(plan)), typeof(SignalTimingPlan), Array.Empty<string>(), planMs, options);
                    Assert.True(planMs.Length > 0);

                    using var aggMs = new MemoryStream();
                    await formatter.WriteAsync(SingleAsync(new DataExportRecord(agg)), typeof(PhaseCycleAggregation), Array.Empty<string>(), aggMs, options);
                    Assert.True(aggMs.Length > 0);

                    using var evMs = new MemoryStream();
                    await formatter.WriteAsync(SingleAsync(new DataExportRecord(ev, deviceExtra)), typeof(IndianaEvent), ["DeviceId"], evMs, options);
                    Assert.True(evMs.Length > 0);
                }
            }
        }

        [Theory]
        [DataFormatterTestData]
        public async Task WriteAsync_CanceledToken_ThrowsOperationCanceledException(IDataFormatter formatter)
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            using var ms = new MemoryStream();
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 1,
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 1, 0, 0)
            };

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                formatter.WriteAsync(
                    SingleAsync(new DataExportRecord(plan)),
                    typeof(SignalTimingPlan),
                    Array.Empty<string>(),
                    ms,
                    new DataFormatOptions(),
                    cts.Token));
        }

        private static async IAsyncEnumerable<T> EmptyAsync<T>()
        {
            await Task.CompletedTask;
            yield break;
        }

        private static async IAsyncEnumerable<T> SingleAsync<T>(T item)
        {
            await Task.CompletedTask;
            yield return item;
        }
    }
}
