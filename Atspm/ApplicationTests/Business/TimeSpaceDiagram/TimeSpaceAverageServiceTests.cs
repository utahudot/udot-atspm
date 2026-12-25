#region license
// Copyright 2026 Utah Departement of Transportation
// for ApplicationTests - Utah.Udot.ATSPM.ApplicationTests.Business.TimeSpaceDiagram/TimeSpaceAverageServiceTests.cs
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
using System.Linq;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Business.TimeSpaceDiagram;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Xunit;

namespace Utah.Udot.ATSPM.ApplicationTests.Business.TimeSpaceDiagram
{
    public class TimeSpaceAverageServiceTests
    {
        private static readonly DateTime Start = new(2026, 4, 15, 16, 0, 0);
        private static readonly int[][] Sequence = { new[] { 1, 2, 3, 4 }, new[] { 5, 6, 7, 8 } };

        [Theory]
        [InlineData(2, 20, 10, 50, 40, 46)]
        [InlineData(6, 20, 10, 60, 50, 36)]
        [InlineData(2, 10, 20, 60, 50, 36)]
        [InlineData(6, 10, 20, 50, 40, 46)]
        [InlineData(2, 20, 20, 50, 40, 36)]
        [InlineData(6, 20, 20, 50, 40, 36)]
        [InlineData(2, 20, 10, 50, 55, 31)]
        public void GetChartData_CoordinatedPhaseIncludesRingAndPercentileAdjustments(
            int phaseNumber,
            short firstRingLeadingSplit,
            short secondRingLeadingSplit,
            short programmedSplit,
            double medianGreenSeconds,
            double expectedStartSeconds)
        {
            var programSplits = ProgramSplits(firstRingLeadingSplit, secondRingLeadingSplit);
            programSplits.Single(e => e.EventCode == 133 + phaseNumber).EventParam = programmedSplit;
            var events = Cycles(phaseNumber, medianGreenSeconds + 10, medianGreenSeconds - 10, medianGreenSeconds);

            var result = GetChartData(phaseNumber, events, programSplits, coordinated: true);

            AssertCycles(result, expectedStartSeconds, medianGreenSeconds);
            Assert.Equal(programmedSplit, result.ProgrammedSplit);
            Assert.Equal(30d, result.Offset);
            Assert.Equal(expectedStartSeconds, result.RingOffset);
            var selectedLeadingSplit = phaseNumber == 2 ? firstRingLeadingSplit : secondRingLeadingSplit;
            Assert.Equal(selectedLeadingSplit - Math.Min(firstRingLeadingSplit, secondRingLeadingSplit), result.RingAdjustment);
            Assert.Equal(programmedSplit - medianGreenSeconds - 4, result.PercentileSplitAdjustment);
        }

        [Fact]
        public void GetChartData_LeadLagSequenceUsesTheCoordinatedPhasesPosition()
        {
            var sequence = new[] { new[] { 2, 1, 3, 4 }, new[] { 5, 6, 7, 8 } };

            var result = GetChartData(6, Cycles(6, 50), ProgramSplits(), coordinated: true, sequence: sequence);

            // Ring 1 starts its coordinated phase immediately; ring 2 starts after its 10-second phase 5.
            AssertCycles(result, expectedStartSeconds: 46, expectedGreenSeconds: 50);
        }

        [Fact]
        public void GetChartData_NonCoordinatedLaggingLeftUsesItsPositionAfterTheCoordinatedPhase()
        {
            var sequence = new[] { new[] { 2, 1, 3, 4 }, new[] { 5, 6, 7, 8 } };

            var result = GetChartData(1, AllPhaseCycles(), ProgramSplits(), coordinated: false, sequence: sequence);

            AssertCycles(result, expectedStartSeconds: 74, expectedGreenSeconds: 8);
        }

        [Theory]
        [InlineData(2, true, 46, 40)]
        [InlineData(3, false, 76, 12)]
        public void GetChartData_RedClearanceEventsDoNotInterruptPercentileCycleDetection(
            int phaseNumber,
            bool coordinated,
            double expectedStartSeconds,
            double expectedGreenSeconds)
        {
            var events = AllPhaseCycles();
            events.AddRange(events.Where(e => e.EventCode == 9)
                .Select(e => Event((e.Timestamp - Start).TotalSeconds + 2, 11, e.EventParam)).ToList());

            var result = GetChartData(phaseNumber, events, ProgramSplits(), coordinated);

            AssertCycles(result, expectedStartSeconds, expectedGreenSeconds);
        }

        [Theory]
        [InlineData(1, 20, 8)]
        [InlineData(3, 76, 12)]
        [InlineData(4, 92, 20)]
        [InlineData(5, 20, 6)]
        [InlineData(7, 84, 10)]
        public void GetChartData_NonCoordinatedPhaseUsesRoutePhaseAndMinimumAcrossRings(
            int phaseNumber,
            double expectedStartSeconds,
            double expectedGreenSeconds)
        {
            var result = GetChartData(phaseNumber, AllPhaseCycles(), ProgramSplits(), coordinated: false);

            AssertCycles(result, expectedStartSeconds, expectedGreenSeconds);
            Assert.Equal(phaseNumber, result.PhaseNumber);
            Assert.Equal(expectedStartSeconds, result.RingOffset);
            Assert.Equal(expectedStartSeconds - 30 + 10, result.PrecedingPercentileSplits);
            Assert.Equal(10, result.MinimumTimeBeforeCoordinatedPhase);
            Assert.Null(result.PercentileSplitAdjustment);
            Assert.Equal(ProgramSplits().Single(e => e.EventCode == 133 + phaseNumber).EventParam, result.ProgrammedSplit);
        }

        [Fact]
        public void GetChartData_NonCoordinatedFirstPhaseDoesNotNeedCoordinatedPhaseCycles()
        {
            var result = GetChartData(1, Cycles(1, 8), ProgramSplits(), coordinated: false);

            AssertCycles(result, expectedStartSeconds: 20, expectedGreenSeconds: 8);
        }

        [Fact]
        public void GetChartData_NonCoordinatedPhaseCanStartBeforeTheChartOrigin()
        {
            var result = GetChartData(1, Cycles(1, 8), ProgramSplits(), coordinated: false, offset: 5);

            AssertCycles(result, expectedStartSeconds: -5, expectedGreenSeconds: 8);
        }

        [Fact]
        public void GetChartData_MissingRoutePhaseCyclesDoesNotDisplayTheCoordinatedPhase()
        {
            var events = AllPhaseCycles().Where(e => e.EventParam != 3).ToList();

            var result = GetChartData(3, events, ProgramSplits(), coordinated: false);

            Assert.Empty(result.CycleAllEvents);
            Assert.Empty(result.GreenTimeEvents);
            Assert.Null(result.RingOffset);
        }

        [Fact]
        public void GetChartData_MissingPrecedingPhaseCyclesIdentifiesThePhase()
        {
            var events = AllPhaseCycles().Where(e => e.EventParam != 1).ToList();

            var exception = Assert.Throws<InvalidOperationException>(() =>
                GetChartData(3, events, ProgramSplits(), coordinated: false));

            Assert.Contains("phase 1", exception.Message);
        }

        [Fact]
        public void GetChartData_OverlapUsesPhaseCyclesForThePrecedingRingSplits()
        {
            var events = AllPhaseCycles();
            events.AddRange(Cycles(1, 25, overlap: true));
            events.AddRange(Cycles(2, 60, overlap: true));
            events.AddRange(Cycles(3, 22, overlap: true));
            events.AddRange(events.Where(e => e.EventCode == 61)
                .Select(e => Event((e.Timestamp - Start).TotalSeconds + 1, 62, e.EventParam)).ToList());

            var result = GetChartData(3, events, ProgramSplits(), coordinated: false, useOverlap: true);

            AssertCycles(result, expectedStartSeconds: 76, expectedGreenSeconds: 22);
        }

        private static void AssertCycles(
            TimeSpaceDiagramAverageResult result,
            double expectedStartSeconds,
            double expectedGreenSeconds)
        {
            Assert.NotEmpty(result.CycleAllEvents);
            var firstGreen = result.CycleAllEvents.First(e => e.Value == 1);
            Assert.Equal(Start.AddSeconds(expectedStartSeconds), firstGreen.Start);
            foreach (var cycle in result.CycleAllEvents.Chunk(3))
            {
                Assert.Equal(new[] { 1, 8, 9 }, cycle.Select(e => e.Value));
                Assert.Equal(expectedGreenSeconds, (cycle[1].Start - cycle[0].Start).TotalSeconds);
                Assert.Equal(4, (cycle[2].Start - cycle[1].Start).TotalSeconds);
            }
            var greens = result.CycleAllEvents.Where(e => e.Value == 1).ToList();
            Assert.True(greens.Count > 1);
            for (var i = 1; i < greens.Count; i++)
            {
                Assert.Equal(100, (greens[i].Start - greens[i - 1].Start).TotalSeconds);
            }
            Assert.Equal(firstGreen.Start, result.GreenTimeEvents.First().InitialX);
        }

        private static TimeSpaceDiagramAverageResult GetChartData(
            int phaseNumber,
            List<IndianaEvent> events,
            List<IndianaEvent> programSplits,
            bool coordinated,
            int[][] sequence = null,
            int offset = 30,
            bool useOverlap = false)
        {
            var options = new TimeSpaceDiagramAverageOptions
            {
                StartDate = DateOnly.FromDateTime(Start),
                EndDate = DateOnly.FromDateTime(Start),
                StartTime = TimeOnly.FromDateTime(Start),
                EndTime = TimeOnly.FromDateTime(Start.AddMinutes(5))
            };
            var phase = new PhaseDetail
            {
                PhaseNumber = phaseNumber,
                UseOverlap = useOverlap,
                Approach = new Approach
                {
                    Id = 1,
                    ProtectedPhaseNumber = phaseNumber,
                    IsProtectedPhaseOverlap = useOverlap,
                    Mph = 35,
                    Location = new Location { LocationIdentifier = "1001" },
                    DirectionType = new DirectionType { Abbreviation = "NB" }
                }
            };

            return new TimeSpaceAverageService(new CycleService()).GetChartData(
                options,
                phase,
                events.OrderBy(e => e.Timestamp).ToList(),
                sequence ?? Sequence,
                new[] { 2, 6 },
                programSplits,
                offset,
                cycleLength: 100,
                distanceToNextLocation: 100,
                distanceToPreviousLocation: 100,
                isLastElement: false,
                isCoordPhasesMatchRoutePhases: coordinated);
        }

        private static List<IndianaEvent> ProgramSplits(short firstRingLeadingSplit = 20, short secondRingLeadingSplit = 10)
        {
            var splits = new short[] { firstRingLeadingSplit, 50, 15, 15, secondRingLeadingSplit, 60, 15, 15 };
            return splits.Select((split, index) => Event(0, (short)(134 + index), split)).ToList();
        }

        private static List<IndianaEvent> AllPhaseCycles()
        {
            var greenSeconds = new double[] { 8, 40, 12, 20, 6, 50, 10, 20 };
            return greenSeconds.SelectMany((green, index) => Cycles(index + 1, green)).ToList();
        }

        private static List<IndianaEvent> Cycles(int phaseNumber, params double[] greenSeconds)
            => Cycles(phaseNumber, greenSeconds, overlap: false);

        private static List<IndianaEvent> Cycles(int phaseNumber, double greenSeconds, bool overlap)
            => Cycles(phaseNumber, new[] { greenSeconds }, overlap);

        private static List<IndianaEvent> Cycles(int phaseNumber, double[] greenSeconds, bool overlap)
        {
            var events = new List<IndianaEvent>();
            for (var i = 0; i < greenSeconds.Length; i++)
            {
                var seconds = i * 100;
                events.Add(Event(seconds, overlap ? (short)61 : (short)1, (short)phaseNumber));
                events.Add(Event(seconds + greenSeconds[i], overlap ? (short)63 : (short)8, (short)phaseNumber));
                events.Add(Event(seconds + greenSeconds[i] + 4, overlap ? (short)64 : (short)9, (short)phaseNumber));
            }
            events.Add(Event(greenSeconds.Length * 100, overlap ? (short)61 : (short)1, (short)phaseNumber));
            return events;
        }

        private static IndianaEvent Event(double seconds, short code, short parameter)
            => new()
            {
                LocationIdentifier = "1001",
                Timestamp = Start.AddSeconds(seconds),
                EventCode = code,
                EventParam = parameter
            };
    }
}
