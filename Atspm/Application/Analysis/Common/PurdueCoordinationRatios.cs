#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Analysis.Common/PurdueCoordinationRatios.cs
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

namespace Utah.Udot.Atspm.Analysis.Common
{
    internal static class PurdueCoordinationRatios
    {
        internal static double? CalculatePlatoonRatio(double arrivalsOnGreen, double totalVolume, double greenTime, double totalTime)
        {
            if (totalVolume <= 0 || greenTime <= 0 || totalTime <= 0)
                return null;

            var ratio = (arrivalsOnGreen / totalVolume) / (greenTime / totalTime);
            return double.IsFinite(ratio) ? Math.Round(ratio, 2) : null;
        }
    }
}
