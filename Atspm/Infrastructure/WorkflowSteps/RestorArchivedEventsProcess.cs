#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.WorkflowSteps/RestorArchivedEventsProcess.cs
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

using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Models.EventLogModels;

namespace Utah.Udot.Atspm.Infrastructure.WorkflowSteps
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// Transforms a tuple containing a <see cref="Location"/> and a collection of <see cref="CompressedEventLogBase"/> objects
    /// into a tuple of <see cref="Location"/> and a flattened, filtered collection of <see cref="EventLogModelBase"/> events.
    /// </summary>
    /// <param name="dataflowBlockOptions">Options for configuring the dataflow block execution. Optional.</param>
    /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
    public class RestorArchivedEventsProcess(ExecutionDataflowBlockOptions dataflowBlockOptions = default, bool enablePerItemTracing = false)
        : TransformProcessStepBase<Tuple<Location, IEnumerable<CompressedEventLogBase>>, Tuple<Location, IEnumerable<EventLogModelBase>>>(dataflowBlockOptions, enablePerItemTracing)
    {
        /// <inheritdoc/>
        protected override Task<Tuple<Location, IEnumerable<EventLogModelBase>>> ProcessAsync(Tuple<Location, IEnumerable<CompressedEventLogBase>> input, CancellationToken cancellationToken = default)
        {
            var location = input.Item1;
            var events = input.Item2
                .SelectMany(m => m.Data)
                .FromSpecification(new EventLogSpecification(location))
                .ToList()
                .AsEnumerable();

            return Task.FromResult(Tuple.Create(location, events));
        }
    }
}
