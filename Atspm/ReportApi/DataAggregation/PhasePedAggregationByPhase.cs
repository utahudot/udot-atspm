#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/PhasePedAggregationByPhase.cs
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
    public enum PedDataTypes
    {
        PedRequests,
        MaxPedDelay,
        MinPedDelay,
        PedDelaySum,
        PedCycles
    }
    //public const string PED_REQUESTS = "PedRequests";
    //public const string MAX_PED_DELAY = "MaxPedDelay";
    //public const string MIN_PED_DELAY = "MinPedDelay";
    //public const string PED_DELAY_SUM = "PedDelaySum";
    //public const string PED_CYCLES = "PedCycles";
    public class PhasePedAggregationByPhase : AggregationByPhase
    {

        private readonly IPhasePedAggregationRepository phasePedAggregationRepository;

        public PhasePedAggregationByPhase(
            Location signal,
            int phaseNumber,
            PhasePedAggregationOptions phasePedAggregationOptions,
            int dataType,
            IPhasePedAggregationRepository phasePedAggregationRepository,
            AggregationOptions options
            )
            : base(signal, phaseNumber, phasePedAggregationOptions, dataType, options)
        {
            this.phasePedAggregationRepository = phasePedAggregationRepository;
            LoadBins(signal, phaseNumber, phasePedAggregationOptions, dataType, options);
        }

        protected override void LoadBins(Location signal, int phaseNumber, PhaseAggregationMetricOptions phaseAggregationMetricOptions,
            int dataType, AggregationOptions options)
        {
            var dataTypeEnum = (PedDataTypes)dataType;
            var pedAggs = phasePedAggregationRepository.GetAggregationsBetweenDates(signal.LocationIdentifier, options.Start, options.End)
                .Where(a => a.PhaseNumber == phaseNumber)
                // Approaches that share a phase each store the same record for it, so it counts once.
                // A pedestrian overlap with the same number stores different values, so only exact repeats go.
                .DistinctBy(a => (a.Start, a.PedCycles, a.PedDelay, a.MinPedDelay, a.MaxPedDelay, a.PedRequests))
                .ToList();
            var combination = PhasePedAggregationOptions.CombinationFor(dataType);
            BinsContainers = BinsContainers.Select(binsContainer => new BinsContainer(binsContainer.Start, binsContainer.End)
            {
                Combination = combination,
                Bins = binsContainer.Bins.Select(bin =>
                {
                    var records = pedAggs.Where(s => s.Start >= bin.Start && s.Start < bin.End).ToList();
                    // Delays can't be added: the highest and lowest come from the records with a delay,
                    // and the weight is how many records had one.
                    var delays = dataTypeEnum switch
                    {
                        PedDataTypes.MaxPedDelay => records.Select(s => s.MaxPedDelay).Where(delay => delay > 0).ToList(),
                        PedDataTypes.MinPedDelay => records.Select(s => s.MinPedDelay).Where(delay => delay > 0).ToList(),
                        _ => new List<double>()
                    };
                    var value = dataTypeEnum switch
                    {
                        PedDataTypes.PedCycles => records.Sum(s => s.PedCycles),
                        PedDataTypes.PedDelaySum => records.Sum(s => s.PedDelay),
                        PedDataTypes.MinPedDelay => delays.DefaultIfEmpty(0).Min(),
                        PedDataTypes.MaxPedDelay => delays.DefaultIfEmpty(0).Max(),
                        PedDataTypes.PedRequests => records.Sum(s => s.PedRequests),
                        _ => throw new Exception("Unknown Aggregate Data Type for Pedestrian Delay")
                    };
                    return new Bin { Start = bin.Start, End = bin.End, Sum = value, Average = value, Weight = delays.Count };
                }).ToList()
            }).ToList();
        }

    }
}