#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/CsvDataFormatterTests.cs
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
    /// Wire-format tests for <see cref="CsvDataFormatter"/>.
    /// </summary>
    public class CsvDataFormatterTests
    {
        private readonly CsvDataFormatter _formatter = new();

        [Fact]
        public async Task WriteAsync_DefaultsToPascalCaseHeaders_AndSupportsSnakeCaseAndSqlTimestamps()
        {
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115",
                PlanNumber = 7,
                Start = new DateTime(2026, 11, 1, 9, 15, 0),
                End = new DateTime(2026, 11, 1, 19, 0, 0)
            };

            using var defaultMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([plan]),
                typeof(SignalTimingPlan),
                defaultMs,
                new DataFormatOptions());

            var defaultLines = SplitLines(defaultMs);
            Assert.Equal(2, defaultLines.Length);
            Assert.Contains("LocationIdentifier", defaultLines[0]);
            Assert.Contains("PlanNumber", defaultLines[0]);
            Assert.Contains("2026-11-01T09:15:00", defaultLines[1]);

            using var snakeMs = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([plan]),
                typeof(SignalTimingPlan),
                snakeMs,
                new DataFormatOptions { Casing = PropertyCasing.SnakeCase, TimestampFormat = TimestampFormat.Sql });

            var snakeLines = SplitLines(snakeMs);
            Assert.Contains("location_identifier", snakeLines[0]);
            Assert.Contains("plan_number", snakeLines[0]);
            Assert.Contains("2026-11-01 09:15:00.000", snakeLines[1]);
        }

        [Fact]
        public async Task WriteAsync_EscapesCommasAndQuotesPerRfc4180()
        {
            var plan = new SignalTimingPlan
            {
                LocationIdentifier = "7115,\"north\"",
                PlanNumber = 1,
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 1, 0, 0)
            };

            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([plan]),
                typeof(SignalTimingPlan),
                ms,
                new DataFormatOptions());

            var lines = SplitLines(ms);
            Assert.Contains("\"7115,\"\"north\"\"\"", lines[1]);
        }

        [Fact]
        public async Task WriteAsync_SanitizesFormulaStrings_WhilePreservingNegativeNumbers()
        {
            var agg = new PhaseSplitMonitorAggregation
            {
                LocationIdentifier = "=CMD()",
                PhaseNumber = 1,
                EightyFifthPercentileSplit = -1.0,
                Start = new DateTime(2026, 11, 1, 0, 0, 0),
                End = new DateTime(2026, 11, 1, 0, 15, 0)
            };

            using var ms = new MemoryStream();
            await _formatter.WriteAsync(
                ToAsync<object>([agg]),
                typeof(PhaseSplitMonitorAggregation),
                ms,
                new DataFormatOptions());

            var lines = SplitLines(ms);
            var columns = lines[1].Split(',');
            Assert.Contains("'=CMD()", columns);
            Assert.Contains("-1", columns);
        }

        private static string[] SplitLines(MemoryStream ms)
        {
            return Encoding.UTF8.GetString(ms.ToArray())
                .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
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
