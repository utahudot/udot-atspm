#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Toolkit.Common;
using Utah.Udot.Atspm.Toolkit.Metrics;
using Utah.Udot.Atspm.Toolkit.Tracing;
using Utah.Udot.Atspm.Toolkit.Workflows;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class WorkflowBaseTests
    {
        private sealed class MultiplyStep(int factor, ExecutionDataflowBlockOptions? options = null, bool enablePerItemTracing = false)
            : TransformProcessStepBase<int, int>(options, enablePerItemTracing)
        {
            protected override Task<int> ProcessAsync(int input, CancellationToken cancellationToken = default)
                => Task.FromResult(input * factor);
        }

        private sealed class LinearWorkflow(int factor, WorkflowOptions? options = null, string name = "LinearWorkflow")
            : WorkflowBase<int, int>(options, name)
        {
            private MultiplyStep _multiply = null!;

            public void AddMetadata(string key, object value) => SetMetadata(key, value);

            protected override Task InstantiateStepsAsync(CancellationToken cancellationToken)
            {
                _multiply = new MultiplyStep(
                    factor,
                    new ExecutionDataflowBlockOptions
                    {
                        BoundedCapacity = 4,
                        CancellationToken = BlockOptions.CancellationToken
                    },
                    EnablePerItemTracing);
                return Task.CompletedTask;
            }

            protected override void AddStepsToTracker()
            {
                Steps.Add(_multiply);
            }

            protected override void LinkSteps()
            {
                Input.LinkTo(_multiply, new DataflowLinkOptions { PropagateCompletion = true });
                _multiply.LinkTo(Output, new DataflowLinkOptions { PropagateCompletion = true });
            }
        }

        private sealed class CompositeWorkflow(bool faultSideBranch = false, WorkflowOptions? options = null, string name = "CompositeWorkflow")
            : WorkflowBase<int, int>(options, name)
        {
            private LinearWorkflow _child = null!;
            private ActionBlock<int> _sideBranch = null!;
            private ActionBlock<int> _fanOut = null!;

            public List<int> SideBranchReceived { get; } = [];

            protected override async Task InstantiateStepsAsync(CancellationToken cancellationToken)
            {
                _child = new LinearWorkflow(3, new WorkflowOptions { BlockOptions = BlockOptions }, "ChildLinear");
                await _child.InitializeAsync(cancellationToken: cancellationToken);

                _sideBranch = new ActionBlock<int>(item =>
                {
                    if (faultSideBranch)
                    {
                        throw new InvalidOperationException("Side branch faulted");
                    }

                    SideBranchReceived.Add(item);
                }, new ExecutionDataflowBlockOptions { BoundedCapacity = 4, CancellationToken = BlockOptions.CancellationToken });

                _fanOut = new ActionBlock<int>(async item =>
                {
                    await _sideBranch.SendAsync(item, BlockOptions.CancellationToken);
                    await Output.SendAsync(item, BlockOptions.CancellationToken);
                }, new ExecutionDataflowBlockOptions { BoundedCapacity = 4, CancellationToken = BlockOptions.CancellationToken });
            }

            protected override void AddStepsToTracker()
            {
                Steps.Add(_child.Output);
                Steps.Add(_fanOut);
                Steps.Add(_sideBranch);
            }

            protected override void LinkSteps()
            {
                Input.LinkTo(_child.Input, new DataflowLinkOptions { PropagateCompletion = true });
                _child.Output.LinkTo(_fanOut, new DataflowLinkOptions { PropagateCompletion = true });
            }

            protected override void OnStepsLinked()
            {
                _ = TrackCompositeCompletionAsync();
            }

            private async Task TrackCompositeCompletionAsync()
            {
                try
                {
                    await _fanOut.Completion;
                    _sideBranch.Complete();
                    await _sideBranch.Completion;
                    Output.Complete();
                }
                catch (Exception ex)
                {
                    ((IDataflowBlock)_sideBranch).Fault(ex);
                    ((IDataflowBlock)Output).Fault(ex);
                }
            }
        }

        private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
        {
            public void Report(T value) => handler(value);
        }

        [Fact]
        public async Task ExecuteAsync_AutoInitializesAndSupportsRepeatExecutions()
        {
            await using var workflow = new LinearWorkflow(2);

            var firstRun = new List<int>();
            await foreach (var item in workflow.ExecuteAsync(new[] { 1, 2, 3 }))
            {
                firstRun.Add(item);
            }

            var secondRun = new List<int>();
            await foreach (var item in workflow.ExecuteAsync(5))
            {
                secondRun.Add(item);
            }

            Assert.Equal([2, 4, 6], firstRun);
            Assert.Equal([10], secondRun);
        }

        [Fact]
        public async Task ExecuteAsync_ThrowsInvalidOperationException_WhenAutoInitializeIsFalseAndNotInitialized()
        {
            await using var workflow = new LinearWorkflow(2, new WorkflowOptions { AutoInitialize = false });

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await foreach (var _ in workflow.ExecuteAsync(5))
                {
                }
            });

            await workflow.InitializeAsync();
            var results = new List<int>();
            await foreach (var item in workflow.ExecuteAsync(5))
            {
                results.Add(item);
            }

            Assert.Equal([10], results);
        }

        [Fact]
        public async Task CompositeWorkflow_InitializesChildWorkflowAndPropagatesSideBranchFaults()
        {
            await using var healthy = new CompositeWorkflow(faultSideBranch: false);
            var results = new List<int>();

            await foreach (var item in healthy.ExecuteAsync(new[] { 1, 2, 3 }))
            {
                results.Add(item);
            }

            Assert.Equal([3, 6, 9], results);
            Assert.Equal([3, 6, 9], healthy.SideBranchReceived);

            await using var faulty = new CompositeWorkflow(faultSideBranch: true);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await foreach (var _ in faulty.ExecuteAsync(new[] { 1, 2, 3 }))
                {
                }
            });

            var statuses = faulty.GetStepStatuses();
            Assert.Contains(statuses, s => s.Status == TaskStatus.Faulted && s.Exception is InvalidOperationException);
        }

        [Fact]
        public async Task BufferBlockInput_IsLosslessUnderBackpressure()
        {
            await using var workflow = new LinearWorkflow(1, new WorkflowOptions
            {
                BlockOptions = new DataflowBlockOptions { BoundedCapacity = 2 }
            });
            await workflow.InitializeAsync();

            const int total = 200;
            var producer = Task.Run(async () =>
            {
                for (var i = 0; i < total; i++)
                {
                    await workflow.Input.SendAsync(i);
                }

                workflow.Input.Complete();
            });

            var received = new List<int>(total);
            await foreach (var item in workflow.Output.ReceiveAllAsync())
            {
                received.Add(item);
            }

            await producer;
            await workflow.Completion;

            Assert.Equal(total, received.Count);
            Assert.Equal(Enumerable.Range(0, total), received);
        }

        [Fact]
        public async Task Fault_FaultsAllStepsAndSurfacesInGetStepStatuses()
        {
            await using var workflow = new LinearWorkflow(2);
            await workflow.InitializeAsync();

            workflow.Fault(new ApplicationException("External fault"));

            await Assert.ThrowsAsync<ApplicationException>(() => workflow.Completion);

            var statuses = workflow.GetStepStatuses();
            Assert.NotEmpty(statuses);
            Assert.All(statuses, s => Assert.Equal(TaskStatus.Faulted, s.Status));
        }

        [Fact]
        public async Task ExecuteAsync_ReportsAggregatedStepProgressAndParentsStepActivitySpans()
        {
            const string uniqueWorkflowName = "TelemetryVerifiedWorkflow";
            var progressUpdates = new List<WorkflowProgress>();
            var progress = new SynchronousProgress<WorkflowProgress>(p => progressUpdates.Add(p));

            var activities = new ConcurrentBag<Activity>();
            using var activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name is WorkflowTrace.DefaultSourceName or WorkflowStepTrace.DefaultSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Add(activity)
            };
            ActivitySource.AddActivityListener(activityListener);

            long executions = 0;
            long activeDeltaSum = 0;
            long activeTransitions = 0;
            using var meterListener = new MeterListener();
            meterListener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == WorkflowMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
            {
                var isMatch = false;
                foreach (var tag in tags)
                {
                    if (tag.Key == "workflow.name" && Equals(tag.Value, uniqueWorkflowName))
                    {
                        isMatch = true;
                    }
                }

                if (!isMatch)
                {
                    return;
                }

                if (instrument.Name == "workflow.executions")
                {
                    Interlocked.Add(ref executions, measurement);
                }
                else if (instrument.Name == "workflow.active")
                {
                    Interlocked.Add(ref activeDeltaSum, measurement);
                    Interlocked.Increment(ref activeTransitions);
                }
            });
            meterListener.Start();

            await using var workflow = new LinearWorkflow(
                4,
                new WorkflowOptions { EnablePerItemTracing = true },
                uniqueWorkflowName);
            workflow.AddMetadata("Region", "Region2");

            var outputs = new List<int>();
            await foreach (var item in workflow.ExecuteAsync(new[] { 2, 3 }, progress))
            {
                outputs.Add(item);
            }

            Assert.Equal([8, 12], outputs);
            Assert.Equal(2, progressUpdates.Count);
            Assert.Equal("Started", progressUpdates[0].Status);
            Assert.Equal("Completed", progressUpdates[1].Status);
            Assert.Equal(2, progressUpdates[1].ItemsOutput);
            Assert.NotNull(progressUpdates[1].StepProgresses);
            Assert.Single(progressUpdates[1].StepProgresses!);
            Assert.Equal(2, progressUpdates[1].StepProgresses![0].ItemsPassed);
            Assert.Equal(1, executions);
            Assert.Equal(2, activeTransitions);
            Assert.Equal(0, activeDeltaSum);

            var workflowInitSpan = Assert.Single(activities, a => a.DisplayName == $"{uniqueWorkflowName}.Initialize");
            var workflowExecuteSpan = Assert.Single(activities, a => a.DisplayName == $"{uniqueWorkflowName}.Execute");
            Assert.Equal("Region2", workflowInitSpan.GetTagItem("service.metadata.Region"));
            Assert.Equal("Region2", workflowExecuteSpan.GetTagItem("service.metadata.Region"));
            var stepSpans = activities.Where(a => a.DisplayName == $"{nameof(MultiplyStep)}.Process").ToList();
            Assert.Equal(2, stepSpans.Count);
            Assert.All(stepSpans, s => Assert.Equal(workflowExecuteSpan.SpanId, s.ParentSpanId));
        }

        [Fact]
        public async Task BatchRunAsync_ProcessesAllBatchesAcrossParallelWorkflowInstances()
        {
            var processed = new ConcurrentBag<int>();

            Func<WorkflowBase<int, int>> factory = () => new CapturingWorkflow(processed);

            await factory.BatchRunAsync(GenerateAsync(25), batchSize: 6, parallelInstances: 3);

            Assert.Equal(25, processed.Count);
            Assert.Equal(Enumerable.Range(0, 25), processed.OrderBy(x => x));
        }

        private static async IAsyncEnumerable<int> GenerateAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await Task.Yield();
                yield return i;
            }
        }

        private sealed class CapturingWorkflow(ConcurrentBag<int> sink) : WorkflowBase<int, int>()
        {
            private ActionBlock<int> _capture = null!;

            protected override Task InstantiateStepsAsync(CancellationToken cancellationToken)
            {
                _capture = new ActionBlock<int>(async item =>
                {
                    sink.Add(item);
                    await Output.SendAsync(item, cancellationToken);
                });
                return Task.CompletedTask;
            }

            protected override void AddStepsToTracker() => Steps.Add(_capture);

            protected override void LinkSteps()
            {
                Input.LinkTo(_capture, new DataflowLinkOptions { PropagateCompletion = true });
            }

            protected override void OnStepsLinked()
            {
                _ = _capture.Completion.ContinueWith(t =>
                {
                    if (t.IsFaulted && t.Exception is not null)
                    {
                        ((IDataflowBlock)Output).Fault(t.Exception.GetBaseException());
                    }
                    else
                    {
                        Output.Complete();
                    }
                });
            }
        }
    }
}
