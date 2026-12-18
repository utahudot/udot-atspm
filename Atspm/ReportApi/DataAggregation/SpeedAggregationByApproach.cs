#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/SpeedAggregationByApproach.cs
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

namespace Utah.Udot.Atspm.ReportApi.DataAggregation
{
    public class SpeedAggregationByApproach : AggregationByApproach
    {
        private readonly IApproachSpeedAggregationRepository approachSpeedAggregationRepository;

        public SpeedAggregationByApproach(
            Approach approach,
            ApproachSpeedAggregationOptions approachSpeedAggregationOptions,
            DateTime startDate,
            DateTime endDate,
            bool getProtectedPhase,
            int dataType,
            IApproachSpeedAggregationRepository approachSpeedAggregationRepository,
            AggregationOptions options
            ) : base(approach, approachSpeedAggregationOptions, startDate, endDate,
            getProtectedPhase, dataType, options)
        {
            this.approachSpeedAggregationRepository = approachSpeedAggregationRepository;
            LoadBins(approach, approachSpeedAggregationOptions, getProtectedPhase, dataType, options);
        }

        protected override void LoadBins(
            Approach approach,
            ApproachAggregationMetricOptions approachAggregationMetricOptions,
            bool getProtectedPhase,
            int dataType,
            AggregationOptions options)
        {
            var dataTypeEnum = (SpeedAggregationDataTypes)dataType;
            var speedAggregations =
                approachSpeedAggregationRepository
                .GetAggregationsBetweenDates(approach.Location.LocationIdentifier, options.Start, options.End)
                .Where(a => a.ApproachId == approach.Id)
                .ToList();
            var combination = ApproachSpeedAggregationOptions.CombinationFor(dataType);
            BinsContainers = BinsContainers.Select(binsContainer => new BinsContainer(binsContainer.Start, binsContainer.End)
            {
                Combination = combination,
                Bins = binsContainer.Bins.Select(bin =>
                {
                    var records = speedAggregations.Where(s => s.Start >= bin.Start && s.Start < bin.End).ToList();
                    // Speeds can't be added, so each is averaged over its records, weighted by vehicle count.
                    double volume = records.Sum(s => s.SpeedVolume);
                    var value = dataTypeEnum switch
                    {
                        SpeedAggregationDataTypes.AverageSpeed => volume > 0 ? records.Sum(s => (double)s.SummedSpeed) / volume : 0,
                        SpeedAggregationDataTypes.SpeedVolume => volume,
                        SpeedAggregationDataTypes.Percentile85Speed => volume > 0 ? records.Sum(s => (double)s.Speed85th * s.SpeedVolume) / volume : 0,
                        SpeedAggregationDataTypes.Percentile15Speed => volume > 0 ? records.Sum(s => (double)s.Speed15th * s.SpeedVolume) / volume : 0,
                        _ => throw new Exception("Unknown Aggregate Data Type for Approach Speed")
                    };
                    return new Bin { Start = bin.Start, End = bin.End, Sum = value, Average = value, Weight = volume };
                }).ToList()
            }).ToList();
        }

    }
}