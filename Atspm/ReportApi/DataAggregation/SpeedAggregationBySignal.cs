#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/SpeedAggregationBySignal.cs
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
    public class SpeedAggregationBySignal : AggregationBySignal
    {
        private readonly IApproachSpeedAggregationRepository approachSpeedAggregationRepository;

        public SpeedAggregationBySignal(
            ApproachSpeedAggregationOptions approachSpeedAggregationOptions,
            Location signal,
            IApproachSpeedAggregationRepository approachSpeedAggregationRepository,
            AggregationOptions options
            ) : base(
            approachSpeedAggregationOptions, signal, options)
        {
            this.approachSpeedAggregationRepository = approachSpeedAggregationRepository;
            ApproachSpeedEvents = new List<SpeedAggregationByApproach>();
            foreach (var approach in signal.Approaches)
                AddApproach(approachSpeedAggregationOptions, approach, options);
            LoadBins(null, null, options);
        }

        public SpeedAggregationBySignal(
            ApproachSpeedAggregationOptions approachSpeedAggregationOptions,
            Location signal,
            int phaseNumber,
            IApproachSpeedAggregationRepository approachSpeedAggregationRepository,
            AggregationOptions options
            ) : base(approachSpeedAggregationOptions, signal, options)
        {
            this.approachSpeedAggregationRepository = approachSpeedAggregationRepository;
            ApproachSpeedEvents = new List<SpeedAggregationByApproach>();
            foreach (var approach in signal.Approaches)
                if (ApproachAggregationMetricOptions.GetPrimaryPhase(approach) == phaseNumber)
                    AddApproach(approachSpeedAggregationOptions, approach, options);
            LoadBins(null, null, options);
        }

        public SpeedAggregationBySignal(
            ApproachSpeedAggregationOptions approachSpeedAggregationOptions,
            Location signal,
            DirectionTypes direction,
            IApproachSpeedAggregationRepository approachSpeedAggregationRepository,
            AggregationOptions options
            ) : base(approachSpeedAggregationOptions, signal, options)
        {
            this.approachSpeedAggregationRepository = approachSpeedAggregationRepository;
            ApproachSpeedEvents = new List<SpeedAggregationByApproach>();
            foreach (var approach in signal.Approaches)
                if (approach.DirectionType.Id == direction)
                    AddApproach(approachSpeedAggregationOptions, approach, options);
            LoadBins(null, null, options);
        }

        public List<SpeedAggregationByApproach> ApproachSpeedEvents { get; }

        protected override void LoadBins(SignalAggregationMetricOptions aggregationMetricOptions, Location signal, AggregationOptions options) =>
            CombineApproaches(options);

        protected override void LoadBins(ApproachAggregationMetricOptions? approachAggregationMetricOptions, Location? signal, AggregationOptions options) =>
            CombineApproaches(options);

        // Speeds are averaged across approaches, weighted by vehicle count, so an approach without
        // speed data doesn't lower them; Speed Volume is added.
        private void CombineApproaches(AggregationOptions options) =>
            BinCombiner.Merge(BinsContainers, ApproachSpeedEvents.Select(a => a.BinsContainers).ToList(),
                ApproachSpeedAggregationOptions.CombinationFor(options.DataType));

        // Speed records have no protected or permissive split, so each approach is read once.
        private void AddApproach(
            ApproachSpeedAggregationOptions approachSpeedAggregationOptions,
            Approach approach,
            AggregationOptions options
            )
        {
            ApproachSpeedEvents.Add(
                new SpeedAggregationByApproach(
                    approach,
                    approachSpeedAggregationOptions,
                    options.Start,
                    options.End,
                    true,
                    options.DataType,
                    approachSpeedAggregationRepository,
                    options
                    ));
        }
    }
}