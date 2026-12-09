#nullable enable

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;

    /// <summary>
    /// Provides OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/> and <see cref="System.Diagnostics.Metrics.Meter"/>
    /// instrumentation for standalone executable services.
    /// </summary>
    public static class ExecutableServiceTelemetry
    {
        /// <summary>
        /// The canonical instrumentation name for executable services (<c>Utah.Udot.Services.Executable</c>).
        /// </summary>
        public const string InstrumentationName = $"{TelemetryConstants.RootPrefix}.Executable";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.ActivitySource"/> used for executable service trace spans.
        /// </summary>
        public static ActivitySource ActivitySource { get; } = new(InstrumentationName);

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for executable service metrics.
        /// </summary>
        public static Meter Meter { get; } = new(InstrumentationName);

        /// <summary>
        /// Counts total completed executable service runs.
        /// </summary>
        public static Counter<long> Executions { get; } =
            Meter.CreateCounter<long>("executable.executions", unit: "{execution}", description: "Total number of executable service runs.");

        /// <summary>
        /// Counts total faulted executable service runs.
        /// </summary>
        public static Counter<long> Faults { get; } =
            Meter.CreateCounter<long>("executable.faults", unit: "{fault}", description: "Total number of faulted executable service runs.");

        /// <summary>
        /// Records executable service run durations in milliseconds.
        /// </summary>
        public static Histogram<double> DurationMs { get; } =
            Meter.CreateHistogram<double>("executable.duration", unit: "ms", description: "Duration of executable service runs in milliseconds.");

        /// <summary>
        /// Starts a trace span for an executable service operation.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is sampling.</returns>
        public static Activity? StartExecuteActivity(string serviceName)
        {
            var activity = ActivitySource.StartActivity($"{serviceName}.Execute", ActivityKind.Internal);
            activity?.SetTag("service.name", serviceName);
            return activity;
        }

        /// <summary>
        /// Records a successful executable service run.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="elapsedMs">The execution duration in milliseconds.</param>
        public static void RecordSuccess(string serviceName, double elapsedMs)
        {
            var tag = new KeyValuePair<string, object?>("service.name", serviceName);
            Executions.Add(1, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records a failed executable service run and marks the optional <see cref="Activity"/> as errored.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="exception">The exception thrown during execution.</param>
        /// <param name="activity">The active span, if any.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string serviceName, Exception exception, Activity? activity, double elapsedMs)
        {
            var tag = new KeyValuePair<string, object?>("service.name", serviceName);
            Faults.Add(1, tag);
            DurationMs.Record(elapsedMs, tag);
            TelemetryConstants.MarkSpanFailed(activity, exception);
        }
    }
}
