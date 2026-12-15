#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.TimeSpaceDiagram/TimeSpaceDiagramAverageResult.cs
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

using Utah.Udot.Atspm.Business.Common;

namespace Utah.Udot.Atspm.Business.TimeSpaceDiagram
{
    public class TimeSpaceDiagramAverageResult : ApproachResult
    {
        public TimeSpaceDiagramAverageResult(
            int approachId,
            string locationId,
            DateTime start,
            DateTime end,
            int phaseNumber,
            string direction,
            double distanceToNextLocation,
            double distanceToPreviousLocation,
            int speed,
            double? offset,
            int programmedSplit,
            bool coordinatedPhases,
            int? cycleLength,
            List<CycleEventsDto> cycleAllEvents,
            List<DataPointWithDetectorCheckBase> greenTimeEvents) : base(approachId, locationId, start, end)
        {
            PhaseNumber = phaseNumber;
            Direction = direction;
            DistanceToNextLocation = distanceToNextLocation;
            Speed = speed;
            Offset = offset;
            ProgrammedSplit = programmedSplit;
            CoordinatedPhases = coordinatedPhases;
            CycleLength = cycleLength;
            CycleAllEvents = cycleAllEvents;
            GreenTimeEvents = greenTimeEvents;
        }

        public bool CoordinatedPhases { get; set; }
        public int PhaseNumber { get; set; }
        public int Speed { get; set; }
        public double? Offset { get; }
        /// <summary>Calculated green start in seconds from the chart origin, before any user shift.</summary>
        public double? RingOffset { get; set; }
        public int? RingAdjustment { get; set; }
        public double? PercentileSplitAdjustment { get; set; }
        public double? PrecedingPercentileSplits { get; set; }
        public int? MinimumTimeBeforeCoordinatedPhase { get; set; }
        public int ProgrammedSplit { get; set; }
        public string PhaseType { get; set; }
        public int? CycleLength { get; }
        public string Direction { get; set; }
        public double DistanceToNextLocation { get; set; }
        public double DistanceToPreviousLocation { get; set; }
        public int Order { get; set; }
        public List<CycleEventsDto> CycleAllEvents { get; set; }
        public List<DataPointWithDetectorCheckBase> GreenTimeEvents { get; set; }
    }
}
