#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/PhaseSplitMonitorAggregationOptions.cs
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
    public enum SplitMonitorDataTypes
    {
        EightyFifthPercentileSplit,
        SkippedCount
    }
    //            AggregatedDataTypes = new List<AggregatedDataType>
    //            {
    //                new AggregatedDataType { Id = 0, DataName = PhaseSplitMonitorAggregationByPhase.EIGHTY_FIFTH_PERCENTILE_SPLIT
    //},
    //                new AggregatedDataType { Id = 1, DataName = PhaseSplitMonitorAggregationByPhase.SKIPPED_COUNT }
    //            };

    public class PhaseSplitMonitorAggregationOptions : PhaseAggregationMetricOptions
    {
        protected readonly IPhaseSplitMonitorAggregationRepository phaseSplitMonitorAggregationRepository;

        public PhaseSplitMonitorAggregationOptions(
            IPhaseSplitMonitorAggregationRepository phaseSplitMonitorAggregationRepository,
            ILocationRepository locationRepository,
            ILogger<PhaseSplitMonitorAggregationOptions> logger) : base(locationRepository, logger)
        {
            this.phaseSplitMonitorAggregationRepository = phaseSplitMonitorAggregationRepository;
        }

        //public override string ChartTitle
        //{
        //    get
        //    {
        //        string chartTitle;
        //        chartTitle = "AggregationChart\n";
        //        chartTitle += TimePeriodOptions.Start.ToString();
        //        if (TimePeriodOptions.End > TimePeriodOptions.Start)
        //            chartTitle += " to " + TimePeriodOptions.End + "\n";
        //        if (TimePeriodOptions.DaysOfWeek != null)
        //            foreach (var dayOfWeek in TimePeriodOptions.DaysOfWeek)
        //                chartTitle += dayOfWeek + " ";
        //        if (TimePeriodOptions.TimeOfDayStartHour != null && TimePeriodOptions.TimeOfDayStartMinute != null &&
        //            TimePeriodOptions.TimeOfDayEndHour != null && TimePeriodOptions.TimeOfDayEndMinute != null)
        //            chartTitle += "Limited to: " +
        //                          new TimeSpan(0, TimePeriodOptions.TimeOfDayStartHour.Value,
        //                              TimePeriodOptions.TimeOfDayStartMinute.Value, 0) + " to " + new TimeSpan(0,
        //                              TimePeriodOptions.TimeOfDayEndHour.Value,
        //                              TimePeriodOptions.TimeOfDayEndMinute.Value, 0) + "\n";
        //        chartTitle += TimePeriodOptions.SelectedBinSize + " bins ";
        //        chartTitle += SelectedXAxisType + " Aggregation ";
        //        chartTitle += SelectedAggregationType.ToString();
        //        return chartTitle;
        //    }
        //}

        //public override string YAxisTitle => SelectedAggregationType + " of " + Regex.Replace(
        //                                         SelectedAggregatedDataType.DataName,
        //                                         @"(\B[A-Z]+?(?=[A-Z][^A-Z])|\B[A-Z]+?(?=[^A-Z]))", " $1") + " " +
        //                                     TimePeriodOptions.SelectedBinSize + " bins";


        protected override List<int> GetAvailablePhaseNumbers(Location signal, AggregationOptions options)
        {
            return phaseSplitMonitorAggregationRepository.GetAggregationsBetweenDates(signal.LocationIdentifier, options.Start, options.End).Select(a => a.PhaseNumber).Where(IsPhase).Distinct().ToList();
        }

        // Percentile splits can't be added: they are averaged over the records that have one.
        internal static BinCombination CombinationFor(int dataType) =>
            (SplitMonitorDataTypes)dataType == SplitMonitorDataTypes.EightyFifthPercentileSplit
                ? BinCombination.WeightedAverage
                : BinCombination.Sum;

        protected override double GetAverageByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var splitMonitorAggregationBySignal =
                new PhaseSplitMonitorAggregationBySignal(this, signal, phaseNumber, phaseSplitMonitorAggregationRepository, options);
            return splitMonitorAggregationBySignal.Average;
        }

        protected override double GetSumByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var splitMonitorAggregationBySignal =
                new PhaseSplitMonitorAggregationBySignal(this, signal, phaseNumber, phaseSplitMonitorAggregationRepository, options);
            return splitMonitorAggregationBySignal.Total;
        }

        protected override List<BinsContainer> GetBinsContainersBySignal(Location signal, AggregationOptions options)
        {
            var phaseTerminationAggregationBySignal = new PhaseSplitMonitorAggregationBySignal(this, signal, phaseSplitMonitorAggregationRepository, options);
            return phaseTerminationAggregationBySignal.BinsContainers;
        }


        protected override List<BinsContainer> GetBinsContainersByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var phaseTerminationAggregationBySignal =
                new PhaseSplitMonitorAggregationBySignal(this, signal, phaseNumber, phaseSplitMonitorAggregationRepository, options);
            return phaseTerminationAggregationBySignal.BinsContainers;
        }

        public override List<BinsContainer> GetBinsContainersByRoute(List<Location> signals, AggregationOptions options)
        {
            // One location at a time: the repository's database context can't run queries in parallel.
            var signalBinsContainers = signals
                .Select(signal => new PhaseSplitMonitorAggregationBySignal(this, signal, phaseSplitMonitorAggregationRepository, options).BinsContainers)
                .ToList();
            var binsContainers = BinFactory.GetBins(options.TimeOptions);
            BinCombiner.Merge(binsContainers, signalBinsContainers, CombinationFor(options.DataType));
            return binsContainers;
        }



    }
}