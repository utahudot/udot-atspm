#nullable enable

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;

    /// <summary>
    /// Provides OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/> and <see cref="System.Diagnostics.Metrics.Meter"/>
    /// instrumentation for <see cref="ProcessStepBase{TIn, TOut}"/> instances.
    /// </summary>
    public static class WorkflowStepTelemetry
    {
        /// <summary>
        /// The canonical instrumentation name for workflow steps (<c>Utah.Udot.Services.WorkflowSteps</c>).
        /// </summary>
        public const string InstrumentationName = $"{TelemetryConstants.RootPrefix}.WorkflowSteps";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.ActivitySource"/> used for workflow step trace spans.
        /// </summary>
        public static ActivitySource ActivitySource { get; } = new(InstrumentationName);

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for workflow step metrics.
        /// </summary>
        public static Meter Meter { get; } = new(InstrumentationName);

        /// <summary>
        /// Counts total items successfully processed by workflow steps.
        /// </summary>
        public static Counter<long> ItemsProcessed { get; } =
            Meter.CreateCounter<long>("step.items.processed", unit: "{item}", description: "Total number of items successfully processed by workflow steps.");

        /// <summary>
        /// Counts total item processing failures in workflow steps.
        /// </summary>
        public static Counter<long> ItemsFailed { get; } =
            Meter.CreateCounter<long>("step.items.failed", unit: "{item}", description: "Total number of items that failed processing in workflow steps.");

        /// <summary>
        /// Records step item processing durations in milliseconds.
        /// </summary>
        public static Histogram<double> DurationMs { get; } =
            Meter.CreateHistogram<double>("step.duration", unit: "ms", description: "Duration of workflow step item processing in milliseconds.");

        /// <summary>
        /// Starts a trace span for processing a single item in a step, optionally parenting it to an owning workflow's <see cref="ActivityContext"/>.
        /// </summary>
        /// <param name="stepName">The logical name of the step.</param>
        /// <param name="parentContext">Optional parent <see cref="ActivityContext"/> propagated across TPL Dataflow threads.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is sampling.</returns>
        public static Activity? StartProcessActivity(string stepName, ActivityContext parentContext = default)
        {
            var activity = parentContext != default
                ? ActivitySource.StartActivity($"{stepName}.Process", ActivityKind.Internal, parentContext)
                : ActivitySource.StartActivity($"{stepName}.Process", ActivityKind.Internal);

            activity?.SetTag("step.name", stepName);
            return activity;
        }

        /// <summary>
        /// Records successful item processing for a step.
        /// </summary>
        /// <param name="stepName">The logical name of the step.</param>
        /// <param name="elapsedMs">The processing duration in milliseconds.</param>
        /// <param name="itemCount">The number of items produced.</param>
        public static void RecordSuccess(string stepName, double elapsedMs, long itemCount = 1)
        {
            var tag = new KeyValuePair<string, object?>("step.name", stepName);
            ItemsProcessed.Add(itemCount, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records failed item processing for a step and marks the optional <see cref="Activity"/> as errored.
        /// </summary>
        /// <param name="stepName">The logical name of the step.</param>
        /// <param name="exception">The exception thrown while processing the item.</param>
        /// <param name="activity">The active span, if any.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string stepName, Exception exception, Activity? activity, double elapsedMs)
        {
            var tag = new KeyValuePair<string, object?>("step.name", stepName);
            ItemsFailed.Add(1, tag);
            DurationMs.Record(elapsedMs, tag);
            TelemetryConstants.MarkSpanFailed(activity, exception);
        }
    }
}
