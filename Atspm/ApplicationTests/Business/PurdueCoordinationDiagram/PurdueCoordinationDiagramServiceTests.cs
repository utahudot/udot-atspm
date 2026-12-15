#region license
// Copyright 2026 Utah Departement of Transportation
// for ApplicationTests - PurdueCoordinationDiagramServiceTests.cs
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
using System.Text.Json;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Business.PurdueCoordinationDiagram;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.PurdueCoordinationDiagram
{
    public class PurdueCoordinationDiagramServiceTests
    {
        [Theory]
        [InlineData(0, 10, null)]
        [InlineData(1, 20, 300d)]
        [InlineData(30, 10, 0d)]
        public void GetChartDataSerializesPlanPlatoonRatio(int greenSeconds, int arrivalSecond, double? expected)
        {
            var start = new DateTime(2026, 12, 4, 6, 0, 0);
            var end = start.AddSeconds(300);
            var green = start.AddSeconds(20);
            var yellow = green.AddSeconds(greenSeconds);
            var cycle = new CyclePcd(start, green, yellow, end);
            cycle.AddDetectorData(new DetectorDataPoint(start, start.AddSeconds(arrivalSecond), green, yellow));
            var cycles = new List<CyclePcd> { cycle };
            var plans = new List<PurdueCoordinationPlan> { new(start, end, "1", cycles) };
            var approach = new Approach();
            var phase = new LocationPhase(null, plans, cycles, new(), approach, start, end);
            var options = new PurdueCoordinationDiagramOptions
            {
                LocationIdentifier = "5344",
                Start = start,
                End = end,
                GetVolume = false
            };

            var report = new PurdueCoordinationDiagramService().GetChartData(options, approach, phase);

            Assert.Equal(expected, phase.PlatoonRatio);
            Assert.Equal(expected, Assert.Single(report.Plans).PlatoonRatio);
            var json = JsonSerializer.SerializeToElement(report, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var ratio = json.GetProperty("plans")[0].GetProperty("platoonRatio");
            if (expected.HasValue)
                Assert.Equal(expected.Value, ratio.GetDouble());
            else
                Assert.Equal(JsonValueKind.Null, ratio.ValueKind);
        }
    }
}
