#region license
// Copyright 2026 Utah Departement of Transportation
// for ConfigApi - Utah.Udot.Atspm.ConfigApi.Services/SignalTemplateService.cs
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
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.Atspm.TempExtensions;
using Utah.Udot.Atspm.ValueObjects;

namespace Utah.Udot.Atspm.ConfigApi.Services
{
    public class SignalTemplateService : ISignalTemplateService
    {
        private readonly IApproachRepository _approachRepository;
        private readonly ILocationRepository _locationRepository;
        private readonly IDetectionTypeRepository _detectionTypeRepository;
        private readonly IEventLogRepository _eventLogRepository;
        private readonly IConfiguration _configuration;

        public SignalTemplateService(ILocationRepository locationRepository, IApproachRepository approachRepository, IDetectionTypeRepository detectionTypeRepository, IEventLogRepository eventLogRepository, IConfiguration configuration)
        {
            _approachRepository = approachRepository;
            _detectionTypeRepository = detectionTypeRepository;
            _locationRepository = locationRepository;
            _eventLogRepository = eventLogRepository;
            _configuration = configuration;
        }

        //Sync signal: From the data in the database return a list of phases and detector channels that are in the logs and compare the newly created signal.
        //Remove any phases or channels that dont exist on the signal, provide a list of non configured event phases. .
        public async Task<TemplateLocationModifiedDto> SyncNewLocationDetectorsAndApproaches(int locationId, DateOnly? date = null)
        {
            var end = DateTime.Now;
            var start = end.Date.AddDays(-1);
            var sourceLocation = _locationRepository.GetVersionByIdDetached(locationId);
            if (sourceLocation != null)
            {
                // Local archive reviews can pin particular locations to the supplied event day.
                var archiveSetting = _configuration[$"Reconciliation:ArchiveDates:{sourceLocation.LocationIdentifier}"];
                var useArchive = DateOnly.TryParseExact(archiveSetting, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var archiveDate);
                var selectedDay = date ?? (useArchive ? archiveDate : (DateOnly?)null);
                if (selectedDay is { } day)
                {
                    start = day.ToDateTime(TimeOnly.MinValue);
                    end = start.AddDays(1);
                }
                var compressedLocationsEvents = await _eventLogRepository
                    .GetData<IndianaEvent>(sourceLocation.LocationIdentifier, start, end)
                    .ToListAsync();
                var indianaEvents = compressedLocationsEvents.SelectMany(s => s.Data);
                if (selectedDay.HasValue)
                {
                    var eventsInDay = indianaEvents.Where(item => item.Timestamp >= start && item.Timestamp < end).ToList();
                    if (eventsInDay.Count == 0)
                        return new TemplateLocationModifiedDto
                        {
                            Id = sourceLocation.Id.ToString(),
                            LocationId = sourceLocation.Id,
                            ReconciliationWarnings = new() { "No controller events were found for the selected date." }
                        };
                    indianaEvents = eventsInDay;
                }
                var report = ModifyLocationWithEvents(sourceLocation, indianaEvents);
                if (useArchive && selectedDay == archiveDate)
                    report.ReconciliationWarnings.Insert(0, $"This comparison uses the {archiveDate.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)} controller event archive.");
                return report;
            }
            else
            {
                throw new ArgumentException($"{locationId} is not a valid Location");
            }
        }

        public static TemplateLocationModifiedDto ModifyLocationWithEvents(Location sourceLocation, IEnumerable<IndianaEvent> indianaEvents)
        {
            // Phase and overlap identifiers are separate namespaces. A matching number
            // in the other namespace must never validate a configured assignment.
            var events = indianaEvents.ToList();
            var protectedOrPermissivePhasesInUse = events.Where(e => e.EventCode is 1 or 8 or 11)
                .Select(e => e.EventParam).ToHashSet();
            var overlapPhasesInUse = events.Where(e => e.EventCode >= 61 && e.EventCode <= 64)
                .Select(e => e.EventParam).ToHashSet();
            var pedestrianPhasesInUse = events.Where(e => e.EventCode is 21 or 22 or 23)
                .Select(e => e.EventParam).ToHashSet();
            var pedestrianOverlapsInUse = events.Where(e => e.EventCode >= 67 && e.EventCode <= 69)
                .Select(e => e.EventParam).ToHashSet();
            var detectorActivations = events.Where(e => e.EventCode == 82)
                .GroupBy(e => e.EventParam).ToDictionary(group => group.Key, group => group.Count());
            var detectorChannelsInUse = detectorActivations.Keys.ToHashSet();
            var detectorActivationCounts = sourceLocation.Approaches.SelectMany(a => a.Detectors)
                .Select(d => d.DetectorChannel).Distinct().ToDictionary(channel => channel,
                    channel => channel is >= short.MinValue and <= short.MaxValue
                        ? detectorActivations.GetValueOrDefault((short)channel) : 0);
            var warnings = new List<string>();
            var fyaIdentifiers = events.Where(e => e.EventCode is 32 or 33)
                .Select(e => e.EventParam).Distinct().OrderBy(p => p).ToList();
            if (fyaIdentifiers.Count > 0)
            {
                // FYA indicates permissive operation, not whether protected service also
                // exists. Keep the reported identifiers without assuming a phase mapping.
                warnings.Add($"Flashing yellow arrow (FYA) events were observed for identifiers {string.Join(", ", fyaIdentifiers)}. Review the left-turn configuration manually to ensure the protected/permissive assignments and overlap settings are correct.");
            }

            // A null pedestrian assignment inherits the regular protected phase in
            // one-to-one mode. Pedestrian evidence can still retain the approach.
            int? PedestrianPhase(Approach approach)
            {
                if (approach.PedestrianPhaseNumber.HasValue)
                    return approach.PedestrianPhaseNumber;
                if (sourceLocation.PedsAre1to1 && !approach.IsProtectedPhaseOverlap && !approach.IsPedestrianPhaseOverlap)
                    return approach.ProtectedPhaseNumber;
                return null;
            }

            bool Observed(int? number, bool overlap, bool pedestrian = false)
            {
                if (!number.HasValue) return false;
                if (pedestrian)
                    return overlap
                        ? pedestrianOverlapsInUse.Contains((short)number.Value)
                        : pedestrianPhasesInUse.Contains((short)number.Value);
                return overlap
                    ? overlapPhasesInUse.Contains((short)number.Value)
                    : protectedOrPermissivePhasesInUse.Contains((short)number.Value);
            }

            void CheckAssignment(int approachId, string role, int? number, bool overlap,
                ICollection<MissingPhaseAssignmentDto> missingAssignments, bool pedestrian = false)
            {
                // Report each field independently even when another phase or detector
                // keeps the approach active. Zero means unassigned, not a missing phase.
                if (number > 0 && !Observed(number, overlap, pedestrian))
                    missingAssignments.Add(new MissingPhaseAssignmentDto
                    {
                        ApproachId = approachId, Role = role,
                        PhaseNumber = number.Value, IsOverlap = overlap
                    });
            }

            var missingAssignments = new List<MissingPhaseAssignmentDto>();
            var throughApproaches = sourceLocation.Approaches.Where(approach =>
                !approach.IsProtectedPhaseOverlap && approach.ProtectedPhaseNumber > 0 &&
                approach.HasThroughDetectors() && Observed(approach.ProtectedPhaseNumber, false)).ToArray();
            foreach (var approach in sourceLocation.Approaches)
            {
                CheckAssignment(approach.Id, "protected", approach.ProtectedPhaseNumber, approach.IsProtectedPhaseOverlap, missingAssignments);
                CheckAssignment(approach.Id, "permissive", approach.PermissivePhaseNumber, approach.IsPermissivePhaseOverlap, missingAssignments);
                if (!sourceLocation.PedsAre1to1)
                    CheckAssignment(approach.Id, "pedestrian", approach.PedestrianPhaseNumber, approach.IsPedestrianPhaseOverlap, missingAssignments, pedestrian: true);
            }
            foreach (var assignment in missingAssignments.Where(item => item.Role == "protected" && !item.IsOverlap))
            {
                var turn = sourceLocation.Approaches.First(approach => approach.Id == assignment.ApproachId);
                if (turn.HasThroughDetectors() ||
                    !turn.Detectors.Any(detector => detector.DateDisabled == null && detector.MovementType == MovementTypes.L))
                    continue;

                var options = throughApproaches.Where(approach => approach.Id != turn.Id).ToArray();
                if (options.Length == 0)
                    continue;

                var sameDirection = options.Where(approach => turn.DirectionTypeId != DirectionTypes.NA &&
                    approach.DirectionTypeId == turn.DirectionTypeId).ToArray();
                assignment.PermissiveConversion = new PermissiveConversionDto(
                    options.Select(approach => new PermissivePhaseOptionDto(
                        approach.Id, approach.ProtectedPhaseNumber, approach.Description,
                        approach.FindOpposingThroughPhase(sourceLocation.Approaches))).ToArray(),
                    sameDirection.Length == 1 ? sameDirection[0].Id : null);
            }

            var newVersion = (Location)sourceLocation.Clone();
            bool ApproachObserved(Approach approach) =>
                Observed(approach.ProtectedPhaseNumber, approach.IsProtectedPhaseOverlap) ||
                Observed(approach.PermissivePhaseNumber, approach.IsPermissivePhaseOverlap) ||
                Observed(PedestrianPhase(approach), approach.IsPedestrianPhaseOverlap, pedestrian: true) ||
                // Preserve approaches supported by detector activity even when no phase
                // transition occurred in the observation window.
                approach.Detectors.Any(d => detectorChannelsInUse.Contains((short)d.DetectorChannel));
            var removedApproaches = newVersion.Approaches.Where(a => !ApproachObserved(a)).ToList();
            newVersion.Approaches = newVersion.Approaches.Where(ApproachObserved).ToList();
            var removedDetectors = new List<string>();

            foreach (var approach in newVersion.Approaches)
            {
                removedDetectors.AddRange(approach.Detectors
                    .Where(det => !detectorChannelsInUse.Contains((short)det.DetectorChannel))
                    .Select(det => det.DetectorChannel.ToString())
                    .ToList());

                approach.Detectors = approach.Detectors
                    .Where(det => detectorChannelsInUse.Contains((short)det.DetectorChannel))
                    .ToList();
            }

            // Step 2: Collect all detectorChannels attached to any approach
            var usedDetectorChannels = newVersion.Approaches
                .SelectMany(approach => approach.Detectors.Select(det => (short)det.DetectorChannel))
                .Distinct()
                .ToList();

            // Step 3: Find all detectorChannels from the input array that are not attached to any approach
            var unattachedDetectorChannels = detectorChannelsInUse.Except(usedDetectorChannels).ToList();

            var usedProtectedOrPermissivePhases = newVersion.Approaches.SelectMany(a => new int?[]
                {
                    a.IsProtectedPhaseOverlap ? null : a.ProtectedPhaseNumber,
                    a.IsPermissivePhaseOverlap ? null : a.PermissivePhaseNumber
                }).Where(p => p.HasValue).Select(p => (short)p.Value).ToHashSet();
            var unattachedProtectedOrPermissivePhases = protectedOrPermissivePhasesInUse.Except(usedProtectedOrPermissivePhases).OrderBy(p => p).ToList();

            // Each field has its own overlap flag; one flagged field must not consume
            // the regular phase number from another field on the same approach.
            var usedOverlapPhases = newVersion.Approaches.SelectMany(a => new int?[]
                {
                    a.IsProtectedPhaseOverlap ? a.ProtectedPhaseNumber : null,
                    a.IsPermissivePhaseOverlap ? a.PermissivePhaseNumber : null
                }).Where(p => p.HasValue).Select(p => (short)p.Value).ToHashSet();
            var unattachedOverlapPhases = overlapPhasesInUse.Except(usedOverlapPhases).OrderBy(p => p).ToList();
            var unattachedPedestrianPhases = new List<short>();
            if (!sourceLocation.PedsAre1to1)
            {
                var usedPedestrianPhases = newVersion.Approaches.Where(a => !a.IsPedestrianPhaseOverlap)
                    .Select(PedestrianPhase).Where(p => p > 0).Select(p => (short)p.Value);
                unattachedPedestrianPhases = pedestrianPhasesInUse.Except(usedPedestrianPhases).OrderBy(p => p).ToList();
                foreach (var phase in unattachedPedestrianPhases)
                    warnings.Add($"Pedestrian phase {phase} was observed without a configured pedestrian phase assignment. Review the crosswalk mapping and one-to-one pedestrian setting manually; do not add it as a vehicle phase.");
                var usedPedestrianOverlaps = newVersion.Approaches.Where(a => a.IsPedestrianPhaseOverlap)
                    .Select(PedestrianPhase).Where(p => p > 0).Select(p => (short)p.Value);
                foreach (var overlap in pedestrianOverlapsInUse.Except(usedPedestrianOverlaps).OrderBy(p => p))
                    warnings.Add($"Pedestrian overlap {overlap} was observed without a configured pedestrian overlap assignment. Review the crosswalk mapping manually; do not add it as a vehicle phase.");
            }

            return new TemplateLocationModifiedDto
            {
                Id = sourceLocation.Id.ToString(),
                LocationId = newVersion.Id,
                ReconciliationWarnings = warnings,
                MissingPhaseAssignments = missingAssignments,
                LoggedButUnusedProtectedOrPermissivePhases = unattachedProtectedOrPermissivePhases,
                LoggedButUnusedOverlapPhases = unattachedOverlapPhases,
                LoggedButUnusedPedestrianPhases = unattachedPedestrianPhases,
                LoggedButUnusedDetectorChannels = unattachedDetectorChannels,
                RemovedDetectors = removedDetectors,
                DetectorActivationCounts = detectorActivationCounts,
                RemovedApproachIds = removedApproaches.Select(i => i.Id).ToList(),
            };
        }
    }
}
