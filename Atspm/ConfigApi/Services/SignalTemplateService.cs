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

using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.Atspm.ValueObjects;

namespace Utah.Udot.Atspm.ConfigApi.Services
{
    public class SignalTemplateService : ISignalTemplateService
    {
        private readonly IApproachRepository _approachRepository;
        private readonly ILocationRepository _locationRepository;
        private readonly IDetectionTypeRepository _detectionTypeRepository;
        private readonly IEventLogRepository _eventLogRepository;

        public SignalTemplateService(ILocationRepository locationRepository, IApproachRepository approachRepository, IDetectionTypeRepository detectionTypeRepository, IEventLogRepository eventLogRepository)
        {
            _approachRepository = approachRepository;
            _detectionTypeRepository = detectionTypeRepository;
            _locationRepository = locationRepository;
            _eventLogRepository = eventLogRepository;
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
                if (date is { } day)
                {
                    start = day.ToDateTime(TimeOnly.MinValue);
                    end = start.AddDays(1);
                }
                var compressedLocationsEvents = await _eventLogRepository
                    .GetData<IndianaEvent>(sourceLocation.LocationIdentifier, start, end)
                    .ToListAsync();
                var indianaEvents = compressedLocationsEvents.SelectMany(s => s.Data);
                if (date.HasValue)
                    indianaEvents = indianaEvents.Where(item => item.Timestamp >= start && item.Timestamp < end);
                return ModifyLocationWithEvents(sourceLocation, indianaEvents);
            }
            else
            {
                throw new ArgumentException($"{locationId} is not a valid Location");
            }
        }

        public static TemplateLocationModifiedDto ModifyLocationWithEvents(Location sourceLocation, IEnumerable<IndianaEvent> indianaEvents)
        {
            var events = indianaEvents.ToList();
            if (events.Count == 0)
                return new TemplateLocationModifiedDto
                {
                    Id = sourceLocation.Id.ToString(),
                    LocationId = sourceLocation.Id,
                    NoControllerEvents = true,
                    ReconciliationWarnings = new() { "No controller events were found for the selected date." }
                };

            // Phase and overlap identifiers are separate namespaces. A matching number
            // in the other namespace must never validate a configured assignment.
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
            var detectors = sourceLocation.Approaches.SelectMany(a => a.Detectors).ToList();
            var detectorActivationCounts = detectorChannelsInUse.Count == 0
                ? new Dictionary<int, int>()
                : detectors.Select(d => d.DetectorChannel).Distinct().ToDictionary(channel => channel,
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

            HashSet<short> Evidence(bool overlap, bool pedestrian = false) => pedestrian
                ? (overlap ? pedestrianOverlapsInUse : pedestrianPhasesInUse)
                : (overlap ? overlapPhasesInUse : protectedOrPermissivePhasesInUse);

            bool Observed(int? number, bool overlap, bool pedestrian = false) =>
                number > 0 && Evidence(overlap, pedestrian).Contains((short)number.Value);

            // Removing or converting an approach affects every configured assignment.
            bool CanEvaluate(Approach a) =>
                (a.ProtectedPhaseNumber <= 0 || Evidence(a.IsProtectedPhaseOverlap).Count > 0) &&
                (a.PermissivePhaseNumber is null or <= 0 || Evidence(a.IsPermissivePhaseOverlap).Count > 0) &&
                (sourceLocation.PedsAre1to1 || a.PedestrianPhaseNumber is null or <= 0 ||
                    Evidence(a.IsPedestrianPhaseOverlap, true).Count > 0) &&
                (!a.Detectors.Any() || detectorChannelsInUse.Count > 0);

            var missingAssignments = new List<MissingPhaseAssignmentDto>();
            MissingPhaseAssignmentDto? CheckAssignment(Approach approach, string role, int? number, bool overlap, bool pedestrian = false)
            {
                if (number is null or <= 0 || Observed(number, overlap, pedestrian))
                    return null;

                if (Evidence(overlap, pedestrian).Count == 0)
                {
                    if (overlap)
                    {
                        var name = string.IsNullOrWhiteSpace(approach.Description) ? $"Approach {approach.Id}" : approach.Description;
                        var hint = Observed(number, false, pedestrian)
                            ? $" Phase {number} was observed. Check the overlap setting before adding another approach."
                            : "";
                        warnings.Add($"{name} has configured {role} overlap {number}, but no {(pedestrian ? "pedestrian" : "vehicle")} overlap events were recorded.{hint}");
                    }
                    return null;
                }

                var missing = new MissingPhaseAssignmentDto
                {
                    ApproachId = approach.Id, Role = role, PhaseNumber = number.Value, IsOverlap = overlap
                };
                missingAssignments.Add(missing);
                return missing;
            }

            var throughApproaches = sourceLocation.Approaches.Where(approach =>
                !approach.IsProtectedPhaseOverlap && approach.ProtectedPhaseNumber > 0 &&
                approach.HasThroughDetectors() && Observed(approach.ProtectedPhaseNumber, false))
                .DistinctBy(a => (a.DirectionTypeId, a.ProtectedPhaseNumber)).ToArray();
            var throughOptions = throughApproaches.Select(a =>
                new PermissivePhaseOptionDto(a.Id, a.ProtectedPhaseNumber, a.Description)).ToArray();
            int? UniqueThroughId(DirectionTypes direction)
            {
                if (direction == DirectionTypes.NA) return null;
                var matches = throughApproaches.Where(a => a.DirectionTypeId == direction).ToArray();
                return matches.Length == 1 ? matches[0].Id : null;
            }

            var permissiveReviews = new List<PermissiveReviewDto>();
            foreach (var approach in sourceLocation.Approaches)
            {
                var missingProtected = CheckAssignment(approach, "protected", approach.ProtectedPhaseNumber, approach.IsProtectedPhaseOverlap);
                CheckAssignment(approach, "permissive", approach.PermissivePhaseNumber, approach.IsPermissivePhaseOverlap);
                if (!sourceLocation.PedsAre1to1)
                    CheckAssignment(approach, "pedestrian", approach.PedestrianPhaseNumber, approach.IsPedestrianPhaseOverlap, pedestrian: true);

                if (approach.ProtectedPhaseNumber <= 0 || approach.IsProtectedPhaseOverlap ||
                    throughApproaches.Length == 0 || approach.HasThroughDetectors() || !CanEvaluate(approach))
                    continue;

                // FYA identifiers are controller-specific. Offer a manual review without
                // treating a matching identifier as proof of a particular turn's operation.
                if (missingProtected == null && (fyaIdentifiers.Count == 0 || approach.PermissivePhaseNumber > 0))
                    continue;
                if (!approach.Detectors.Any(d => d.DateDisabled == null && d.MovementType == MovementTypes.L &&
                    detectorActivationCounts.GetValueOrDefault(d.DetectorChannel) > 0))
                    continue;

                var direction = approach.DirectionTypeId;
                var conversion = new PermissiveConversionDto(throughOptions, UniqueThroughId(direction),
                    fyaIdentifiers.Count > 0, UniqueThroughId(direction.GetOpposingDirection()));
                if (missingProtected == null)
                    permissiveReviews.Add(new(approach.Id, approach.ProtectedPhaseNumber, conversion));
                else
                    missingProtected.PermissiveConversion = conversion;
            }

            bool ApproachObserved(Approach approach) =>
                Observed(approach.ProtectedPhaseNumber, approach.IsProtectedPhaseOverlap) ||
                Observed(approach.PermissivePhaseNumber, approach.IsPermissivePhaseOverlap) ||
                Observed(PedestrianPhase(approach), approach.IsPedestrianPhaseOverlap, pedestrian: true) ||
                // Preserve approaches supported by detector activity even when no phase
                // transition occurred in the observation window.
                approach.Detectors.Any(d => detectorChannelsInUse.Contains((short)d.DetectorChannel));
            var removedApproaches = sourceLocation.Approaches
                .Where(a => a.ProtectedPhaseNumber > 0 || a.PermissivePhaseNumber > 0 ||
                    PedestrianPhase(a) > 0 || a.Detectors.Any())
                .Where(a => CanEvaluate(a) && !ApproachObserved(a)).ToList();
            var removedDetectors = sourceLocation.Approaches.Except(removedApproaches)
                .SelectMany(a => a.Detectors)
                .Where(d => detectorActivationCounts.TryGetValue(d.DetectorChannel, out var count) && count == 0)
                .Select(d => d.DetectorChannel.ToString()).ToList();
            var unattachedDetectorChannels = detectorChannelsInUse
                .Except(detectors.Select(d => (short)d.DetectorChannel)).ToList();

            var usedProtectedOrPermissivePhases = sourceLocation.Approaches.SelectMany(a => new int?[]
                {
                    a.IsProtectedPhaseOverlap ? null : a.ProtectedPhaseNumber,
                    a.IsPermissivePhaseOverlap ? null : a.PermissivePhaseNumber
                }).Where(p => p.HasValue).Select(p => (short)p.Value).ToHashSet();
            var unattachedProtectedOrPermissivePhases = protectedOrPermissivePhasesInUse.Except(usedProtectedOrPermissivePhases).OrderBy(p => p).ToList();

            // Each field has its own overlap flag; one flagged field must not consume
            // the regular phase number from another field on the same approach.
            var usedOverlapPhases = sourceLocation.Approaches.SelectMany(a => new int?[]
                {
                    a.IsProtectedPhaseOverlap ? a.ProtectedPhaseNumber : null,
                    a.IsPermissivePhaseOverlap ? a.PermissivePhaseNumber : null
                }).Where(p => p.HasValue).Select(p => (short)p.Value).ToHashSet();
            var unattachedOverlapPhases = overlapPhasesInUse.Except(usedOverlapPhases).OrderBy(p => p).ToList();
            var unattachedPedestrianOverlaps = new List<short>();
            var unattachedPedestrianPhases = new List<short>();
            if (!sourceLocation.PedsAre1to1)
            {
                var usedPedestrianPhases = sourceLocation.Approaches.Where(a => !a.IsPedestrianPhaseOverlap)
                    .Select(PedestrianPhase).Where(p => p > 0).Select(p => (short)p.Value);
                unattachedPedestrianPhases = pedestrianPhasesInUse.Except(usedPedestrianPhases).OrderBy(p => p).ToList();
                foreach (var phase in unattachedPedestrianPhases)
                    warnings.Add($"Pedestrian phase {phase} was observed without a configured pedestrian phase assignment. Review the crosswalk mapping and one-to-one pedestrian setting manually; do not add it as a vehicle phase.");
                var usedPedestrianOverlaps = sourceLocation.Approaches.Where(a => a.IsPedestrianPhaseOverlap)
                    .Select(PedestrianPhase).Where(p => p > 0).Select(p => (short)p.Value);
                unattachedPedestrianOverlaps = pedestrianOverlapsInUse.Except(usedPedestrianOverlaps).OrderBy(p => p).ToList();
                foreach (var overlap in unattachedPedestrianOverlaps)
                    warnings.Add($"Pedestrian overlap {overlap} was observed without a configured pedestrian overlap assignment. Review the crosswalk mapping manually; do not add it as a vehicle phase.");
            }

            static ComparisonStatus Status(HashSet<short> evidence, bool differences) =>
                evidence.Count == 0 ? ComparisonStatus.NoData :
                differences ? ComparisonStatus.Discrepancies : ComparisonStatus.Matched;

            ComparisonStatus PhaseStatus(List<short> unused, bool overlap, bool pedestrian = false) =>
                Status(Evidence(overlap, pedestrian), unused.Count > 0 || missingAssignments.Any(a =>
                    a.IsOverlap == overlap && (a.Role == "pedestrian") == pedestrian));

            return new TemplateLocationModifiedDto
            {
                Id = sourceLocation.Id.ToString(),
                LocationId = sourceLocation.Id,
                CategoryStatus = new ReconciliationStatus(
                    PhaseStatus(unattachedProtectedOrPermissivePhases, false),
                    PhaseStatus(unattachedOverlapPhases, true),
                    sourceLocation.PedsAre1to1 ? null : PhaseStatus(unattachedPedestrianPhases, false, true),
                    sourceLocation.PedsAre1to1 ? null : PhaseStatus(unattachedPedestrianOverlaps, true, true),
                    Status(detectorChannelsInUse, unattachedDetectorChannels.Count > 0 || detectorActivationCounts.ContainsValue(0))),
                ReconciliationWarnings = warnings,
                MissingPhaseAssignments = missingAssignments,
                PermissiveReviews = permissiveReviews.Count > 0 ? permissiveReviews : null,
                LoggedButUnusedProtectedOrPermissivePhases = unattachedProtectedOrPermissivePhases,
                LoggedButUnusedOverlapPhases = unattachedOverlapPhases,
                LoggedButUnusedPedestrianPhases = unattachedPedestrianPhases,
                LoggedButUnusedPedestrianOverlaps = unattachedPedestrianOverlaps.Count > 0 ? unattachedPedestrianOverlaps : null,
                LoggedButUnusedDetectorChannels = unattachedDetectorChannels,
                RemovedDetectors = removedDetectors,
                DetectorActivationCounts = detectorActivationCounts,
                RemovedApproachIds = removedApproaches.Select(i => i.Id).ToList(),
            };
        }
    }
}
