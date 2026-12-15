#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.TimeSpaceDiagram/TimeSpaceAverageService.cs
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
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using GreenToGreenCycle = Utah.Udot.Atspm.Business.Common.GreenToGreenCycle;

namespace Utah.Udot.Atspm.Business.TimeSpaceDiagram
{
    public class TimeSpaceAverageService
    {
        private const short PhaseEndRedClearanceEventCode = 11;
        private readonly CycleService _cycleService;
        private readonly Dictionary<int, short> phaseToProgramPhases = new Dictionary<int, short>()
        {
            { 1, 134 },
            { 2, 135 },
            { 3, 136 },
            { 4, 137 },
            { 5, 138 },
            { 6, 139 },
            { 7, 140 },
            { 8, 141},
        };

        public TimeSpaceAverageService(CycleService cycleService)
        {
            _cycleService = cycleService;
        }

        public TimeSpaceDiagramAverageResult GetChartData(
           TimeSpaceDiagramAverageOptions options,
           PhaseDetail phaseDetail,
           List<IndianaEvent> controllerEventLogs,
           int[][] sequence,
           int[] coordPhases,
           List<IndianaEvent> programSplits,
           int? offset,
           int? cycleLength,
           double distanceToNextLocation,
           double distanceToPreviousLocation,
           bool isLastElement,
           bool isCoordPhasesMatchRoutePhases
           )
        {
            int[] topSequence = sequence[0];
            int[] bottomSequence = sequence[1];
            int topSequenceIndex = getIndexOfCoordPhaseInSequence(topSequence, coordPhases);
            int bottomSequenceIndex = getIndexOfCoordPhaseInSequence(bottomSequence, coordPhases);

            var (selectedSequence, sequenceAdjustment, minimumTimeBeforeCoordinatedPhase) = CalculateSelectedSequenceAdjustment(topSequence,
                bottomSequence,
                programSplits,
                topSequenceIndex,
                bottomSequenceIndex,
                phaseDetail);
            var selectedPhase = phaseDetail.PhaseNumber;
            var programmedSplitEvent = programSplits.Find(s => s.EventCode == phaseToProgramPhases[selectedPhase]);
            if (programmedSplitEvent == null)
            {
                throw new NullReferenceException($"Error grabbing program split for phase {selectedPhase}");
            }
            int programmedSplit = programmedSplitEvent.EventParam;

            GreenToGreenCycle percentileSplitCycle = GetPercentileSplitCycle(options, controllerEventLogs, selectedPhase, phaseDetail.UseOverlap);
            if (offset == null)
            {
                throw new NullReferenceException("Error grabbing Offset");
            }

            if (cycleLength == null)
            {
                throw new NullReferenceException("Error grabbing CycleLength");
            }

            double startOfRefPoint;
            double? precedingPercentileSplits = null;

            if (isCoordPhasesMatchRoutePhases)
            {
                startOfRefPoint = CalculateStartOfRefPointForCoordPhases(offset.Value + sequenceAdjustment, programmedSplit, percentileSplitCycle);
            }
            else
            {
                (startOfRefPoint, precedingPercentileSplits) = CalculateStartOfRefPointForNonCoordPhases(options, offset.Value, selectedSequence, minimumTimeBeforeCoordinatedPhase, controllerEventLogs, phaseDetail);
            }
            var redClearanceSeconds = phaseDetail.UseOverlap
                ? null
                : GetRedClearanceDuration(percentileSplitCycle, controllerEventLogs, selectedPhase);
            var cycleEvents = CreateCyclesEvents(
                startOfRefPoint,
                options.StartDate.ToDateTime(options.EndTime),
                options.StartDate.ToDateTime(options.StartTime),
                cycleLength.Value,
                percentileSplitCycle,
                redClearanceSeconds);

            var greenTimeEventsResult = new List<DataPointWithDetectorCheckBase>();
            var speedLimit = options.SpeedLimit ?? phaseDetail.Approach.Mph ?? 0;

            if (speedLimit == 0)
            {
                throw new ArgumentNullException($"Speed not configured in route for all phases");
            }

            if (!isLastElement)
            {
                greenTimeEventsResult = TimeSpaceService.GetGreenTimeEvents(cycleEvents, speedLimit);
            }

            var phaseNumberSort = TimeSpaceService.GetPhaseSort(phaseDetail);
            return new TimeSpaceDiagramAverageResult(
                phaseDetail.Approach.Id,
                phaseDetail.Approach.Location.LocationIdentifier,
                options.StartDate.ToDateTime(options.StartTime),
                options.EndDate.ToDateTime(options.EndTime),
                phaseDetail.PhaseNumber,
                phaseDetail.Approach.DirectionType.Abbreviation,
                distanceToNextLocation,
                distanceToPreviousLocation,
                speedLimit,
                offset,
                programmedSplit,
                isCoordPhasesMatchRoutePhases,
                cycleLength,
                cycleEvents,
                greenTimeEventsResult)
            {
                RingOffset = percentileSplitCycle == null ? null : startOfRefPoint,
                RingAdjustment = sequenceAdjustment,
                PercentileSplitAdjustment = isCoordPhasesMatchRoutePhases && percentileSplitCycle != null
                    ? programmedSplit - (percentileSplitCycle.TotalGreenTime + percentileSplitCycle.TotalYellowTime)
                    : null,
                PrecedingPercentileSplits = precedingPercentileSplits,
                MinimumTimeBeforeCoordinatedPhase = minimumTimeBeforeCoordinatedPhase
            };
        }

        private (double ReferencePoint, double PrecedingPercentileSplits) CalculateStartOfRefPointForNonCoordPhases(TimeSpaceDiagramAverageOptions options,
            int offset,
            int[] selectedSequence,
            int minimumTimeBeforeCoordinatedPhase,
            List<IndianaEvent> controllerEventLogs,
            PhaseDetail phaseDetail)
        {
            var selectedPhaseIndex = Array.IndexOf(selectedSequence, phaseDetail.PhaseNumber);
            var sumOfPercentileSplits = GetSumOfPercentileSplits(options, selectedSequence, selectedPhaseIndex, controllerEventLogs);

            return (offset + sumOfPercentileSplits - minimumTimeBeforeCoordinatedPhase, sumOfPercentileSplits);
        }

        private double GetSumOfPercentileSplits(TimeSpaceDiagramAverageOptions options,
            int[] selectedSequence,
            int selectedPhaseIndex,
            List<IndianaEvent> controllerEventLogs)
        {
            double sumOfPercentileSplits = 0;
            for (int i = 0; i < selectedPhaseIndex; i++)
            {
                var phase = selectedSequence[i];
                // Ring sequences contain controller phases, even when the displayed movement is an overlap.
                var percentileSplit = GetPercentileSplitCycle(options, controllerEventLogs, phase, false);
                if (percentileSplit == null)
                {
                    throw new InvalidOperationException($"No complete cycle found for phase {phase} before route phase {selectedSequence[selectedPhaseIndex]}");
                }

                sumOfPercentileSplits += percentileSplit.TotalGreenTime + percentileSplit.TotalYellowTime;
            }

            return sumOfPercentileSplits;
        }

        private (int[] Sequence, int Adjustment, int MinimumTimeBeforeCoordinatedPhase) CalculateSelectedSequenceAdjustment(int[] topSequence,
            int[] bottomSequence,
            List<IndianaEvent> programSplits,
            int topSequenceIndex,
            int bottomSequenceIndex,
            PhaseDetail phaseDetail)
        {
            if (topSequenceIndex < 0 || bottomSequenceIndex < 0)
            {
                throw new ArgumentException("Each ring sequence must contain a coordinated phase");
            }

            var timeBeforeFirstPhase = CalculateSplitSumBeforePhase(topSequence, programSplits, topSequenceIndex);
            var timeBeforeSecondPhase = CalculateSplitSumBeforePhase(bottomSequence, programSplits, bottomSequenceIndex);

            // Both rings use the earliest programmed coordinated-phase start as their reference point.
            var minTimeBeforePhase = Math.Min(timeBeforeSecondPhase, timeBeforeFirstPhase);

            if (topSequence.Contains(phaseDetail.PhaseNumber))
            {
                return (topSequence, timeBeforeFirstPhase - minTimeBeforePhase, minTimeBeforePhase);
            }
            else if (bottomSequence.Contains(phaseDetail.PhaseNumber))
            {
                return (bottomSequence, timeBeforeSecondPhase - minTimeBeforePhase, minTimeBeforePhase);
            }

            throw new ArgumentException($"Route phase {phaseDetail.PhaseNumber} was not found in either ring sequence", nameof(phaseDetail));
        }

        private int getIndexOfCoordPhaseInSequence(int[] sequence, int[] coordPhases)
        {
            var index = Array.IndexOf(sequence, coordPhases[0]);
            if (index == -1)
            {
                index = Array.IndexOf(sequence, coordPhases[1]);
            }
            return index;
        }

        private List<CycleEventsDto> CreateCyclesEvents(double startOfGreen,
            DateTime end,
            DateTime start,
            int cycleLength,
            GreenToGreenCycle percentileSplitCycle,
            double? redClearanceSeconds)
        {
            List<GreenToGreenCycle> cycles = new List<GreenToGreenCycle>();
            var events = new List<CycleEventsDto>();
            if (percentileSplitCycle == null)
            {
                return events;
            }
            var startTime = start.AddSeconds(startOfGreen);
            var greenTime = percentileSplitCycle.TotalGreenTime;
            var yellowTime = percentileSplitCycle.TotalYellowTime;
            var redTime = cycleLength - (greenTime + yellowTime) > 0 ? cycleLength - (greenTime + yellowTime) : percentileSplitCycle.TotalRedTime;



            while (startTime <= end.AddMinutes(2))
            {
                var startOfYellowTime = startTime.AddSeconds(greenTime);
                var startOfRedTime = startOfYellowTime.AddSeconds(yellowTime);
                var startOfLastGreenTime = startOfRedTime.AddSeconds(redTime);

                cycles.Add(new GreenToGreenCycle(startTime, startOfYellowTime, startOfRedTime, startOfLastGreenTime));
                startTime = startOfLastGreenTime;
            }

            for (int i = 0; i < cycles.Count; i++)
            {
                var cycle = cycles[i];

                events.Add(new CycleEventsDto(cycle.StartTime, 1));
                events.Add(new CycleEventsDto(cycle.YellowEvent, 8));
                events.Add(new CycleEventsDto(cycle.RedEvent, 9));
                if (redClearanceSeconds.HasValue && redClearanceSeconds.Value < cycle.TotalRedTime)
                {
                    events.Add(new CycleEventsDto(
                        cycle.RedEvent.AddSeconds(redClearanceSeconds.Value),
                        PhaseEndRedClearanceEventCode));
                }
            }


            return events;
        }

        private int GetPhaseToCalculateEventsFor(int[] topSequence, int[] bottomSequence, List<IndianaEvent> programSplits, int topSequenceIndex, int bottomSequenceIndex)
        {
            var timeBeforeFirstPhase = CalculateSplitSumBeforePhase(topSequence, programSplits, topSequenceIndex);
            var timeBeforeSecondPhase = CalculateSplitSumBeforePhase(bottomSequence, programSplits, bottomSequenceIndex);

            return timeBeforeFirstPhase < timeBeforeSecondPhase ? topSequence[topSequenceIndex] : bottomSequence[bottomSequenceIndex];
        }

        private int CalculateSplitSumBeforePhase(int[] sequence, List<IndianaEvent> programSplits, int phaseIndex)
        {
            var timeBeforePhase = 0;
            for (var i = 0; i < phaseIndex; i++)
            {
                var phase = sequence[i];
                var programPhase = phaseToProgramPhases[phase];
                var programSplitEvent = programSplits.Find(s => s.EventCode == programPhase);
                if (programSplitEvent == null)
                {
                    throw new NullReferenceException($"Error grabbing program split for phase {phase}");
                }

                timeBeforePhase += programSplitEvent.EventParam;
            }
            return timeBeforePhase;
        }

        private GreenToGreenCycle GetPercentileSplitCycle(TimeSpaceDiagramAverageOptions options, List<IndianaEvent> controllerEventLogs, int phaseToCalculateEventsFor, bool overlap)
        {
            // Cycle detection requires consecutive green/yellow/red/green indications.
            var cycleEventCodes = overlap
                ? new List<short> { 61, 63, 64 }
                : new List<short> { 1, 8, 9 };
            var events = TimeSpaceService.GetEvents(phaseToCalculateEventsFor, controllerEventLogs, cycleEventCodes);
            var cycles = _cycleService.GetGreenToGreenCycles(options.StartDate.ToDateTime(options.StartTime), options.EndDate.ToDateTime(options.EndTime), events);

            cycles.Sort((x, y) => x.TotalGreenTime.CompareTo(y.TotalGreenTime));

            if (cycles.Count <= 0)
            {
                return null;
            }
            int medianIndex = cycles.Count / 2;
            if (medianIndex < 0)
            {
                return null;
            }

            return cycles[medianIndex];
        }

        private double? GetRedClearanceDuration(
            GreenToGreenCycle cycle,
            List<IndianaEvent> controllerEventLogs,
            int phaseNumber)
        {
            if (cycle == null)
            {
                return null;
            }

            var endRedClearanceEvent = controllerEventLogs
                .Where(e => e.EventCode == PhaseEndRedClearanceEventCode
                    && e.EventParam == phaseNumber
                    && e.Timestamp >= cycle.RedEvent
                    && e.Timestamp < cycle.EndTime)
                .OrderBy(e => e.Timestamp)
                .FirstOrDefault();

            return endRedClearanceEvent == null
                ? null
                : (endRedClearanceEvent.Timestamp - cycle.RedEvent).TotalSeconds;
        }

        private double CalculateStartOfRefPointForCoordPhases(int offset, int programmedSplit, GreenToGreenCycle percentileSplit)
        {
            if (percentileSplit == null)
            {
                return offset - programmedSplit;
            }
            return offset - (percentileSplit.TotalGreenTime + percentileSplit.TotalYellowTime - programmedSplit);
        }
    }
}
