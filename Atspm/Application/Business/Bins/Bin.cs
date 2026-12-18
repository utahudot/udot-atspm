#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.Bins/Bin.cs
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

namespace Utah.Udot.Atspm.Business.Bins
{
    public class Bin
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public double Sum { get; set; } = 0;
        public double Average { get; set; } = 0;

        /// <summary>
        /// How much data stands behind Sum, such as a vehicle count or a number of records. Zero means
        /// no data, which a highest, lowest or weighted average leaves out (see <see cref="BinCombination"/>).
        /// </summary>
        public double Weight { get; set; } = 0;
    }
}