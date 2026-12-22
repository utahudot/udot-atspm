#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/PhaseSplitMonitorAggregationByPhase.cs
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
    public class PhaseSplitMonitorAggregationByPhase : AggregationByPhase
    {
        private readonly IPhaseSplitMonitorAggregationRepository phaseSplitMonitorAggregationRepository;

        public PhaseSplitMonitorAggregationByPhase(
            Location signal,
            int phaseNumber,
            PhaseSplitMonitorAggregationOptions phaseSplitMonitorAggregation,
            int dataType,
            IPhaseSplitMonitorAggregationRepository phaseSplitMonitorAggregationRepository,
            AggregationOptions options
            )
            : base(signal, phaseNumber, phaseSplitMonitorAggregation, dataType, options)
        {
            this.phaseSplitMonitorAggregationRepository = phaseSplitMonitorAggregationRepository;
            LoadBins(signal, phaseNumber, phaseSplitMonitorAggregation, dataType, options);
        }


        protected override void LoadBins(
            Location signal,
            int phaseNumber,
            PhaseAggregationMetricOptions phaseAggregationMetricOptions,
            int dataType,
            AggregationOptions options
            )
        {
            var dataTypeEnum = (SplitMonitorDataTypes)dataType;
            var splitMonitors = phaseSplitMonitorAggregationRepository.GetAggregationsBetweenDates(signal.LocationIdentifier, options.Start, options.End)
                .Where(a => a.PhaseNumber == phaseNumber)
                // Approaches that share a phase each store the same record for it, so it counts once.
                .DistinctBy(a => a.Start)
                .ToList();
            var combination = PhaseSplitMonitorAggregationOptions.CombinationFor(dataType);
            BinsContainers = BinsContainers.Select(binsContainer => new BinsContainer(binsContainer.Start, binsContainer.End)
            {
                Combination = combination,
                Bins = binsContainer.Bins.Select(bin =>
                {
                    var records = splitMonitors.Where(s => s.Start >= bin.Start && s.Start < bin.End).ToList();
                    // Percentile splits can't be added, so they are averaged. A record with no cycles
                    // stores -1 and is left out. The records don't keep a cycle count to weight by.
                    var splits = records.Select(s => s.EightyFifthPercentileSplit).Where(split => split >= 0).ToList();
                    var value = dataTypeEnum switch
                    {
                        SplitMonitorDataTypes.EightyFifthPercentileSplit => splits.DefaultIfEmpty(0).Average(),
                        SplitMonitorDataTypes.SkippedCount => records.Sum(s => s.SkippedCount),
                        _ => throw new Exception("Unknown Aggregate Data Type for Split Monitor")
                    };
                    return new Bin { Start = bin.Start, End = bin.End, Sum = value, Average = value, Weight = splits.Count };
                }).ToList()
            }).ToList();
        }

    }
}