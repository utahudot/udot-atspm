#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/DetectorVolumeAggregationOptions.cs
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
    public enum DetectorVolumeDataTypes { DetectorActivationCount }

    //AggregatedDataTypes = new List<AggregatedDataType>
    //{
    //    new AggregatedDataType { Id = 0, DataName = "DetectorActivationCount" }
    //};

    public class DetectorVolumeAggregationOptions : DetectorAggregationMetricOptions
    {
        private readonly IDetectorEventCountAggregationRepository detectorEventCountAggregationRepository;

        public DetectorVolumeAggregationOptions(
            IDetectorEventCountAggregationRepository detectorEventCountAggregationRepository,
            ILocationRepository locationRepository,
            ILogger<DetectorVolumeAggregationOptions> logger) : base(locationRepository, logger, detectorEventCountAggregationRepository)
        {
            this.detectorEventCountAggregationRepository = detectorEventCountAggregationRepository;
        }

        protected override double GetAverageByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var detectorAggregationBySignal =
                new DetectorAggregationBySignal(this, signal, phaseNumber, detectorEventCountAggregationRepository, options);
            return detectorAggregationBySignal.Average;
        }

        protected override double GetSumByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var detectorAggregationBySignal =
                new DetectorAggregationBySignal(this, signal, phaseNumber, detectorEventCountAggregationRepository, options);
            return detectorAggregationBySignal.Total;
        }

        protected override double GetAverageByDirection(Location signal, DirectionTypes direction, AggregationOptions options)
        {
            var detectorAggregationBySignal =
                new DetectorAggregationBySignal(this, signal, direction, detectorEventCountAggregationRepository, options);
            return detectorAggregationBySignal.Average;
        }

        protected override double GetSumByDirection(Location signal, DirectionTypes direction, AggregationOptions options)
        {
            var detectorAggregationByDetector =
                new DetectorAggregationBySignal(this, signal, direction, detectorEventCountAggregationRepository, options);
            return detectorAggregationByDetector.Total;
        }

        protected override List<BinsContainer> GetBinsContainersBySignal(Location signal, AggregationOptions options)
        {
            var detectorAggregationByDetector = new DetectorAggregationBySignal(this, signal, detectorEventCountAggregationRepository, options);
            return detectorAggregationByDetector.BinsContainers;
        }

        protected override List<BinsContainer> GetBinsContainersByDirection(DirectionTypes directionType,
            Location signal, AggregationOptions options)
        {
            var detectorAggregationBySignal =
                new DetectorAggregationBySignal(this, signal, directionType, detectorEventCountAggregationRepository, options);
            return detectorAggregationBySignal.BinsContainers;
        }

        protected override List<BinsContainer> GetBinsContainersByPhaseNumber(Location signal, int phaseNumber, AggregationOptions options)
        {
            var detectorAggregationBySignal =
                new DetectorAggregationBySignal(this, signal, phaseNumber, detectorEventCountAggregationRepository, options);
            return detectorAggregationBySignal.BinsContainers;
        }

        public override List<BinsContainer> GetBinsContainersByRoute(List<Location> signals, AggregationOptions options)
        {
            // One location at a time: the repository's database context can't run queries in parallel.
            var signalBinsContainers = signals
                .Select(signal => new DetectorAggregationBySignal(this, signal, detectorEventCountAggregationRepository, options).BinsContainers)
                .ToList();
            var binsContainers = BinFactory.GetBins(options.TimeOptions);
            BinCombiner.Merge(binsContainers, signalBinsContainers, BinCombination.Sum);
            return binsContainers;
        }

        protected override List<BinsContainer> GetBinsContainersByDetector(Detector detector, AggregationOptions options, IDetectorEventCountAggregationRepository repository)
        {
            var detectorAggregationByDetector = new DetectorAggregationByDetector(detector, this, repository, options);
            return detectorAggregationByDetector.BinsContainers;
        }


        protected override List<BinsContainer> GetBinsContainersByApproach(Approach approach, bool getprotectedPhase, AggregationOptions options)
        {
            var detectorAggregationByDetector = new DetectorAggregationByApproach(approach, this, getprotectedPhase, detectorEventCountAggregationRepository, options);
            return detectorAggregationByDetector.BinsContainers;
        }
    }
}