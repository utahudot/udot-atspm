#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/JsonDataFormatterTests.cs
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
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Infrastructure.Services.DataFormatting;
using Utah.Udot.Atspm.Services.DataFormatting;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting
{
    /// <summary>
    /// Wire-format tests for <see cref="JsonDataFormatter"/>.
    /// </summary>
    public class JsonDataFormatterTests
    {
        private readonly JsonDataFormatter _formatter = new();

        [Fact]
        public async Task WriteAsync_DefaultsToCamelCaseAndIso8601()
        {
            var plan = CreateSamplePlan();
            using var ms = new MemoryStream();

            await _formatter.WriteAsync(
                ToAsync([new DataExportRecord(plan)]),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                ms,
                new DataFormatOptions());

            var json = Encoding.UTF8.GetString(ms.ToArray());
            using var doc = JsonDocument.Parse(json);

            Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
            Assert.Equal(1, doc.RootElement.GetArrayLength());

            var item = doc.RootElement[0];
            Assert.Equal("7115", item.GetProperty("locationIdentifier").GetString());
            Assert.Equal(7, item.GetProperty("planNumber").GetInt32());
            Assert.Equal("2026-11-01T09:15:00.123", item.GetProperty("start").GetString());
        }

        [Fact]
        public async Task WriteAsync_HonorsExplicitPascalCaseAndSnakeCase()
        {
            var plan = CreateSamplePlan();

            using var pascalMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync([new DataExportRecord(plan)]),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                pascalMs,
                new DataFormatOptions { Casing = PropertyCasing.PascalCase });

            using var pascalDoc = JsonDocument.Parse(Encoding.UTF8.GetString(pascalMs.ToArray()));
            Assert.Equal("7115", pascalDoc.RootElement[0].GetProperty("LocationIdentifier").GetString());
            Assert.Equal(7, pascalDoc.RootElement[0].GetProperty("PlanNumber").GetInt32());

            using var snakeMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync([new DataExportRecord(plan)]),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                snakeMs,
                new DataFormatOptions { Casing = PropertyCasing.SnakeCase });

            using var snakeDoc = JsonDocument.Parse(Encoding.UTF8.GetString(snakeMs.ToArray()));
            Assert.Equal("7115", snakeDoc.RootElement[0].GetProperty("location_identifier").GetString());
            Assert.Equal(7, snakeDoc.RootElement[0].GetProperty("plan_number").GetInt32());
        }

        [Fact]
        public async Task WriteAsync_UnixTimestampPresets_SerializeAsNumbers()
        {
            var plan = CreateSamplePlan();

            using var secMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync([new DataExportRecord(plan)]),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                secMs,
                new DataFormatOptions { TimestampFormat = TimestampFormat.UnixSeconds });

            using var secDoc = JsonDocument.Parse(Encoding.UTF8.GetString(secMs.ToArray()));
            Assert.Equal(JsonValueKind.Number, secDoc.RootElement[0].GetProperty("start").ValueKind);
            Assert.Equal(plan.Start.ToUnixSeconds(), secDoc.RootElement[0].GetProperty("start").GetInt64());

            using var msStream = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync([new DataExportRecord(plan)]),
                typeof(SignalTimingPlan),
                Array.Empty<string>(),
                msStream,
                new DataFormatOptions { TimestampFormat = TimestampFormat.UnixMilliseconds });

            using var msDoc = JsonDocument.Parse(Encoding.UTF8.GetString(msStream.ToArray()));
            Assert.Equal(JsonValueKind.Number, msDoc.RootElement[0].GetProperty("start").ValueKind);
            Assert.Equal(plan.Start.ToUnixMilliseconds(), msDoc.RootElement[0].GetProperty("start").GetInt64());
        }

        private static SignalTimingPlan CreateSamplePlan()
        {
            return new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 7,
                Start = new DateTime(2026, 11, 1, 9, 15, 0, 123, DateTimeKind.Utc),
                End = new DateTime(2026, 11, 1, 19, 0, 0, 0, DateTimeKind.Utc)
            };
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
