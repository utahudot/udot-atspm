#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.Common/DetectionService.cs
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

using System.Globalization;
using System.Net;
using Utah.Udot.Atspm.Business.TimingAndActuation;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Utility;
using Utah.Udot.NetStandardToolkit.Extensions;

namespace Utah.Udot.Atspm.Business.Common
{

    public class DetectionService
    {

        public DetectionService()
        {
        }

        public List<DetectorEventDto> GetDetectionEvents(
            Approach approach,
            DateTime start,
            DateTime end,
            List<IndianaEvent> controllerEventLogs,
            DetectionTypes detectionType
            )
        {
            var DetEvents = new List<DetectorEventDto>();
            var localSortedDetectors = approach.Detectors
                .Where(detector => detector.DetectionTypes.Any(type => type.Id == detectionType))
                .Select(detector => new
                {
                    Detector = detector,
                    LaneIdentifiers = NormalizedStringListToJsonValueConverter.Normalize(detector.LaneIdentifiers)
                })
                .OrderByDescending(row => row.Detector.MovementType.GetDisplayAttribute()?.Order)
                .ThenByDescending(row => GetFirstNumericLane(row.LaneIdentifiers))
                .ThenByDescending(row => row.LaneIdentifiers.FirstOrDefault(), StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Detector.DetectorChannel);
            var detectorActivationCodes = new List<short> { 81, 82 };
            foreach (var row in localSortedDetectors)
            {
                var detector = row.Detector;
                var filteredEvents = controllerEventLogs.Where(c => detectorActivationCodes.Contains(c.EventCode)
                                                                    && c.EventParam == detector.DetectorChannel
                                                                    && c.Timestamp >= start
                                                                    && c.Timestamp <= end).ToList();
                var laneText = string.Join(", ", row.LaneIdentifiers);
                // Priority Details renders this label in an HTML tooltip.
                if (detectionType == DetectionTypes.PP)
                    laneText = WebUtility.HtmlEncode(laneText);
                var laneLabel = row.LaneIdentifiers.Count switch
                {
                    0 => "",
                    1 => $" lane {laneText}",
                    _ => $" lanes {laneText}"
                };
                var distanceLabel = detector.DistanceFromStopBar.HasValue ? $" ({detector.DistanceFromStopBar} ft)" : "";
                var label = $"{detectionType.GetDisplayAttribute()?.Name}{distanceLabel}, {detector.MovementType}{laneLabel}, ch {detector.DetectorChannel}";

                if (filteredEvents.Count > 0)
                {
                    var detectorEvents = new List<DetectorEventBase>();
                    for (var i = 0; i < filteredEvents.Count; i++)
                    {
                        if (i == 0 && filteredEvents[i].EventCode == 81)
                        {
                            detectorEvents.Add(new DetectorEventBase(null, filteredEvents[i].Timestamp));
                        }
                        else if (i + 1 == filteredEvents.Count && filteredEvents[i].EventCode == 81)
                        {
                            detectorEvents.Add(new DetectorEventBase(null, filteredEvents[i].Timestamp));
                        }
                        else if (i + 1 == filteredEvents.Count && filteredEvents[i].EventCode == 82)
                        {
                            detectorEvents.Add(new DetectorEventBase(filteredEvents[i].Timestamp, null));
                        }
                        else if (filteredEvents[i].EventCode == 82 && filteredEvents[i + 1].EventCode == 81)
                        {
                            detectorEvents.Add(new DetectorEventBase(filteredEvents[i].Timestamp, filteredEvents[i + 1].Timestamp));
                            i++;
                        }
                        else if (filteredEvents[i].EventCode == 81 && filteredEvents[i + 1].EventCode == 81)
                        {
                            detectorEvents.Add(new DetectorEventBase(null, filteredEvents[i + 1].Timestamp));
                        }
                        else if (filteredEvents[i].EventCode == 82 && filteredEvents[i + 1].EventCode == 82)
                        {
                            detectorEvents.Add(new DetectorEventBase(filteredEvents[i + 1].Timestamp, null));
                        }
                    }
                    DetEvents.Add(new DetectorEventDto(label, detectorEvents));
                }

                else if (filteredEvents.Count == 0)
                {
                    var e = new DetectorEventBase(start.AddSeconds(-10), start.AddSeconds(-9));

                    var list = new List<DetectorEventBase>
                    {
                        e
                    };
                    DetEvents.Add(new DetectorEventDto(label, list));
                }
            }
            return DetEvents;
        }

        private static int? GetFirstNumericLane(IReadOnlyList<string> laneIdentifiers) =>
            int.TryParse(laneIdentifiers.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lane)
                ? lane
                : null;
    }
}
