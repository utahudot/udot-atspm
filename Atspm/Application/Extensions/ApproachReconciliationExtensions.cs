#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Extensions/ApproachReconciliationExtensions.cs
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

namespace Utah.Udot.Atspm.Extensions
{
    public static class ApproachReconciliationExtensions
    {
        public static bool HasThroughDetectors(this Approach approach) =>
            approach.Detectors.Any(d => d.DateDisabled == null &&
                d.MovementType is MovementTypes.T or MovementTypes.TR or MovementTypes.TL or MovementTypes.LTR);

        public static DirectionTypes GetOpposingDirection(this DirectionTypes direction) =>
            direction switch
            {
                DirectionTypes.NB => DirectionTypes.SB,
                DirectionTypes.SB => DirectionTypes.NB,
                DirectionTypes.EB => DirectionTypes.WB,
                DirectionTypes.WB => DirectionTypes.EB,
                DirectionTypes.NE => DirectionTypes.SW,
                DirectionTypes.NW => DirectionTypes.SE,
                DirectionTypes.SE => DirectionTypes.NW,
                DirectionTypes.SW => DirectionTypes.NE,
                _ => DirectionTypes.NA
            };
    }
}
