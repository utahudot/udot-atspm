#region license
// Copyright 2026 Utah Departement of Transportation
// for ApplicationTests - Utah.Udot.Atspm.ApplicationTests.Business.Bins/BinCombinerTests.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using Utah.Udot.Atspm.Business.Bins;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.Bins
{
    public class BinCombinerTests
    {
        private static Bin BinOf(double value, double weight) => new() { Sum = value, Weight = weight };

        // Four approaches: three with speeds and vehicle counts, one with no data.
        private static readonly List<Bin> Speeds = new()
        {
            BinOf(44, 100),
            BinOf(46, 300),
            BinOf(45, 100),
            BinOf(0, 0)
        };

        [Fact]
        public void Combine_Sum_AddsEveryBin()
        {
            Assert.Equal(135, BinCombiner.Combine(Speeds, BinCombination.Sum));
        }

        [Fact]
        public void Combine_WeightedAverage_WeighsByCountAndSkipsBinsWithoutData()
        {
            // (44 * 100 + 46 * 300 + 45 * 100) / 500
            Assert.Equal(45.4, BinCombiner.Combine(Speeds, BinCombination.WeightedAverage), 6);
        }

        [Fact]
        public void Combine_MaxAndMin_SkipBinsWithoutData()
        {
            Assert.Equal(46, BinCombiner.Combine(Speeds, BinCombination.Max));
            Assert.Equal(44, BinCombiner.Combine(Speeds, BinCombination.Min));
        }

        [Theory]
        [InlineData(BinCombination.Sum)]
        [InlineData(BinCombination.Max)]
        [InlineData(BinCombination.Min)]
        [InlineData(BinCombination.WeightedAverage)]
        public void CombineAndAverage_NoBins_GiveZero(BinCombination combination)
        {
            Assert.Equal(0, BinCombiner.Combine(new List<Bin>(), combination));
            Assert.Equal(0, BinCombiner.Average(new List<Bin>(), combination));
        }

        [Fact]
        public void Average_Sum_CountsBinsWithoutDataAsZero()
        {
            Assert.Equal(33.75, BinCombiner.Average(Speeds, BinCombination.Sum));
        }

        [Fact]
        public void Average_Max_AveragesOnlyBinsWithData()
        {
            Assert.Equal(45, BinCombiner.Average(Speeds, BinCombination.Max));
        }

        [Fact]
        public void TotalAndAverage_CountEveryContainer()
        {
            var containers = new List<BinsContainer>
            {
                new(new DateTime(2026, 10, 1), new DateTime(2026, 11, 1)) { Bins = { BinOf(10, 0), BinOf(20, 0) } },
                new(new DateTime(2026, 11, 1), new DateTime(2026, 12, 1)) { Bins = { BinOf(30, 0) } }
            };

            Assert.Equal(60, BinCombiner.Total(containers));
            Assert.Equal(20, BinCombiner.Average(containers));
        }

        [Fact]
        public void Merge_Sum_AddsSourcesAndAveragesPerSource()
        {
            var target = Containers(0);
            BinCombiner.Merge(target, new List<List<BinsContainer>> { Containers(10), Containers(30) }, BinCombination.Sum);

            var bin = target.Single().Bins.Single();
            Assert.Equal(40, bin.Sum);
            Assert.Equal(20, bin.Average);
        }

        [Fact]
        public void Merge_WeightedAverage_CombinesAndMarksTheContainer()
        {
            var target = Containers(0);
            BinCombiner.Merge(target, new List<List<BinsContainer>> { Containers(40, 100), Containers(50, 300), Containers(0, 0) },
                BinCombination.WeightedAverage);

            var container = target.Single();
            Assert.Equal(BinCombination.WeightedAverage, container.Combination);
            Assert.Equal(47.5, container.Bins.Single().Sum);
            Assert.Equal(47.5, container.Bins.Single().Average);
            Assert.Equal(400, container.Bins.Single().Weight);
            Assert.Equal(47.5, container.SumValue);
        }

        [Fact]
        public void Merge_SkipsSourcesWithoutContainers()
        {
            var target = Containers(0);
            BinCombiner.Merge(target, new List<List<BinsContainer>> { Containers(10), new() }, BinCombination.Sum);

            Assert.Equal(10, target.Single().Bins.Single().Sum);
        }

        private static List<BinsContainer> Containers(double value, double weight = 0) => new()
        {
            new(new DateTime(2026, 10, 1), new DateTime(2026, 10, 2))
            {
                Bins = { new Bin { Start = new DateTime(2026, 10, 1), End = new DateTime(2026, 10, 2), Sum = value, Weight = weight } }
            }
        };
    }
}
