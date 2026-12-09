#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.TurningMovementCounts/Lane.cs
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
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Business.TurningMovementCounts
{
    public class Lane
    {
        public IReadOnlyList<string> LaneIdentifiers { get; set; } = [];
        /// <summary>Number of detector channels contributing to this lane assignment within the movement.</summary>
        public int DetectorCount { get; set; }
        public string MovementType { get; set; }
        public List<DataPointForInt> Volume { get; set; }
        public LaneTypes LaneType { get; set; }
    }
}
