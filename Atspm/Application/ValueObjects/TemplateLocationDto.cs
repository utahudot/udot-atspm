#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.ValueObjects/TemplateLocationDto.cs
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

using System.Text.Json.Serialization;

namespace Utah.Udot.Atspm.ValueObjects
{
    /// <summary>
    /// Location that data is being logged and monitored
    /// </summary>
    public class TemplateLocationDto
    {
        /// <summary>
        /// Identifier
        /// </summary>
        public string LocationIdentifier { get; set; }

        /// <summary>
        /// Latitude of location
        /// </summary>
        public double Latitude { get; set; }

        /// <summary>
        /// Longitude of location
        /// </summary>
        public double Longitude { get; set; }

        /// <summary>
        /// Primary name of location
        /// </summary>
        public string PrimaryName { get; set; }

        /// <summary>
        /// Secondary name of location
        /// </summary>
        public string SecondaryName { get; set; }

        /// <summary>
        /// Note
        /// </summary>
        public string? Note { get; set; }

        /// <inheritdoc/>
        public ICollection<Device> Devices { get; set; } = new HashSet<Device>();
    }


    /// <summary>A configured assignment with no matching evidence in the observation window.
    /// Absence is a review suggestion, not proof that the movement does not exist.</summary>
    public class MissingPhaseAssignmentDto
    {
        public int ApproachId { get; set; }
        /// <summary>protected, permissive, or pedestrian; identifies the field to clear.</summary>
        public string Role { get; set; }
        public int PhaseNumber { get; set; }
        public bool IsOverlap { get; set; }
        public PermissiveConversionDto? PermissiveConversion { get; set; }
    }

    public record PermissivePhaseOptionDto(int ApproachId, int PhaseNumber, string Description);

    public record PermissiveConversionDto(
        IReadOnlyList<PermissivePhaseOptionDto> Options, int? DefaultApproachId,
        bool FyaDetected, int? OpposingApproachId);

    public record PermissiveReviewDto(int ApproachId, int PhaseNumber, PermissiveConversionDto PermissiveConversion);

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum ComparisonStatus { NoData, Matched, Discrepancies }

    public sealed record ReconciliationStatus(
        ComparisonStatus VehiclePhases, ComparisonStatus VehicleOverlaps,
        ComparisonStatus? PedestrianPhases, ComparisonStatus? PedestrianOverlaps,
        ComparisonStatus DetectorChannels);

    public class TemplateLocationModifiedDto
    {
        public string Id { get; set; }

        /// <summary>
        /// Location
        /// </summary>
        public int LocationId { get; set; }

        /// <summary>True when there were no controller events to compare.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool NoControllerEvents { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ReconciliationStatus? CategoryStatus { get; set; }

        /// <summary>Observed left turns to review when the controller reports FYA activity.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<PermissiveReviewDto>? PermissiveReviews { get; set; }

        ///// <summary>
        ///// Location
        ///// </summary>
        //[JsonProperty]
        //public LocationDto Location { get; set; }

        /// <summary>
        /// This is Protected or Permissive Phases that occurred in the logs but were not found in your current location.
        /// </summary>
        public List<short> LoggedButUnusedProtectedOrPermissivePhases { get; set; } = new List<short>();

        /// <summary>
        /// This is Overlap Phases that occurred in the logs but were not found in your current location.
        /// </summary>
        public List<short> LoggedButUnusedOverlapPhases { get; set; } = new List<short>();

        /// <summary>
        /// This is Pedestrian Phases that occurred in the logs but were not found in your current location.
        /// </summary>
        public List<short> LoggedButUnusedPedestrianPhases { get; set; } = new List<short>();

        /// <summary>Pedestrian overlaps that occurred in the logs but were not found in your current location.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<short>? LoggedButUnusedPedestrianOverlaps { get; set; }

        /// <summary>
        /// This is Detector Channels that occurred in the logs but were not found in your current location.
        /// </summary>
        public List<short> LoggedButUnusedDetectorChannels { get; set; } = new List<short>();

        /// <summary>
        /// This is Detector Channels that occurred your current location but were not in the logs.
        /// </summary>
        public List<string> RemovedDetectors { get; set; } = new List<string>();

        /// <summary>Recorded detector activations by configured channel, including zero counts.</summary>
        public Dictionary<int, int> DetectorActivationCounts { get; set; } = new();

        /// <summary>Individual configured fields without matching events. Removal must not delete their approach or detectors.</summary>
        public List<MissingPhaseAssignmentDto> MissingPhaseAssignments { get; set; } = new List<MissingPhaseAssignmentDto>();

        /// <summary>Observed evidence that requires manual verification rather than an inferred configuration change.</summary>
        public List<string> ReconciliationWarnings { get; set; } = new List<string>();

        /// <summary>Approaches with no matching observed phase or overlap evidence.</summary>
        public List<int> RemovedApproachIds { get; set; } = new List<int>();
    }
}
