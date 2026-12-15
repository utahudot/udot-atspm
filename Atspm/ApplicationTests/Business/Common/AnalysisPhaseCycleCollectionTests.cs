#region license
// Copyright 2026 Utah Departement of Transportation
// for ApplicationTests - Utah.Udot.Atspm.ApplicationTests.Business.Common/AnalysisPhaseCycleCollectionTests.cs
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
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.Common
{
    public class AnalysisPhaseCycleCollectionTests
    {
        [Theory]
        [InlineData(60, false)]
        [InlineData(120, false)]
        [InlineData(60, true)]
        [InlineData(120, true)]
        public void WholeMinuteCycleRecordsCompletedPedestrianService(int cycleLengthSeconds, bool hasTrailingWalk)
        {
            const short phaseNumber = 2;
            const string locationId = "1001";
            var cycleStart = new DateTime(2026, 1, 1, 12, 0, 0);
            var cycleEnd = cycleStart.AddSeconds(cycleLengthSeconds);
            var pedStart = cycleStart.AddSeconds(10);
            var pedEnd = pedStart.AddSeconds(7);
            var cycleEvents = new List<IndianaEvent>
            {
                new IndianaEvent { Timestamp = cycleStart, EventCode = 1, EventParam = phaseNumber, LocationIdentifier = locationId },
                new IndianaEvent { Timestamp = cycleEnd, EventCode = 11, EventParam = phaseNumber, LocationIdentifier = locationId }
            };
            var pedEvents = new List<IndianaEvent>
            {
                new IndianaEvent { Timestamp = pedStart, EventCode = 21, EventParam = phaseNumber, LocationIdentifier = locationId },
                new IndianaEvent { Timestamp = pedEnd, EventCode = 23, EventParam = phaseNumber, LocationIdentifier = locationId }
            };
            if (hasTrailingWalk)
            {
                pedEvents.Add(new IndianaEvent { Timestamp = pedEnd.AddSeconds(5), EventCode = 21, EventParam = phaseNumber, LocationIdentifier = locationId });
            }

            var cycles = new AnalysisPhaseCycleCollection(phaseNumber, locationId, cycleEvents, pedEvents, new List<IndianaEvent>());

            var cycle = Assert.Single(cycles.Cycles);
            Assert.True(cycle.HasPed);
            Assert.Equal(pedStart, cycle.PedStartTime);
            Assert.Equal(7d, cycle.PedDuration);
        }
    }
}
