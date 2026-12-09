#nullable enable

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;

    /// <summary>
    /// Provides OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/> and <see cref="System.Diagnostics.Metrics.Meter"/>
    /// instrumentation for <see cref="WorkflowBase{TIn, TOut}"/> instances.
    /// </summary>
    public static class WorkflowTelemetry
    {
        /// <summary>
        /// The canonical instrumentation name for workflows (<c>Utah.Udot.Services.Workflows</c>).
        /// </summary>
        public const string InstrumentationName = $"{TelemetryConstants.RootPrefix}.Workflows";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.ActivitySource"/> used for workflow trace spans.
        /// </summary>
        public static ActivitySource ActivitySource { get; } = new(InstrumentationName);

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for workflow metrics.
        /// </summary>
        public static Meter Meter { get; } = new(InstrumentationName);

        /// <summary>
        /// Counts total completed workflow runs.
        /// </summary>
        public static Counter<long> Executions { get; } =
            Meter.CreateCounter<long>("workflow.executions", unit: "{execution}", description: "Total number of workflow runs.");

        /// <summary>
        /// Counts total faulted workflow runs.
        /// </summary>
        public static Counter<long> Faults { get; } =
            Meter.CreateCounter<long>("workflow.faults", unit: "{fault}", description: "Total number of faulted workflow runs.");

        /// <summary>
        /// Counts total output items yielded by workflows.
        /// </summary>
        public static Counter<long> ItemsOutput { get; } =
            Meter.CreateCounter<long>("workflow.items.output", unit: "{item}", description: "Total number of output items yielded by workflows.");

        /// <summary>
        /// Records workflow execution durations in milliseconds.
        /// </summary>
        public static Histogram<double> DurationMs { get; } =
            Meter.CreateHistogram<double>("workflow.duration", unit: "ms", description: "Duration of workflow executions in milliseconds.");

        /// <summary>
        /// Starts a trace span for a workflow lifecycle operation such as <c>Initialize</c> or <c>Execute</c>.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="operation">The operation name (for example <c>Initialize</c> or <c>Execute</c>).</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is sampling.</returns>
        public static Activity? StartActivity(string workflowName, string operation)
        {
            var activity = ActivitySource.StartActivity($"{workflowName}.{operation}", ActivityKind.Internal);
            activity?.SetTag("workflow.name", workflowName);
            return activity;
        }

        /// <summary>
        /// Records a successful workflow execution.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="elapsedMs">The execution duration in milliseconds.</param>
        /// <param name="itemsOutput">The total number of output items yielded.</param>
        public static void RecordSuccess(string workflowName, double elapsedMs, long itemsOutput)
        {
            var tag = new KeyValuePair<string, object?>("workflow.name", workflowName);
            Executions.Add(1, tag);
            ItemsOutput.Add(itemsOutput, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records a failed workflow execution and marks the optional <see cref="Activity"/> as errored.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="exception">The exception thrown during execution.</param>
        /// <param name="activity">The active span, if any.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string workflowName, Exception exception, Activity? activity, double elapsedMs)
        {
            var tag = new KeyValuePair<string, object?>("workflow.name", workflowName);
            Faults.Add(1, tag);
            DurationMs.Record(elapsedMs, tag);
            TelemetryConstants.MarkSpanFailed(activity, exception);
        }
    }
}
