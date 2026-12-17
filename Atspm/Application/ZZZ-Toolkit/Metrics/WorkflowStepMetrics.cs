#nullable enable

using Microsoft.Extensions.Diagnostics.Metrics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Toolkit.Metrics
{
    /// <summary>
    /// Tag dimensions for workflow step metrics.
    /// </summary>
    public readonly struct WorkflowStepTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowStepTag"/> struct.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        public WorkflowStepTag(string stepName)
        {
            StepName = stepName;
        }

        /// <summary>
        /// Gets the logical name of the workflow step.
        /// </summary>
        [TagName("workflowstep.name")]
        public string StepName { get; }
    }

    /// <summary>
    /// Tag dimensions for faulted workflow step metrics.
    /// </summary>
    public readonly struct WorkflowStepFaultTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowStepFaultTag"/> struct.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        /// <param name="exceptionType">The type name of the exception that caused the failure.</param>
        public WorkflowStepFaultTag(string stepName, string exceptionType)
        {
            StepName = stepName;
            ExceptionType = exceptionType;
        }

        /// <summary>
        /// Gets the logical name of the workflow step.
        /// </summary>
        [TagName("workflowstep.name")]
        public string StepName { get; }

        /// <summary>
        /// Gets the type name of the exception that caused the failure.
        /// </summary>
        [TagName("exception.type")]
        public string ExceptionType { get; }
    }

    /// <summary>
    /// Provides source-generated OpenTelemetry-compatible metrics for workflow process steps.
    /// </summary>
    public static partial class WorkflowStepMetrics
    {
        /// <summary>
        /// Gets the meter name for workflow step metrics.
        /// </summary>
        public const string MeterName = "Utah.Udot.Atspm.Toolkit.WorkflowSteps";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for workflow step metrics.
        /// </summary>
        public static Meter Meter { get; } = new(MeterName);

        private static readonly WorkflowStepItemsProcessedCounter ItemsProcessed = CreateItemsProcessedCounter(Meter);
        private static readonly WorkflowStepItemsFailedCounter ItemsFailed = CreateItemsFailedCounter(Meter);
        private static readonly WorkflowStepHandledErrorsCounter HandledErrors = CreateHandledErrorsCounter(Meter);
        private static readonly WorkflowStepDurationHistogram DurationMs = CreateDurationHistogram(Meter);

        [Counter<long>(typeof(WorkflowStepTag), Name = "workflowstep.items.processed")]
        internal static partial WorkflowStepItemsProcessedCounter CreateItemsProcessedCounter(Meter meter);

        [Counter<long>(typeof(WorkflowStepFaultTag), Name = "workflowstep.items.failed")]
        internal static partial WorkflowStepItemsFailedCounter CreateItemsFailedCounter(Meter meter);

        [Counter<long>(typeof(WorkflowStepFaultTag), Name = "workflowstep.items.handled_errors")]
        internal static partial WorkflowStepHandledErrorsCounter CreateHandledErrorsCounter(Meter meter);

        [Histogram<double>(typeof(WorkflowStepTag), Name = "workflowstep.duration")]
        internal static partial WorkflowStepDurationHistogram CreateDurationHistogram(Meter meter);

        /// <summary>
        /// Records successful item processing for a workflow step.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        /// <param name="elapsedMs">The processing duration in milliseconds.</param>
        /// <param name="itemCount">The number of items produced.</param>
        public static void RecordSuccess(string stepName, double elapsedMs, long itemCount = 1)
        {
            var tag = new WorkflowStepTag(stepName);
            ItemsProcessed.Add(itemCount, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records failed item processing for a workflow step.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        /// <param name="exception">The exception thrown while processing the item.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string stepName, Exception exception, double elapsedMs)
        {
            ItemsFailed.Add(1, new WorkflowStepFaultTag(stepName, exception.GetType().Name));
            DurationMs.Record(elapsedMs, new WorkflowStepTag(stepName));
        }

        /// <summary>
        /// Records a non-fatal handled error caught during workflow step item processing without faulting the step.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        /// <param name="exception">The non-fatal exception that was handled.</param>
        public static void RecordHandledError(string stepName, Exception exception)
        {
            HandledErrors.Add(1, new WorkflowStepFaultTag(stepName, exception.GetType().Name));
        }
    }
}
