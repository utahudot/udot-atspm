#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.Tracing
{
    /// <summary>
    /// Provides strongly-typed trace spans for workflow lifecycle and execution operations.
    /// </summary>
    public class WorkflowTrace : TraceSourceBase
    {
        /// <summary>
        /// The default instrumentation source name for workflow traces.
        /// </summary>
        public const string DefaultSourceName = "Utah.Udot.Atspm.Toolkit.Workflows";

        /// <summary>
        /// Gets the default shared <see cref="WorkflowTrace"/> instance.
        /// </summary>
        public static WorkflowTrace Default { get; } = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowTrace"/> class.
        /// </summary>
        /// <param name="sourceName">The instrumentation source name.</param>
        /// <param name="version">Optional semantic version of the instrumentation source.</param>
        public WorkflowTrace(string sourceName = DefaultSourceName, string? version = null)
            : base(sourceName, version)
        {
        }

        /// <summary>
        /// Starts a trace span for a workflow operation and attaches service metadata tags.
        /// </summary>
        /// <param name="workflowName">The logical name of the workflow.</param>
        /// <param name="operation">The operation name (for example <c>Initialize</c> or <c>Execute</c>).</param>
        /// <param name="metadata">Optional service metadata to attach as span tags.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is subscribed.</returns>
        public Activity? StartOperation(string workflowName, string operation, IReadOnlyDictionary<string, object>? metadata = null)
        {
            var activity = StartSpan($"{workflowName}.{operation}", ActivityKind.Internal, metadata: metadata);
            activity?.SetTag("workflow.name", workflowName);
            return activity;
        }
    }
}
