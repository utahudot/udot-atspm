#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.Bins/BinCombination.cs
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
    /// <summary>
    /// How the values of several bins become one. Counts and times are added. Values that can't be
    /// added take the highest (a maximum delay), the lowest (a minimum delay), or an average weighted
    /// by each bin's <see cref="Bin.Weight"/> (a speed, weighted by its vehicle count).
    /// </summary>
    public enum BinCombination
    {
        /// <summary>Added.</summary>
        Sum,
        /// <summary>The highest value among bins with data.</summary>
        Max,
        /// <summary>The lowest value among bins with data.</summary>
        Min,
        /// <summary>The average of bins with data, weighted by each bin's Weight.</summary>
        WeightedAverage
    }

    /// <summary>
    /// Combines bins as their <see cref="BinCombination"/> allows.
    /// </summary>
    public static class BinCombiner
    {
        /// <summary>
        /// Combines bins, such as the approaches of a location or the time bins of a chart point.
        /// Only bins with data (a Weight above zero) count for the highest, lowest or weighted average.
        /// </summary>
        public static double Combine(IEnumerable<Bin> bins, BinCombination combination)
        {
            switch (combination)
            {
                case BinCombination.Max:
                    return WithData(bins).Select(b => b.Sum).DefaultIfEmpty(0).Max();
                case BinCombination.Min:
                    return WithData(bins).Select(b => b.Sum).DefaultIfEmpty(0).Min();
                case BinCombination.WeightedAverage:
                    var withData = WithData(bins).ToList();
                    var weight = withData.Sum(b => b.Weight);
                    return weight > 0 ? withData.Sum(b => b.Sum * b.Weight) / weight : 0;
                default:
                    return bins.Sum(b => b.Sum);
            }
        }

        /// <summary>
        /// The average bin. Added values average over every bin, so a bin with no data counts as zero.
        /// Other values average over the bins with data, weighted for a weighted average.
        /// </summary>
        public static double Average(IEnumerable<Bin> bins, BinCombination combination)
        {
            switch (combination)
            {
                case BinCombination.Sum:
                    return bins.Select(b => b.Sum).DefaultIfEmpty(0).Average();
                case BinCombination.WeightedAverage:
                    return Combine(bins, combination);
                default:
                    return WithData(bins).Select(b => b.Sum).DefaultIfEmpty(0).Average();
            }
        }

        /// <summary>
        /// The combined value of every bin in every container.
        /// </summary>
        public static double Total(IEnumerable<BinsContainer> binsContainers) =>
            Combine(binsContainers.SelectMany(c => c.Bins), CombinationOf(binsContainers));

        /// <summary>
        /// The average bin across every container.
        /// </summary>
        public static double Average(IEnumerable<BinsContainer> binsContainers) =>
            Average(binsContainers.SelectMany(c => c.Bins), CombinationOf(binsContainers));

        /// <summary>
        /// Fills each bin of the target from the bin in the same place in each source, as when a
        /// location's bins come from its approaches or a route's from its locations. Bin.Average holds
        /// the value per source for added values, and the combined value otherwise.
        /// </summary>
        public static void Merge(List<BinsContainer> target, IReadOnlyCollection<List<BinsContainer>> sources,
            BinCombination combination)
        {
            for (var i = 0; i < target.Count; i++)
            {
                target[i].Combination = combination;
                for (var binIndex = 0; binIndex < target[i].Bins.Count; binIndex++)
                {
                    var parts = sources
                        .Where(source => source.Count > i)
                        .Select(source => source[i].Bins[binIndex])
                        .ToList();
                    var bin = target[i].Bins[binIndex];
                    bin.Sum = Combine(parts, combination);
                    bin.Weight = parts.Sum(b => b.Weight);
                    bin.Average = combination != BinCombination.Sum ? bin.Sum
                        : sources.Count > 0 ? bin.Sum / sources.Count : 0;
                }
            }
        }

        private static IEnumerable<Bin> WithData(IEnumerable<Bin> bins) => bins.Where(b => b.Weight > 0);

        private static BinCombination CombinationOf(IEnumerable<BinsContainer> binsContainers) =>
            binsContainers.FirstOrDefault()?.Combination ?? BinCombination.Sum;
    }
}
