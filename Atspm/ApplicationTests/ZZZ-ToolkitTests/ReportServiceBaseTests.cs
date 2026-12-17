#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Services;
using Utah.Udot.Atspm.Toolkit.Common;
using Utah.Udot.Atspm.Toolkit.Metrics;
using Utah.Udot.Atspm.Toolkit.Tracing;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "ReportApi")]
    public class ReportServiceBaseTests
    {
        private sealed class SampleReportOptions
        {
            [Required]
            public string? LocationIdentifier { get; set; }
        }

        private sealed class SampleReportService : ReportServiceBase<SampleReportOptions, string>
        {
            public bool ShouldThrow { get; set; }

            public override Task<string> ExecuteAsync(
                SampleReportOptions parameter,
                IProgress<int>? progress = null,
                CancellationToken cancelToken = default)
            {
                progress?.Report(50);

                if (ShouldThrow)
                {
                    throw new InvalidOperationException("Report computation failed.");
                }

                progress?.Report(100);
                return Task.FromResult($"Report:{parameter.LocationIdentifier}");
            }
        }

        private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
        {
            public void Report(T value) => handler(value);
        }

        [Fact]
        public async Task ReportServiceBase_ValidatesOptionsAndEmitsMetricsTraceAndProgressViaIReportService()
        {
            var activities = new ConcurrentBag<Activity>();
            using var activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == ExecutableServiceTrace.DefaultSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Add(activity)
            };
            ActivitySource.AddActivityListener(activityListener);

            long executions = 0;
            long faults = 0;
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
                var isMatch = false;
                foreach (var tag in tags)
                {
                    if (tag.Key == "service.name" && Equals(tag.Value, nameof(SampleReportService)))
                    {
                        isMatch = true;
                    }
                }

                if (!isMatch)
                {
                    return;
                }

                if (instrument.Name == "executable.executions")
                {
                    Interlocked.Add(ref executions, measurement);
                }
                else if (instrument.Name == "executable.faults")
                {
                    Interlocked.Add(ref faults, measurement);
                }
            });
            meterListener.Start();

            await using var concrete = new SampleReportService();
            IReportService<SampleReportOptions, string> reportService = concrete;

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                reportService.ExecuteAsync(new SampleReportOptions { LocationIdentifier = null }, null, CancellationToken.None));

            var progressUpdates = new List<ServiceProgress>();
            var progress = new SynchronousProgress<ServiceProgress>(p => progressUpdates.Add(p));

            var result = await reportService.ExecuteAsync(
                new SampleReportOptions { LocationIdentifier = "1001" },
                progress,
                CancellationToken.None);

            Assert.Equal("Report:1001", result);
            Assert.Equal(1, executions);
            Assert.Contains(progressUpdates, p => p.PercentComplete == 50);
            Assert.Contains(progressUpdates, p => p.PercentComplete == 100);
            Assert.Contains(activities, a =>
                a.DisplayName == $"{nameof(SampleReportService)}.Execute"
                && Equals(a.GetTagItem("service.name"), nameof(SampleReportService)));

            concrete.ShouldThrow = true;
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                reportService.ExecuteAsync(new SampleReportOptions { LocationIdentifier = "1001" }, null, CancellationToken.None));

            Assert.Equal(1, faults);
        }
    }
}
