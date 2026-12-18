#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/ApproachSpeedAggregationOptions.cs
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

namespace Utah.Udot.Atspm.ReportApi.DataAggregation
{
    public enum SpeedAggregationDataTypes
    {
        AverageSpeed,
        SpeedVolume,
        Percentile85Speed,
        Percentile15Speed,
    }

    //AggregatedDataTypes = new List<AggregatedDataType>
    //        {
    //            new AggregatedDataType { Id = 0, DataName = "AverageSpeed" },
    //            new AggregatedDataType { Id = 1, DataName = "SpeedVolume" },
    //            new AggregatedDataType { Id = 2, DataName = "Speed85Th" },
    //            new AggregatedDataType { Id = 3, DataName = "Speed15Th" }
    //        };

    public class ApproachSpeedAggregationOptions : ApproachAggregationMetricOptions
    {
        private readonly IApproachSpeedAggregationRepository approachSpeedAggregationRepository;

        public ApproachSpeedAggregationOptions(
            IApproachSpeedAggregationRepository approachSpeedAggregationRepository,
            ILocationRepository locationRepository,
            ILogger<ApproachSpeedAggregationOptions> logger) : base(locationRepository, logger)
        {
            this.approachSpeedAggregationRepository = approachSpeedAggregationRepository;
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


        // Speed records have no protected or permissive split.
        protected override bool SeparatesProtectedAndPermissive => false;

        // Speeds can't be added: they are averaged, weighted by vehicle count. Speed Volume is added.
        internal static BinCombination CombinationFor(int dataType) =>
            (SpeedAggregationDataTypes)dataType == SpeedAggregationDataTypes.SpeedVolume
                ? BinCombination.Sum
                : BinCombination.WeightedAverage;

        protected override double GetAverageByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, phaseNumber, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.Average;
        }

        protected override double GetSumByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, phaseNumber, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.Total;
        }

        protected override double GetAverageByDirection(Location signal, DirectionTypes direction, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, direction, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.Average;
        }

        protected override double GetSumByDirection(Location signal, DirectionTypes direction, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, direction, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.Total;
        }

        protected override List<BinsContainer> GetBinsContainersBySignal(Location signal, AggregationOptions options)
        {
            var speedAggregationBySignal = new SpeedAggregationBySignal(this, signal, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.BinsContainers;
        }

        protected override List<BinsContainer> GetBinsContainersByDirection(DirectionTypes directionType,
            Location signal, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, directionType, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.BinsContainers;
        }

        protected override List<BinsContainer> GetBinsContainersByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var speedAggregationBySignal =
                new SpeedAggregationBySignal(this, signal, phaseNumber, approachSpeedAggregationRepository, options);
            return speedAggregationBySignal.BinsContainers;
        }

        public override List<BinsContainer> GetBinsContainersByRoute(List<Location> signals, AggregationOptions options)
        {
            // One location at a time: the repository's database context can't run queries in parallel.
            var signalBinsContainers = signals
                .Select(signal => new SpeedAggregationBySignal(this, signal, approachSpeedAggregationRepository, options).BinsContainers)
                .ToList();
            var binsContainers = BinFactory.GetBins(options.TimeOptions);
            BinCombiner.Merge(binsContainers, signalBinsContainers, CombinationFor(options.DataType));
            return binsContainers;
        }


        protected override List<BinsContainer> GetBinsContainersByApproach(Approach approach, bool getprotectedPhase, AggregationOptions options)
        {
            var approachSpeedAggregationContainer = new SpeedAggregationByApproach(
                approach,
                this,
                options.Start,
                options.End,
                getprotectedPhase,
                options.DataType,
                approachSpeedAggregationRepository,
                options
                );
            return approachSpeedAggregationContainer.BinsContainers;
        }
    }
}