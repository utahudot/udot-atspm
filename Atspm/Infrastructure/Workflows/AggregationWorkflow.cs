#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.ATSPM.Infrastructure.Workflows/AggregationWorkflow.cs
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
using Utah.Udot.Atspm.Analysis.Workflows;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Infrastructure.WorkflowSteps;

namespace Utah.Udot.ATSPM.Infrastructure.Workflows
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// Workflow for aggregating event logs into traffic metrics and analysis results,
    /// coordinating parallel child aggregation workflows and persisting compressed outputs.
    /// </summary>
    public class AggregationWorkflow : Utah.Udot.Atspm.Toolkit.Workflows.WorkflowBase<Tuple<Location, IEnumerable<CompressedEventLogBase>>, CompressedAggregationBase>
    {
        private readonly IServiceScopeFactory _services;
        private readonly Timeline<StartEndRange> _timeline;
        private readonly int _parallelProcesses;
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregationWorkflow"/> class.
        /// </summary>
        /// <param name="services">The service scope factory to resolve dependencies.</param>
        /// <param name="timeline">The timeline specifying the start and end ranges for aggregation.</param>
        /// <param name="parallelProcesses">The maximum degree of parallel processes to run.</param>
        /// <param name="cancellationToken">The cancellation token to observe.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans on Infrastructure steps.</param>
        public AggregationWorkflow(
            IServiceScopeFactory services,
            Timeline<StartEndRange> timeline,
            int parallelProcesses = 1,
            CancellationToken cancellationToken = default,
            bool enablePerItemTracing = false)
            : base(new WorkflowOptions
            {
                BlockOptions = new DataflowBlockOptions { CancellationToken = cancellationToken },
                EnablePerItemTracing = enablePerItemTracing
            }, nameof(AggregationWorkflow))
        {
            _services = services;
            _timeline = timeline;
            _parallelProcesses = parallelProcesses;
            _cancellationToken = cancellationToken;
        }

        /// <summary>
        /// Gets the step that restores and filters archived event logs for a location.
        /// </summary>
        public RestorArchivedEventsProcess RestorArchivedEventsProcess { get; private set; }

        /// <summary>
        /// Gets the broadcast block that fans out restored events to all child aggregation workflows.
        /// </summary>
        public BroadcastBlock<Tuple<Location, IEnumerable<EventLogModelBase>>> BroadcastEvents { get; private set; }

        /// <summary>
        /// Gets the detector event count aggregation child workflow.
        /// </summary>
        public AggregateDetectorEventCountWorkflow AggregateDetectorEventCountWorkflow { get; private set; }

        /// <summary>
        /// Gets the pedestrian phases aggregation child workflow.
        /// </summary>
        public AggregatePedestrianPhasesWorkflow AggregatePedestrianPhasesWorkflow { get; private set; }

        /// <summary>
        /// Gets the phase cycles aggregation child workflow.
        /// </summary>
        public AggregatePhaseCyclesWorkflow AggregatePhaseCyclesWorkflow { get; private set; }

        /// <summary>
        /// Gets the phase split monitor aggregation child workflow.
        /// </summary>
        public AggregatePhaseSplitMonitorWorkflow AggregatePhaseSplitMonitorWorkflow { get; private set; }

        /// <summary>
        /// Gets the preemption aggregation child workflow.
        /// </summary>
        public AggregatePreemptionWorkflow AggregatePreemptionWorkflow { get; private set; }

        /// <summary>
        /// Gets the priority aggregation child workflow.
        /// </summary>
        public AggregatePriorityWorkflow AggregatePriorityWorkflow { get; private set; }

        /// <summary>
        /// Gets the phase terminations aggregation child workflow.
        /// </summary>
        public AggregatePhaseTerminationsWorkflow AggregatePhaseTerminationsWorkflow { get; private set; }

        /// <summary>
        /// Gets the signal event count aggregation child workflow.
        /// </summary>
        public AggregateSignalEventCountWorkflow AggregateSignalEventCountWorkflow { get; private set; }

        /// <summary>
        /// Gets the approach split fail aggregation child workflow.
        /// </summary>
        public AggregateApproachSplitFailWorkflow AggregateApproachSplitFailWorkflow { get; private set; }

        /// <summary>
        /// Gets the signal timing plans aggregation child workflow.
        /// </summary>
        public AggregateSignalTimingPlansWorkflow AggregateSignalTimingPlansWorkflow { get; private set; }

        /// <summary>
        /// Gets the step that groups and compresses aggregation results.
        /// </summary>
        public ArchiveAggregationsProcess ArchiveAggregationsProcess { get; private set; }

        /// <summary>
        /// Gets the step that persists compressed aggregations to the repository.
        /// </summary>
        public SaveArchivedAggregationsProcess SaveArchivedAggregationsProcess { get; private set; }

        /// <summary>
        /// Gets the step that reconciles and persists signal timing plans.
        /// </summary>
        public SaveSignalTimingPlansStep SaveSignalTimingPlansStep { get; private set; }

        /// <inheritdoc/>
        protected override async Task InstantiateStepsAsync(CancellationToken cancellationToken)
        {
            var aggregationOptions = new AggregationWorkflowOptions()
            {
                Timeline = _timeline,
                MaxDegreeOfParallelism = _parallelProcesses,
                CancellationToken = _cancellationToken
            };

            RestorArchivedEventsProcess = new(
                new ExecutionDataflowBlockOptions() { MaxDegreeOfParallelism = _parallelProcesses, CancellationToken = _cancellationToken },
                EnablePerItemTracing);
            BroadcastEvents = new(null, new DataflowBlockOptions() { CancellationToken = _cancellationToken });

            AggregateDetectorEventCountWorkflow = new(aggregationOptions);
            AggregatePedestrianPhasesWorkflow = new(aggregationOptions);
            AggregatePhaseCyclesWorkflow = new(aggregationOptions);
            AggregatePhaseSplitMonitorWorkflow = new(aggregationOptions);
            AggregatePreemptionWorkflow = new(aggregationOptions);
            AggregatePriorityWorkflow = new(aggregationOptions);
            AggregatePhaseTerminationsWorkflow = new(aggregationOptions);
            AggregateSignalEventCountWorkflow = new(aggregationOptions);
            AggregateApproachSplitFailWorkflow = new(aggregationOptions);
            AggregateSignalTimingPlansWorkflow = new(aggregationOptions);

            await Task.WhenAll(
                AggregateDetectorEventCountWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePedestrianPhasesWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePhaseCyclesWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePhaseSplitMonitorWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePreemptionWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePriorityWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregatePhaseTerminationsWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregateSignalEventCountWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregateApproachSplitFailWorkflow.InitializeAsync(cancellationToken: cancellationToken),
                AggregateSignalTimingPlansWorkflow.InitializeAsync(cancellationToken: cancellationToken)
            );

            ArchiveAggregationsProcess = new ArchiveAggregationsProcess(
                new ExecutionDataflowBlockOptions() { MaxDegreeOfParallelism = _parallelProcesses, CancellationToken = _cancellationToken },
                EnablePerItemTracing);
            SaveArchivedAggregationsProcess = new(
                _services,
                new ExecutionDataflowBlockOptions() { MaxDegreeOfParallelism = _parallelProcesses, CancellationToken = _cancellationToken },
                EnablePerItemTracing);
            SaveSignalTimingPlansStep = new(
                _services,
                new ExecutionDataflowBlockOptions() { EnsureOrdered = false, MaxDegreeOfParallelism = _parallelProcesses, CancellationToken = _cancellationToken });
        }

        /// <inheritdoc/>
        protected override void AddStepsToTracker()
        {
            Steps.Add(RestorArchivedEventsProcess);
            Steps.Add(BroadcastEvents);

            Steps.Add(AggregateDetectorEventCountWorkflow.Output);
            Steps.Add(AggregatePedestrianPhasesWorkflow.Output);
            Steps.Add(AggregatePhaseCyclesWorkflow.Output);
            Steps.Add(AggregatePhaseSplitMonitorWorkflow.Output);
            Steps.Add(AggregatePreemptionWorkflow.Output);
            Steps.Add(AggregatePriorityWorkflow.Output);
            Steps.Add(AggregatePhaseTerminationsWorkflow.Output);
            Steps.Add(AggregateSignalEventCountWorkflow.Output);
            Steps.Add(AggregateApproachSplitFailWorkflow.Output);
            Steps.Add(AggregateSignalTimingPlansWorkflow.Output);

            Steps.Add(ArchiveAggregationsProcess);
            Steps.Add(SaveArchivedAggregationsProcess);
            Steps.Add(SaveSignalTimingPlansStep);
        }

        /// <inheritdoc/>
        protected override void LinkSteps()
        {
            Input.LinkTo(RestorArchivedEventsProcess, new DataflowLinkOptions() { PropagateCompletion = true });
            RestorArchivedEventsProcess.LinkTo(BroadcastEvents, new DataflowLinkOptions() { PropagateCompletion = true });

            BroadcastEvents.LinkTo(AggregateDetectorEventCountWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePedestrianPhasesWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePhaseCyclesWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePhaseSplitMonitorWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePreemptionWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePriorityWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregatePhaseTerminationsWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregateSignalEventCountWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregateApproachSplitFailWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });
            BroadcastEvents.LinkTo(AggregateSignalTimingPlansWorkflow.Input, new DataflowLinkOptions() { PropagateCompletion = true });

            AggregateDetectorEventCountWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePedestrianPhasesWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePhaseCyclesWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePhaseSplitMonitorWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePreemptionWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePriorityWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregatePhaseTerminationsWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregateSignalEventCountWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });
            AggregateApproachSplitFailWorkflow.Output.LinkTo(ArchiveAggregationsProcess, new DataflowLinkOptions { PropagateCompletion = false });

            AggregateSignalTimingPlansWorkflow.Output.LinkTo(SaveSignalTimingPlansStep, new DataflowLinkOptions() { PropagateCompletion = true });
            SaveSignalTimingPlansStep.LinkTo(DataflowBlock.NullTarget<SignalTimingPlan>());

            Task.WhenAll(
                AggregateDetectorEventCountWorkflow.Output.Completion,
                AggregatePedestrianPhasesWorkflow.Output.Completion,
                AggregatePhaseCyclesWorkflow.Output.Completion,
                AggregatePhaseSplitMonitorWorkflow.Output.Completion,
                AggregatePreemptionWorkflow.Output.Completion,
                AggregatePriorityWorkflow.Output.Completion,
                AggregatePhaseTerminationsWorkflow.Output.Completion,
                AggregateSignalEventCountWorkflow.Output.Completion,
                AggregateApproachSplitFailWorkflow.Output.Completion)
                .ContinueWith(_ =>
                {
                    ArchiveAggregationsProcess.Complete();
                }, _cancellationToken);

            ArchiveAggregationsProcess.LinkTo(SaveArchivedAggregationsProcess, new DataflowLinkOptions() { PropagateCompletion = true });
            SaveArchivedAggregationsProcess.LinkTo(Output, new DataflowLinkOptions() { PropagateCompletion = false });
        }

        /// <inheritdoc/>
        protected override void OnStepsLinked()
        {
            _ = TrackWorkflowCompletionAsync();
        }

        private async Task TrackWorkflowCompletionAsync()
        {
            try
            {
                await Task.WhenAll(
                    SaveArchivedAggregationsProcess.Completion,
                    SaveSignalTimingPlansStep.Completion
                );

                Output.Complete();
            }
            catch (Exception ex)
            {
                ((IDataflowBlock)Output).Fault(ex);
            }
        }
    }
}
