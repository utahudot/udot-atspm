#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Runtime.CompilerServices;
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
    public class ProcessStepTests
    {
        private sealed class DoubleTransformStep(ExecutionDataflowBlockOptions? options = null, bool enablePerItemTracing = false)
            : TransformProcessStepBase<int, int>(options, enablePerItemTracing)
        {
            public bool ShouldThrow { get; set; }

            protected override Task<int> ProcessAsync(int input, CancellationToken cancellationToken = default)
            {
                if (ShouldThrow)
                {
                    throw new InvalidOperationException("Transform failure");
                }

                return Task.FromResult(input * 2);
            }
        }

        private sealed class ExpandManyStep(ExecutionDataflowBlockOptions? options = null)
            : TransformManyProcessStepBase<int, int>(options)
        {
            protected override Task<IEnumerable<int>> ProcessAsync(int input, CancellationToken cancellationToken = default)
                => Task.FromResult(Enumerable.Range(1, input));
        }

        private sealed class AsyncStreamStep(ExecutionDataflowBlockOptions? options = null)
            : TransformManyProcessStepBaseAsync<int, int>(options)
        {
            public int? ThrowOnValue { get; set; }

            protected override async IAsyncEnumerable<int> ProcessAsync(int input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                for (var i = 1; i <= input; i++)
                {
                    await Task.Yield();
                    if (ThrowOnValue == i)
                    {
                        throw new InvalidOperationException($"Stream failure at {i}");
                    }

                    yield return i;
                }
            }
        }

        private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
        {
            public void Report(T value) => handler(value);
        }

        [Fact]
        public async Task TransformProcessStepBase_SupportsStandaloneExecuteAsyncAndDataflowExecution()
        {
            var step = new DoubleTransformStep();
            var stepProgress = new List<WorkflowStepProgress>();
            var reporter = new SynchronousProgress<WorkflowStepProgress>(p => stepProgress.Add(p));

            Assert.Equal(12, await step.ExecuteAsync(6, reporter));

            await step.SendAsync(3);
            await step.SendAsync(4);
            step.Complete();

            var output = new List<int>();
            while (await step.OutputAvailableAsync())
            {
                output.Add(await step.ReceiveAsync());
            }

            await step.Completion;
            Assert.Equal([6, 8], output);
            Assert.Equal(3, step.ItemsProcessed);
            Assert.Equal(3, step.ItemsPassed);
            Assert.Equal(0, step.ItemsFailed);
            Assert.Single(stepProgress);
            Assert.Equal(1, stepProgress[0].ItemsPassed);
        }

        [Fact]
        public async Task TransformManyProcessStepBase_SupportsStandaloneExecuteAsync()
        {
            var step = new ExpandManyStep();

            var results = (await step.ExecuteAsync(3)).ToList();

            Assert.Equal([1, 2, 3], results);
            Assert.Equal(1, step.ItemsPassed);
        }

        [Fact]
        public async Task TransformManyProcessStepBaseAsync_PropagatesExceptionsWithoutSwallowing()
        {
            var step = new AsyncStreamStep { ThrowOnValue = 2 };

            var received = new List<int>();
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await foreach (var item in step.ExecuteAsync(4))
                {
                    received.Add(item);
                }
            });

            Assert.Equal("Stream failure at 2", ex.Message);
            Assert.Equal([1], received);
            Assert.Equal(1, step.ItemsFailed);
        }

        [Fact]
        public async Task ProcessStepBase_EmitsWorkflowStepTelemetryMetricsAndOptionalActivitySpans()
        {
            var activities = new ConcurrentBag<Activity>();
            using var activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == WorkflowStepTrace.DefaultSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Add(activity)
            };
            ActivitySource.AddActivityListener(activityListener);

            long processedCount = 0;
            long failedCount = 0;
            string? failedExceptionType = null;
            using var meterListener = new MeterListener();
            meterListener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == WorkflowStepMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
            {
                var isMatch = false;
                string? exceptionType = null;
                foreach (var tag in tags)
                {
                    if (tag.Key == "workflowstep.name" && Equals(tag.Value, nameof(DoubleTransformStep)))
                    {
                        isMatch = true;
                    }

                    if (tag.Key == "exception.type")
                    {
                        exceptionType = tag.Value?.ToString();
                    }
                }

                if (!isMatch)
                {
                    return;
                }

                if (instrument.Name == "workflowstep.items.processed")
                {
                    Interlocked.Add(ref processedCount, measurement);
                }
                else if (instrument.Name == "workflowstep.items.failed")
                {
                    Interlocked.Add(ref failedCount, measurement);
                    failedExceptionType = exceptionType;
                }
            });
            meterListener.Start();

            var step = new DoubleTransformStep(enablePerItemTracing: true);
            Assert.Equal(10, await step.ExecuteAsync(5));

            step.ShouldThrow = true;
            await Assert.ThrowsAsync<InvalidOperationException>(() => step.ExecuteAsync(5));

            Assert.True(processedCount >= 1);
            Assert.True(failedCount >= 1);
            Assert.Equal(nameof(InvalidOperationException), failedExceptionType);
            Assert.Equal(1, step.ItemsPassed);
            Assert.Equal(1, step.ItemsFailed);
            Assert.Contains(activities, a =>
                a.DisplayName == $"{nameof(DoubleTransformStep)}.Process"
                && Equals(a.GetTagItem("workflowstep.name"), nameof(DoubleTransformStep))
                && a.Status == ActivityStatusCode.Error);
        }

        private sealed class ResilientDownloadStep(bool enablePerItemTracing = false)
            : TransformManyProcessStepBaseAsync<int, int>(enablePerItemTracing: enablePerItemTracing)
        {
            protected override async IAsyncEnumerable<int> ProcessAsync(
                int input,
                [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                await Task.Yield();

                if (input == 2)
                {
                    RecordHandledError(new TimeoutException("FTP timed out"), $"Controller 100{input}");
                    yield break;
                }

                yield return input * 10;
            }
        }

        [Fact]
        public async Task ProcessStepBase_RecordHandledError_RecordsMetricEventAndCountsFailedWithoutFaultingBlock()
        {
            var activities = new ConcurrentBag<Activity>();
            using var activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == WorkflowStepTrace.DefaultSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Add(activity)
            };
            ActivitySource.AddActivityListener(activityListener);

            long handledErrors = 0;
            long fatalFailures = 0;
            string? handledExceptionType = null;
            using var meterListener = new MeterListener();
            meterListener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == WorkflowStepMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
            {
                var isMatch = false;
                string? exceptionType = null;
                foreach (var tag in tags)
                {
                    if (tag.Key == "workflowstep.name" && Equals(tag.Value, nameof(ResilientDownloadStep)))
                    {
                        isMatch = true;
                    }

                    if (tag.Key == "exception.type")
                    {
                        exceptionType = tag.Value?.ToString();
                    }
                }

                if (!isMatch)
                {
                    return;
                }

                if (instrument.Name == "workflowstep.items.handled_errors")
                {
                    Interlocked.Add(ref handledErrors, measurement);
                    handledExceptionType = exceptionType;
                }
                else if (instrument.Name == "workflowstep.items.failed")
                {
                    Interlocked.Add(ref fatalFailures, measurement);
                }
            });
            meterListener.Start();

            var progressUpdates = new List<WorkflowStepProgress>();
            var step = new ResilientDownloadStep(enablePerItemTracing: true)
            {
                Progress = new SynchronousProgress<WorkflowStepProgress>(p => progressUpdates.Add(p))
            };

            var outputBuffer = new BufferBlock<int>();
            step.LinkTo(outputBuffer, new DataflowLinkOptions { PropagateCompletion = true });

            await step.SendAsync(1);
            await step.SendAsync(2);
            await step.SendAsync(3);
            step.Complete();

            var outputs = new List<int>();
            await foreach (var item in outputBuffer.ReceiveAllAsync())
            {
                outputs.Add(item);
            }

            await step.Completion;

            Assert.Equal([10, 30], outputs);
            Assert.True(step.Completion.IsCompletedSuccessfully);
            Assert.Equal(3, step.ItemsProcessed);
            Assert.Equal(2, step.ItemsPassed);
            Assert.Equal(1, step.ItemsFailed);
            Assert.Equal(1, handledErrors);
            Assert.Equal(0, fatalFailures);
            Assert.Equal(nameof(TimeoutException), handledExceptionType);
            Assert.Contains(progressUpdates, p => p.Status == "Running" && p.Message != null && p.Message.Contains("Controller 1002"));
            Assert.Contains(activities, a =>
                a.DisplayName == $"{nameof(ResilientDownloadStep)}.Process"
                && a.Status != ActivityStatusCode.Error
                && a.Events.Any(e => e.Name == "exception" && e.Tags.Any(t => t.Key == "error.details" && Equals(t.Value, "Controller 1002"))));
        }
    }
}
