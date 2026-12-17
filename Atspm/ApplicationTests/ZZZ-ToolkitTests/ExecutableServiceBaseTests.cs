#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Toolkit.BaseClasses;
using Utah.Udot.Atspm.Toolkit.Common;
using Utah.Udot.Atspm.Toolkit.Metrics;
using Utah.Udot.Atspm.Toolkit.Tracing;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class ExecutableServiceBaseTests
    {
        private sealed class DoubleService(bool autoInitialize = true, string name = "DoubleService")
            : ExecutableServiceBase<int, int>(name, autoInitialize)
        {
            public int InitCount { get; private set; }

            public void AddMetadata(string key, object value) => SetMetadata(key, value);

            protected override Task OnInitializeAsync(CancellationToken cancellationToken)
            {
                InitCount++;
                return Task.CompletedTask;
            }

            public override bool CanExecute(int input) => base.CanExecute(input) && input >= 0;

            protected override Task<int> ProcessAsync(int input, IProgress<ServiceProgress>? progress, CancellationToken cancellationToken)
            {
                progress?.Report(new ServiceProgress(Name, "Running", TimeSpan.Zero, PercentComplete: 50, Message: $"Doubling {input}"));
                return Task.FromResult(input * 2);
            }

            protected override int FallbackResult(int input) => -1;
        }

        private sealed record CustomReportProgress(string SourceName, string Status, TimeSpan Elapsed, int RowsLoaded, string? Message = null)
            : IServiceProgress;

        private sealed class CustomProgressReportService()
            : ExecutableServiceBase<int, string, CustomReportProgress>("CustomReport")
        {
            protected override CustomReportProgress CreateStartedProgress(int input)
                => new(Name, "Started", TimeSpan.Zero, 0);

            protected override CustomReportProgress CreateCompletedProgress(int input, string output, TimeSpan elapsed)
                => new(Name, "Completed", elapsed, input, output);

            protected override Task<string> ProcessAsync(int input, IProgress<CustomReportProgress>? progress, CancellationToken cancellationToken)
                => Task.FromResult($"Loaded {input} rows");
        }

        private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
        {
            public void Report(T value) => handler(value);
        }

        [Fact]
        public async Task ExecuteAsync_AutoInitializesOnce_WhenAutoInitializeIsTrue()
        {
            await using var service = new DoubleService(autoInitialize: true);

            var first = await service.ExecuteAsync(5);
            var second = await service.ExecuteAsync(7);

            Assert.Equal(10, first);
            Assert.Equal(14, second);
            Assert.Equal(1, service.InitCount);
        }

        [Fact]
        public async Task ExecuteAsync_ThrowsInvalidOperationException_WhenAutoInitializeIsFalseAndNotInitialized()
        {
            await using var service = new DoubleService(autoInitialize: false);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteAsync(5));

            await service.InitializeAsync();
            Assert.Equal(10, await service.ExecuteAsync(5));
        }

        [Fact]
        public async Task ExecuteAsync_RespectsExecutionTypePolicies()
        {
            await using var service = new DoubleService(autoInitialize: true);

            Assert.Equal(0, await service.ExecuteAsync(-3, ExecutionType.Conditional));
            Assert.Equal(-1, await service.ExecuteAsync(-3, ExecutionType.Fallback));
            Assert.Equal(-6, await service.ExecuteAsync(-3, ExecutionType.Force));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteAsync(-3, ExecutionType.Require));
        }

        [Fact]
        public async Task ExecuteAsync_ReportsServiceProgressAndSupportsContravariantGenericSinkAndCompositeProgress()
        {
            var sinkA = new List<IServiceProgress>();
            var sinkB = new List<IServiceProgress>();
            IProgress<IServiceProgress> composite = new CompositeProgress<IServiceProgress>(
                new SynchronousProgress<IServiceProgress>(p => sinkA.Add(p)),
                new SynchronousProgress<IServiceProgress>(p => sinkB.Add(p)));

            await using var standardService = new DoubleService(autoInitialize: true);
            await using var customService = new CustomProgressReportService();

            var doubled = await standardService.ExecuteAsync(4, composite);
            var report = await customService.ExecuteAsync(42, composite);

            Assert.Equal(8, doubled);
            Assert.Equal("Loaded 42 rows", report);
            Assert.Equal(5, sinkA.Count);
            Assert.Equal(5, sinkB.Count);
            Assert.Equal(["Started", "Running", "Completed", "Started", "Completed"], sinkA.ConvertAll(p => p.Status));
            Assert.IsType<CustomReportProgress>(sinkA[4]);
            Assert.Equal(42, ((CustomReportProgress)sinkA[4]).RowsLoaded);
        }

        [Fact]
        public async Task ExecuteAsync_EmitsExecutableServiceTelemetrySpanAndMetric()
        {
            const string uniqueName = "TelemetryExecutableService";
            var activities = new ConcurrentBag<Activity>();
            using var activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == ExecutableServiceTrace.DefaultSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Add(activity)
            };
            ActivitySource.AddActivityListener(activityListener);

            long executions = 0;
            using var meterListener = new MeterListener();
            meterListener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == ExecutableServiceMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
            {
                if (instrument.Name != "executable.executions")
                {
                    return;
                }

                foreach (var tag in tags)
                {
                    if (tag.Key == "service.name" && Equals(tag.Value, uniqueName))
                    {
                        Interlocked.Add(ref executions, measurement);
                    }
                }
            });
            meterListener.Start();

            await using var service = new DoubleService(autoInitialize: true, name: uniqueName);
            service.AddMetadata("Category", "Reports");
            var result = await service.ExecuteAsync(9);

            Assert.Equal(18, result);
            Assert.Equal(1, executions);
            Assert.Contains(activities, a =>
                a.DisplayName == $"{uniqueName}.Execute"
                && Equals(a.GetTagItem("service.name"), uniqueName)
                && Equals(a.GetTagItem("service.metadata.Category"), "Reports"));
        }
    }
}
