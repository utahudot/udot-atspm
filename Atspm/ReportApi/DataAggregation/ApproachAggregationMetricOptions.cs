#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/ApproachAggregationMetricOptions.cs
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

    public abstract class ApproachAggregationMetricOptions : SignalAggregationMetricOptions
    {

        protected ApproachAggregationMetricOptions(ILocationRepository locationRepository, ILogger logger) : base(locationRepository, logger)
        {
        }

        // Whether the data splits an approach's protected and permissive phases. Where it doesn't,
        // a permissive series would repeat the protected one.
        protected virtual bool SeparatesProtectedAndPermissive => true;

        // A permissive-only approach, such as a left turn without its own arrow, has protected phase 0.
        // It stores nothing for that phase, so it isn't charted or counted in an average.
        internal static bool HasProtectedPhase(Approach approach) =>
            approach.ProtectedPhaseNumber != 0 || approach.PermissivePhaseNumber == null;

        private bool ChartsProtected(Approach approach) => !SeparatesProtectedAndPermissive || HasProtectedPhase(approach);

        // The phase an approach goes by where its data isn't split.
        internal static int GetPrimaryPhase(Approach approach) =>
            HasProtectedPhase(approach) ? approach.ProtectedPhaseNumber : approach.PermissivePhaseNumber.Value;

        private List<int> GetPhasesToChart(Location signal) =>
            SeparatesProtectedAndPermissive
                ? signal.GetPhasesForSignal().Where(phaseNumber => phaseNumber != 0).ToList()
                : signal.Approaches.Select(GetPrimaryPhase).Distinct().ToList();

        private string GetSeriesName(Approach approach, bool getProtectedPhase) =>
            SeparatesProtectedAndPermissive
                ? GetPhaseSeriesName(approach, getProtectedPhase)
                : GetPhaseSeriesName(approach, GetPrimaryPhase(approach));

        protected override List<AggregationResult> GetChartByXAxisAggregation(AggregationOptions options)
        {
            var signals = GetSignalObjects(options);
            switch (options.SelectedXAxisType)
            {
                case XAxisType.Time:
                    return GetTimeCharts(options, signals);
                case XAxisType.TimeOfDay:
                    return GetTimeOfDayCharts(options, signals);
                case XAxisType.Approach:
                    return GetApproachCharts(options, signals);
                case XAxisType.Direction:
                    return GetDirectionCharts(options, signals);
                case XAxisType.Signal:
                    return GetSignalCharts(options, signals);
                default:
                    throw new Exception("Invalid X-Axis");
            }
        }


        protected List<AggregationResult> GetDirectionCharts(AggregationOptions options, List<Location> signals)
        {
            var charts = new List<AggregationResult>();
            AggregationResult chart = new AggregationResult();
            charts.Add(ForLocations(chart, signals));
            switch (options.SelectedSeries)
            {
                case SeriesType.Direction:
                    foreach (var signal in signals)
                    {
                        chart.Series.Add(GetDirectionXAxisDirectionSeries(signal, options));
                    }
                    break;
                default:
                    throw new Exception("Invalid X-Axis Series Combination");
            }
            return charts;
        }

        private void GetDirectionXAxisDirectionSeries(Location signal, AggregationResult chart, AggregationOptions options)
        {
            Series series = GetDirectionXAxisDirectionSeries(signal, options);
            chart.Series.Add(series);
        }

        public virtual Series GetDirectionXAxisDirectionSeries(Location signal, AggregationOptions options)
        {
            var series = CreateSeries(signal.LocationDescription());
            var directionsList = GetFilteredDirections(options);
            foreach (var direction in directionsList)
            {
                var dataPoint = new AggregationDataPoint { Identifier = direction.GetDisplayName() };
                if (options.SelectedAggregationType == AggregationCalculationType.Sum)
                    dataPoint.Value = GetSumByDirection(signal, direction, options);
                else
                    dataPoint.Value = GetAverageByDirection(signal, direction, options);
                series.DataPoints.Add(dataPoint);
            }

            return series;
        }

        protected List<AggregationResult> GetApproachCharts(AggregationOptions options, List<Location> signals)
        {
            var charts = new List<AggregationResult>();
            switch (options.SelectedSeries)
            {
                case SeriesType.PhaseNumber:
                    foreach (var signal in signals)
                    {
                        charts.Add(ForLocations(GetApproachXAxisChart(signal, options), signal));
                    }
                    break;
                default:
                    throw new Exception("Invalid X-Axis Series Combination");
            }
            return charts;
        }


        protected override List<AggregationResult> GetTimeCharts(AggregationOptions options, List<Location> signals)
        {
            var charts = new List<AggregationResult>();
            switch (options.SelectedSeries)
            {
                case SeriesType.PhaseNumber:
                    foreach (var signal in signals)
                    {
                        //chart = ChartFactory.CreateTimeXIntYChart(this, new List<Location> { signal });
                        charts.Add(ForLocations(GetTimeXAxisApproachSeriesChart(signal, options), signal));
                    }
                    break;
                case SeriesType.Direction:
                    foreach (var signal in signals)
                    {
                        //chart = ChartFactory.CreateTimeXIntYChart(this, new List<Location> { signal });
                        charts.Add(ForLocations(GetTimeXAxisDirectionSeriesChart(signal, options), signal));
                    }
                    ;
                    break;
                case SeriesType.Signal:
                    //chart = ChartFactory.CreateTimeXIntYChart(this, Signals);
                    charts.Add(ForLocations(GetTimeXAxisSignalSeriesChart(signals, options), signals));
                    break;
                case SeriesType.Route:
                    charts.Add(ForLocations(GetTimeXAxisRouteSeriesChart(signals, options), signals));
                    break;
                default:
                    throw new Exception("Invalid X-Axis Series Combination");
            }
            return charts;
        }


        protected override List<AggregationResult> GetSignalCharts(AggregationOptions options, List<Location> signals)
        {
            var charts = new List<AggregationResult>();
            AggregationResult chart = new AggregationResult();
            charts.Add(ForLocations(chart, signals));
            switch (options.SelectedSeries)
            {
                case SeriesType.PhaseNumber:
                    chart.Series.AddRange(GetSignalsXAxisPhaseNumberSeries(signals, options));
                    break;
                case SeriesType.Direction:
                    chart.Series.AddRange(GetSignalsXAxisDirectionSeries(signals, options));
                    break;
                case SeriesType.Signal:
                    chart.Series.Add(GetSignalsXAxisSignalSeries(signals, options));
                    break;
                default:
                    throw new Exception("Invalid X-Axis Series Combination");
            }
            return charts;
        }


        protected List<Series> GetSignalsXAxisDirectionSeries(List<Location> signals, AggregationOptions options)
        {
            var seriesList = new List<Series>();
            var availableDirections = new List<DirectionTypes>();
            foreach (var signal in signals)
                availableDirections.AddRange(signal.GetAvailableDirections());
            availableDirections = availableDirections.Distinct().ToList();
            foreach (var directionType in availableDirections)
            {
                var seriesName = directionType.GetDisplayName();
                var series = CreateSeries(seriesName);
                foreach (var signal in signals)
                {
                    var binsContainers = GetBinsContainersByDirection(directionType, signal, options);
                    var dataPoint = new AggregationDataPoint
                    {
                        Identifier = signal.LocationDescription(),
                        // The average is this location's average bin, whatever other locations show.
                        Value = options.SelectedAggregationType == AggregationCalculationType.Sum
                        ? BinCombiner.Total(binsContainers)
                        : BinCombiner.Average(binsContainers)
                    };
                    series.DataPoints.Add(dataPoint);
                }
                seriesList.Add(series);
            }
            return seriesList;
        }


        protected AggregationResult GetTimeXAxisDirectionSeriesChart(Location signal, AggregationOptions options)
        {
            //var charts = new List<AggregationResult>();
            var chart = new AggregationResult();
            //charts.Add(chart);
            foreach (var directionType in signal.GetAvailableDirections().Distinct().ToList())
            {
                GetDirectionSeries(chart, directionType, signal, options);
            }
            return chart;
        }

        private void GetDirectionSeries(AggregationResult chart, DirectionTypes directionType, Location signal, AggregationOptions options)
        {
            var series = CreateSeries(directionType.GetDisplayName());
            var binsContainers = GetBinsContainersByDirection(directionType, signal, options);
            foreach (var binsContainer in binsContainers)
                foreach (var bin in binsContainer.Bins)
                {
                    var dataPoint = options.SelectedAggregationType == AggregationCalculationType.Sum
                        ? GetDataPointForSum(bin)
                        : GetDataPointForAverage(bin);
                    series.DataPoints.Add(dataPoint);
                }
            chart.Series.Add(series);
        }


        protected override List<AggregationResult> GetTimeOfDayCharts(AggregationOptions options, List<Location> signals)
        {
            var charts = new List<AggregationResult>();
            switch (options.SelectedSeries)
            {
                case SeriesType.PhaseNumber:
                    foreach (var signal in signals)
                    {
                        charts.Add(ForLocations(GetTimeOfDayXAxisApproachSeriesChart(signal, options), signal));
                    }
                    break;
                case SeriesType.Direction:
                    foreach (var signal in signals)
                    {
                        charts.Add(ForLocations(GetTimeOfDayXAxisDirectionSeriesChart(signal, options), signal));
                    }
                    break;
                case SeriesType.Signal:
                    charts.Add(ForLocations(GetTimeOfDayXAxisSignalSeriesChart(signals, options), signals));
                    break;
                case SeriesType.Route:
                    charts.Add(ForLocations(GetTimeOfDayXAxisRouteSeriesChart(signals, options), signals));
                    break;
                default:
                    throw new Exception("Invalid X-Axis Series Combination");
            }
            return charts;
        }


        private void SetTimeofDayAxisSignalSeriesForEventCount(Location signal, AggregationResult chart)
        {
            //var eventCountOptions = new  ApproachEventCountAggregationOptions(this);
            //var binsContainers = eventCountOptions.GetBinsContainersByRoute(new List<Location> { signal });
            //Series series = CreateEventCountSeries();
            //eventCountOptions.SetTimeAggregateSeries(series, binsContainers);
            //chart.Series.Add(series);
        }


        protected AggregationResult GetTimeOfDayXAxisDirectionSeriesChart(Location signal, AggregationOptions options)
        {
            var chart = new AggregationResult();
            var availableDirections = signal.GetAvailableDirections().ToList();
            if (availableDirections == null) return chart;
            // One direction at a time: the repositories' database context can't run queries in parallel.
            foreach (var direction in availableDirections)
            {
                var binsContainers = GetBinsContainersByDirection(direction, signal, options);
                var series = CreateSeries(direction.GetDisplayName());
                SetTimeAggregateSeries(series, binsContainers, options);
                chart.Series.Add(series);
            }

            return chart;
        }


        protected AggregationResult GetTimeOfDayXAxisApproachSeriesChart(Location signal, AggregationOptions options)
        {
            var chart = new AggregationResult();
            var seriesList = new List<Series>();
            // One approach at a time: the repositories' database context can't run queries in parallel.
            foreach (var approach in signal.Approaches)
            {
                if (ChartsProtected(approach))
                {
                    var binsContainers = GetBinsContainersByApproach(approach, true, options);
                    var series = CreateSeries(GetSeriesName(approach, true));
                    SetTimeAggregateSeries(series, binsContainers, options);
                    seriesList.Add(series);
                }
                if (SeparatesProtectedAndPermissive && approach.PermissivePhaseNumber != null)
                {
                    var permissiveBinsContainers = GetBinsContainersByApproach(approach, false, options);
                    var permissiveSeries = CreateSeries(GetSeriesName(approach, false));
                    SetTimeAggregateSeries(permissiveSeries, permissiveBinsContainers, options);
                    seriesList.Add(permissiveSeries);
                }
            }
            var orderedSeries = seriesList.OrderBy(s => s.Identifier).ToList();
            foreach (var series in orderedSeries)
                chart.Series.Add(series);
            return chart;
        }


        protected List<Series> GetSignalsXAxisPhaseNumberSeries(List<Location> signals, AggregationOptions options)
        {
            var seriesList = new List<Series>();
            var availablePhaseNumbers = new List<int>();
            foreach (var signal in signals)
                availablePhaseNumbers.AddRange(GetPhasesToChart(signal));
            availablePhaseNumbers = availablePhaseNumbers.Distinct().ToList();
            foreach (var phaseNumber in availablePhaseNumbers)
            {
                var seriesName = "Phase " + phaseNumber;
                Series series = GetSignalXAxisPhaseNumberSeries(signals, phaseNumber, seriesName, options);
                seriesList.Add(series);
            }
            return seriesList;
        }

        public Series GetSignalXAxisPhaseNumberSeries(List<Location> signals, int phaseNumber, string seriesName, AggregationOptions options)
        {
            var series = CreateSeries(seriesName);
            foreach (var signal in signals)
            {
                var binsContainers = GetBinsContainersByPhaseNumber(signal, phaseNumber, options);
                var dataPoint = new AggregationDataPoint
                {
                    Identifier = signal.LocationDescription(),
                    // The average is the average bin, not the average container total.
                    Value = options.SelectedAggregationType == AggregationCalculationType.Sum
                    ? BinCombiner.Total(binsContainers)
                    : BinCombiner.Average(binsContainers)
                };
                series.DataPoints.Add(dataPoint);
            }

            return series;
        }

        protected AggregationResult GetApproachXAxisChart(Location signal, AggregationOptions options)
        {
            var chart = new AggregationResult();
            Series series = GetApproachXAxisApproachSeries(signal, options);
            chart.Series.Add(series);
            return chart;
        }

        private Series GetApproachXAxisApproachSeries(Location signal, AggregationOptions options)
        {
            var series = CreateSeries(signal.LocationDescription());
            foreach (var approach in signal.Approaches)
            {
                var binsContainers = ChartsProtected(approach) ? GetBinsContainersByApproach(approach, true, options) : null;
                if (binsContainers != null && binsContainers.Any())
                {
                    var dataPoint = new AggregationDataPoint();
                    if (options.SelectedAggregationType == AggregationCalculationType.Sum)
                        dataPoint.Value = BinCombiner.Total(binsContainers);
                    else
                        dataPoint.Value = BinCombiner.Average(binsContainers);

                    dataPoint.Identifier = GetSeriesName(approach, true);
                    series.DataPoints.Add(dataPoint);
                }

                if (SeparatesProtectedAndPermissive && approach.PermissivePhaseNumber != null)
                {
                    var binsContainers2 = GetBinsContainersByApproach(approach, false, options);
                    if (binsContainers2 != null && binsContainers2.Any())
                    {
                        var dataPoint2 = new AggregationDataPoint();
                        if (options.SelectedAggregationType == AggregationCalculationType.Sum)
                            dataPoint2.Value = BinCombiner.Total(binsContainers2);
                        else
                            dataPoint2.Value = BinCombiner.Average(binsContainers2);
                        dataPoint2.Identifier = GetSeriesName(approach, false);
                        series.DataPoints.Add(dataPoint2);
                    }
                }
            }

            return series;
        }


        protected void GetPhaseXAxisChart(Location signal, AggregationResult chart, AggregationOptions options)
        {
            Series series = GetPhaseXAxisPhaseSeries(signal, options);
            chart.Series.Add(series);
        }

        public Series GetPhaseXAxisPhaseSeries(Location signal, AggregationOptions options)
        {
            var series = CreateSeries(signal.LocationDescription());
            var phaseNumbers = GetPhasesToChart(signal);
            foreach (var phaseNumber in phaseNumbers)
            {
                var dataPoint = new AggregationDataPoint();
                if (options.SelectedAggregationType == AggregationCalculationType.Sum)
                    dataPoint.Value = GetSumByPhaseNumber(signal, phaseNumber, options);
                else
                    dataPoint.Value = GetAverageByPhaseNumber(signal, phaseNumber, options);
                dataPoint.Identifier = "Phase " + phaseNumber;
                series.DataPoints.Add(dataPoint);
            }
            return series;
        }

        protected AggregationResult GetTimeXAxisApproachSeriesChart(Location signal, AggregationOptions options)
        {
            var chart = new AggregationResult();
            var i = 1;
            foreach (var approach in signal.Approaches)
            {
                if (ChartsProtected(approach))
                {
                    GetApproachTimeSeriesByProtectedPermissive(chart, approach, true, options);
                    i++;
                }
                if (SeparatesProtectedAndPermissive && approach.PermissivePhaseNumber != null)
                {
                    GetApproachTimeSeriesByProtectedPermissive(chart, approach, false, options);
                    i++;
                }
            }
            return chart;
        }

        // Names the protected and permissive phases of one approach apart, e.g. "NBT - PH 2" and "NBT - PH 5".
        internal static string GetPhaseSeriesName(Approach approach, bool getProtectedPhase) =>
            GetPhaseSeriesName(approach, getProtectedPhase ? approach.ProtectedPhaseNumber : approach.PermissivePhaseNumber.Value);

        private static string GetPhaseSeriesName(Approach approach, int phaseNumber) =>
            approach.Description + " - PH " + phaseNumber;

        private void GetApproachTimeSeriesByProtectedPermissive(AggregationResult chart, Approach approach,
            bool getProtectedPhase, AggregationOptions options)
        {
            Series series = GetTimeXAxisPhaseSeries(approach, getProtectedPhase, options);
            chart.Series.Add(series);
        }

        private Series GetTimeXAxisPhaseSeries(Approach approach, bool getProtectedPhase, AggregationOptions options)
        {
            var binsContainers = GetBinsContainersByApproach(approach, getProtectedPhase, options);
            var series = CreateSeries(GetSeriesName(approach, getProtectedPhase));
            if ((options.TimeOptions.SelectedBinSize == TimeOptions.BinSize.Month ||
                 options.TimeOptions.SelectedBinSize == TimeOptions.BinSize.Year) &&
                options.TimeOptions.TimeOption == TimeOptions.TimePeriodOptions.TimePeriod)
                foreach (var binsContainer in binsContainers)
                {
                    var dataPoint = options.SelectedAggregationType == AggregationCalculationType.Sum
                        ? GetContainerDataPointForSum(binsContainer)
                        : GetContainerDataPointForAverage(binsContainer);
                    series.DataPoints.Add(dataPoint);
                }
            else
                foreach (var bin in binsContainers.FirstOrDefault()?.Bins)
                {
                    var dataPoint = options.SelectedAggregationType == AggregationCalculationType.Sum
                        ? GetDataPointForSum(bin)
                        : GetDataPointForAverage(bin);
                    series.DataPoints.Add(dataPoint);
                }

            return series;
        }

        protected abstract List<BinsContainer> GetBinsContainersByApproach(Approach approach, bool getprotectedPhase, AggregationOptions options);
        protected abstract double GetAverageByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options);
        protected abstract double GetSumByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options);
        protected abstract double GetAverageByDirection(Location signal, DirectionTypes direction, AggregationOptions options);
        protected abstract double GetSumByDirection(Location signal, DirectionTypes direction, AggregationOptions options);
        protected abstract List<BinsContainer> GetBinsContainersByDirection(DirectionTypes directionType, Location signal, AggregationOptions options);
        protected abstract List<BinsContainer> GetBinsContainersByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options);

    }
}