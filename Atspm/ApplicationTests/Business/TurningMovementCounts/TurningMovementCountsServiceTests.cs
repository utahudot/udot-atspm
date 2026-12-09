#region license
// Copyright 2026 Utah Departement of Transportation
// for ApplicationTests - Utah.Udot.Atspm.ApplicationTests.Business.TurningMovementCounts/TurningMovementCountsServiceTests.cs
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
using System.Threading.Tasks;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Business.TurningMovementCounts;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.TurningMovementCounts
{
    public class TurningMovementCountsServiceTests
    {
        private static readonly DateTime Start = new DateTime(2026, 9, 8, 8, 0, 0);

        private static Detector Detector(int channel, string lane, LaneTypes laneType = LaneTypes.V)
        {
            return new Detector { Id = channel, DetectorChannel = channel, LaneIdentifiers = lane == null ? [] : [lane], LaneType = laneType, MovementType = MovementTypes.T };
        }

        private static IndianaEvent Event(int channel, DateTime timestamp, short code = 82)
        {
            return new IndianaEvent { EventParam = (short)channel, Timestamp = timestamp, EventCode = code };
        }

        private static Task<TurningMovementCountsLanesResult> Calculate(List<Detector> detectors, List<IndianaEvent> events, int binSize = 15)
        {
            return new TurningMovementCountsService().GetChartData(detectors, LaneTypes.V, "Thru", DirectionTypes.NB,
                new TurningMovementCountsOptions { Start = Start, End = Start.AddHours(1), BinSize = binSize },
                events, new List<Plan>(), "1", "Test location");
        }

        [Theory]
        [InlineData(5)]
        [InlineData(15)]
        [InlineData(30)]
        [InlineData(60)]
        public async Task LaneCountsAreIndependentOfBinSizeAndActivations(int binSize)
        {
            var detectors = new List<Detector> { Detector(1, "1"), Detector(2, "1"), Detector(3, "1"), Detector(4, "2") };
            var events = new List<IndianaEvent>
            {
                Event(1, Start.AddMinutes(1)), Event(1, Start.AddMinutes(2)),
                Event(2, Start.AddMinutes(3)), Event(4, Start.AddMinutes(31))
            };
            var result = await Calculate(detectors, events, binSize);

            Assert.Equal(4, result.DetectorCount);
            Assert.Equal(4, result.TotalVolume);
            Assert.Equal(2, result.Lanes.Count);
            var laneOne = result.Lanes.Single(l => l.LaneIdentifiers.SequenceEqual(["1"]));
            var laneTwo = result.Lanes.Single(l => l.LaneIdentifiers.SequenceEqual(["2"]));
            Assert.Equal(3, laneOne.DetectorCount);
            Assert.Equal(1, laneTwo.DetectorCount);
            Assert.Equal(3 * (60 / binSize), laneOne.Volume.Sum(v => v.Value));
            Assert.Equal(60 / binSize, laneTwo.Volume.Sum(v => v.Value));
            Assert.Equal(60 / binSize, result.TotalVolumes.Count);
            Assert.Equal(2.0 / 3, result.LaneUtilizationFactor);
            for (var i = 0; i < result.TotalVolumes.Count; i++)
                Assert.Equal(result.TotalVolumes[i].Value * (60 / binSize), result.Lanes.Sum(l => l.Volume[i].Value));
        }

        [Fact]
        public async Task EventsAtBinBoundariesAreCountedOnceAndUnrelatedEventsAreExcluded()
        {
            var events = new List<IndianaEvent>
            {
                Event(1, Start.AddTicks(-1)), Event(1, Start), Event(2, Start.AddMinutes(15).AddTicks(-1)),
                Event(1, Start.AddMinutes(15)), Event(2, Start.AddMinutes(30)), Event(1, Start.AddHours(1).AddTicks(-1)),
                Event(2, Start.AddHours(1)), Event(99, Start.AddMinutes(1)), Event(1, Start.AddMinutes(1), 81)
            };
            var result = await Calculate(new List<Detector> { Detector(1, "1"), Detector(2, "1") }, events);

            Assert.Equal(2, result.DetectorCount);
            Assert.Equal(5, result.TotalVolume);
            Assert.Equal(new[] { 2, 1, 1, 1 }, result.TotalVolumes.Select(v => v.Value));
            Assert.Equal(new[] { 8, 4, 4, 4 }, Assert.Single(result.Lanes).Volume.Select(v => v.Value));
            Assert.Equal(2, result.Lanes[0].DetectorCount);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("7")]
        [InlineData("Bus")]
        public async Task ExplicitLaneIdentifiersArePreservedAlongsideUnassignedChannels(string explicitLane)
        {
            var detectors = new List<Detector> { Detector(1, null), Detector(2, explicitLane) };
            var result = await Calculate(detectors, new List<IndianaEvent> { Event(1, Start), Event(2, Start) });
            Assert.Equal(2, result.Lanes.Count);
            Assert.Contains(result.Lanes, lane => lane.LaneIdentifiers.Count == 0);
            Assert.Contains(result.Lanes, lane => lane.LaneIdentifiers.SequenceEqual([explicitLane]));
            Assert.All(result.Lanes, lane => Assert.Equal(1, lane.DetectorCount));
            Assert.Empty(detectors[0].LaneIdentifiers);
            Assert.Equal(new[] { explicitLane }, detectors[1].LaneIdentifiers);
            Assert.Null(result.LaneUtilizationFactor);
        }

        [Fact]
        public async Task NoMatchingActivationsKeepsDetectorMetadataAndZeroVolumes()
        {
            var result = await Calculate(new List<Detector> { Detector(1, null), Detector(2, null) },
                new List<IndianaEvent> { Event(99, Start) });
            Assert.Equal(2, result.DetectorCount);
            Assert.Equal(2, Assert.Single(result.Lanes).DetectorCount);
            Assert.Empty(result.Lanes[0].LaneIdentifiers);
            Assert.Equal(0, result.TotalVolume);
            Assert.All(result.TotalVolumes, v => Assert.Equal(0, v.Value));
            Assert.Null(result.LaneUtilizationFactor);
            Assert.Null(result.PeakHourFactor);
        }

        [Fact]
        public async Task EmptyEventListKeepsConfiguredDetectorMetadata()
        {
            var result = await Calculate([Detector(1, "Bus")], []);
            Assert.Equal(1, result.DetectorCount);
            Assert.Equal(new[] { "Bus" }, Assert.Single(result.Lanes).LaneIdentifiers);
            Assert.Equal(0, result.TotalVolume);
            Assert.Null(result.LaneUtilizationFactor);
        }

        [Fact]
        public async Task NoEligibleLaneTypePreservesExistingNoResultBehavior()
        {
            Assert.Null(await Calculate(new List<Detector> { Detector(1, null, LaneTypes.Bike) }, new List<IndianaEvent> { Event(1, Start) }));
            Assert.Null(await Calculate(new List<Detector>(), new List<IndianaEvent> { Event(1, Start) }));
        }

        [Fact]
        public async Task SharedAndOverlappingAssignmentsKeepEachChannelVolumeOnce()
        {
            var first = Detector(1, null);
            first.LaneIdentifiers = ["2", " A ", "a"];
            var duplicateChannel = Detector(1, null);
            duplicateChannel.LaneIdentifiers = ["a", "2"];
            var second = Detector(2, null);
            second.LaneIdentifiers = ["a", "2"];
            var overlap = Detector(3, null);
            overlap.LaneIdentifiers = ["2", "3"];
            var unassigned = Detector(4, null);
            var conflicting = Detector(4, "2");
            var events = Enumerable.Range(1, 4).Select(channel => Event(channel, Start.AddMinutes(channel))).ToList();

            var result = await Calculate([first, duplicateChannel, second, overlap, unassigned, conflicting], events);
            var baseline = await Calculate([Detector(1, "1"), Detector(2, "2"), Detector(3, "3"), Detector(4, "4")], events);

            Assert.Equal(4, result.DetectorCount);
            Assert.Equal(3, result.Lanes.Count);
            Assert.Equal(2, result.Lanes.Single(lane => lane.LaneIdentifiers.SequenceEqual(["2", "A"])).DetectorCount);
            Assert.Equal(1, result.Lanes.Single(lane => lane.LaneIdentifiers.SequenceEqual(["2", "3"])).DetectorCount);
            Assert.Equal(1, result.Lanes.Single(lane => lane.LaneIdentifiers.Count == 0).DetectorCount);
            Assert.Equal(baseline.TotalVolume, result.TotalVolume);
            Assert.Equal(baseline.PeakHourVolume, result.PeakHourVolume);
            Assert.Equal(baseline.PeakHourFactor, result.PeakHourFactor);
            Assert.Equal(baseline.TotalVolumes.Select(point => point.Value), result.TotalVolumes.Select(point => point.Value));
            Assert.Null(result.LaneUtilizationFactor);
        }
    }
}
