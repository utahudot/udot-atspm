#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.ATSPM.Infrastructure.Workflows/ArchiveEventLogsWorkflow.cs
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

using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.ATSPM.Infrastructure.WorkflowSteps;

namespace Utah.Udot.ATSPM.Infrastructure.Workflows
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// A workflow designed to batch, compress, and persist device event logs into an archive repository.
    /// </summary>
    public class ArchiveEventLogsWorkflow : WorkflowBase<Tuple<Device, EventLogModelBase>, CompressedEventLogBase>
    {
        private readonly IServiceScopeFactory _services;
        private readonly int _batchSize;
        private readonly int _parallelProcesses;
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="ArchiveEventLogsWorkflow"/> class.
        /// </summary>
        /// <param name="services">The service scope factory for repository dependencies.</param>
        /// <param name="batchSize">The number of logs to group before processing.</param>
        /// <param name="parallelProcesses">The maximum degree of parallelism for the archival step.</param>
        /// <param name="cancellationToken">The token to monitor for workflow cancellation.</param>
        public ArchiveEventLogsWorkflow(IServiceScopeFactory services, int batchSize = 50000, int parallelProcesses = 50, CancellationToken cancellationToken = default)
            : base(new DataflowBlockOptions { CancellationToken = cancellationToken })
        {
            _services = services;
            _batchSize = batchSize;
            _parallelProcesses = parallelProcesses;
            _cancellationToken = cancellationToken;
        }

        /// <inheritdoc/>
        public BatchBlock<Tuple<Device, EventLogModelBase>> BatchEventLogs { get; private set; }

        /// <inheritdoc/>
        public ArchiveDataEvents ArchiveDeviceData { get; private set; }

        /// <inheritdoc/>
        public SaveArchivedEventLogs SaveEventsToRepo { get; private set; }

        /// <inheritdoc/>
        protected override void AddStepsToTracker()
        {
            Steps.Add(BatchEventLogs);
            Steps.Add(ArchiveDeviceData);
            Steps.Add(SaveEventsToRepo);
        }

        /// <inheritdoc/>
        protected override Task InstantiateStepsAsync(CancellationToken cancellationToken)
        {
            BatchEventLogs = new(_batchSize, new GroupingDataflowBlockOptions()
            {
                EnsureOrdered = false,
                BoundedCapacity = Math.Max(_batchSize * 2, 2),
                CancellationToken = _cancellationToken
            });
            ArchiveDeviceData = new(new ExecutionDataflowBlockOptions()
            {
                EnsureOrdered = false,
                MaxDegreeOfParallelism = _parallelProcesses,
                BoundedCapacity = Math.Max(_parallelProcesses * 2, 4),
                CancellationToken = _cancellationToken
            }, EnablePerItemTracing);
            SaveEventsToRepo = new(_services, new ExecutionDataflowBlockOptions()
            {
                EnsureOrdered = false,
                MaxDegreeOfParallelism = 1,
                BoundedCapacity = Math.Max(_parallelProcesses * 4, 16),
                CancellationToken = _cancellationToken
            }, EnablePerItemTracing);

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        protected override void LinkSteps()
        {
            Input.LinkTo(BatchEventLogs, new DataflowLinkOptions() { PropagateCompletion = true });
            BatchEventLogs.LinkTo(ArchiveDeviceData, new DataflowLinkOptions() { PropagateCompletion = true });
            ArchiveDeviceData.LinkTo(SaveEventsToRepo, new DataflowLinkOptions() { PropagateCompletion = true });
            SaveEventsToRepo.LinkTo(Output, new DataflowLinkOptions() { PropagateCompletion = true });
        }
    }
}


