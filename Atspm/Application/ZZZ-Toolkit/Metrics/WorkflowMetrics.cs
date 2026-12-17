#nullable enable

using Microsoft.Extensions.Diagnostics.Metrics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Toolkit.Metrics
{
    /// <summary>
    /// Tag dimensions for workflow metrics.
    /// </summary>
    public readonly struct WorkflowTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowTag"/> struct.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        public WorkflowTag(string workflowName)
        {
            WorkflowName = workflowName;
        }

        /// <summary>
        /// Gets the logical name of the workflow.
        /// </summary>
        [TagName("workflow.name")]
        public string WorkflowName { get; }
    }

    /// <summary>
    /// Tag dimensions for faulted workflow metrics.
    /// </summary>
    public readonly struct WorkflowFaultTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowFaultTag"/> struct.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="exceptionType">The type name of the exception that caused the fault.</param>
        public WorkflowFaultTag(string workflowName, string exceptionType)
        {
            WorkflowName = workflowName;
            ExceptionType = exceptionType;
        }

        /// <summary>
        /// Gets the logical name of the workflow.
        /// </summary>
        [TagName("workflow.name")]
        public string WorkflowName { get; }

        /// <summary>
        /// Gets the type name of the exception that caused the fault.
        /// </summary>
        [TagName("exception.type")]
        public string ExceptionType { get; }
    }

    /// <summary>
    /// Provides source-generated OpenTelemetry-compatible metrics for workflow executions.
    /// </summary>
    public static partial class WorkflowMetrics
    {
        /// <summary>
        /// Gets the meter name for workflow metrics.
        /// </summary>
        public const string MeterName = "Utah.Udot.Atspm.Toolkit.Workflows";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for workflow metrics.
        /// </summary>
        public static Meter Meter { get; } = new(MeterName);

        /// <summary>
        /// Tracks the number of currently executing workflow instances.
        /// </summary>
        public static UpDownCounter<long> ActiveWorkflows { get; } =
            Meter.CreateUpDownCounter<long>("workflow.active", unit: "{workflow}", description: "Number of currently executing workflow instances.");

        private static readonly WorkflowExecutionsCounter Executions = CreateExecutionsCounter(Meter);
        private static readonly WorkflowFaultsCounter Faults = CreateFaultsCounter(Meter);
        private static readonly WorkflowItemsOutputCounter ItemsOutput = CreateItemsOutputCounter(Meter);
        private static readonly WorkflowDurationHistogram DurationMs = CreateDurationHistogram(Meter);

        [Counter<long>(typeof(WorkflowTag), Name = "workflow.executions")]
        internal static partial WorkflowExecutionsCounter CreateExecutionsCounter(Meter meter);

        [Counter<long>(typeof(WorkflowFaultTag), Name = "workflow.faults")]
        internal static partial WorkflowFaultsCounter CreateFaultsCounter(Meter meter);

        [Counter<long>(typeof(WorkflowTag), Name = "workflow.items.output")]
        internal static partial WorkflowItemsOutputCounter CreateItemsOutputCounter(Meter meter);

        [Histogram<double>(typeof(WorkflowTag), Name = "workflow.duration")]
        internal static partial WorkflowDurationHistogram CreateDurationHistogram(Meter meter);

        /// <summary>
        /// Increments the active workflow count for the specified workflow.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        public static void IncrementActive(string workflowName)
            => ActiveWorkflows.Add(1, new KeyValuePair<string, object?>("workflow.name", workflowName));

        /// <summary>
        /// Decrements the active workflow count for the specified workflow.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        public static void DecrementActive(string workflowName)
            => ActiveWorkflows.Add(-1, new KeyValuePair<string, object?>("workflow.name", workflowName));

        /// <summary>
        /// Records a successful workflow execution.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="elapsedMs">The execution duration in milliseconds.</param>
        /// <param name="itemsOutput">The total number of output items yielded.</param>
        public static void RecordSuccess(string workflowName, double elapsedMs, long itemsOutput)
        {
            var tag = new WorkflowTag(workflowName);
            Executions.Add(1, tag);
            ItemsOutput.Add(itemsOutput, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records a failed workflow execution.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="exception">The exception thrown during execution.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string workflowName, Exception exception, double elapsedMs)
        {
            Faults.Add(1, new WorkflowFaultTag(workflowName, exception.GetType().Name));
            DurationMs.Record(elapsedMs, new WorkflowTag(workflowName));
        }
    }
}
