#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApi - Utah.Udot.Atspm.ReportApi.DataAggregation/AggregationByPhase.cs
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
    public abstract class AggregationByPhase
    {
        //protected List<ApproachEventCountAggregation> ApproachEventCountAggregations { get; set; }
        public double Total
        {
            get { return BinCombiner.Total(BinsContainers); }
        }


        public int PhaseNumber { get; }
        public List<BinsContainer> BinsContainers { get; set; } = new List<BinsContainer>();

        // The average bin across every container.
        public double Average
        {
            get { return BinCombiner.Average(BinsContainers); }
        }

        public AggregationByPhase(Location signal, int phaseNumber, PhaseAggregationMetricOptions phaseAggregationMetricOptions, int dataType, AggregationOptions options)
        {
            BinsContainers = BinFactory.GetBins(options.TimeOptions);
            PhaseNumber = phaseNumber;
            // Each subclass loads its bins once it has stored its repository: loading here
            // would run the subclass's LoadBins before its constructor, against a null repository.
        }


        protected abstract void LoadBins(Location signal, int phaseNumber, PhaseAggregationMetricOptions phaseAggregationMetricOptions, int dataType, AggregationOptions options);


    }
}