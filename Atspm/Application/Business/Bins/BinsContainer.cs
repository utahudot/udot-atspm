#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.Bins/BinsContainer.cs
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
    public class BinsContainer
    {
        public BinsContainer(DateTime start, DateTime end)
        {
            Start = start;
            End = end;
        }

        public List<Bin> Bins { get; set; } = new List<Bin>();

        /// <summary>
        /// How the bins' values combine: added, unless they are values that can't be added.
        /// </summary>
        public BinCombination Combination { get; set; } = BinCombination.Sum;

        public double SumValue
        {
            get { return BinCombiner.Combine(Bins, Combination); }
        }

        public double AverageValue
        {
            // No bins, as when no chosen day falls in the range, averages to zero instead of throwing.
            get { return BinCombiner.Average(Bins, Combination); }
        }

        public DateTime Start { get; set; }
        public DateTime End { get; set; }
    }
}