#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.Tracing
{
    /// <summary>
    /// Provides strongly-typed trace spans for workflow process step item executions.
    /// </summary>
    public class WorkflowStepTrace : TraceSourceBase
    {
        /// <summary>
        /// The default instrumentation source name for workflow step traces.
        /// </summary>
        public const string DefaultSourceName = "Utah.Udot.Atspm.Toolkit.WorkflowSteps";

        /// <summary>
        /// Gets the default shared <see cref="WorkflowStepTrace"/> instance.
        /// </summary>
        public static WorkflowStepTrace Default { get; } = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowStepTrace"/> class.
        /// </summary>
        /// <param name="sourceName">The instrumentation source name.</param>
        /// <param name="version">Optional semantic version of the instrumentation source.</param>
        public WorkflowStepTrace(string sourceName = DefaultSourceName, string? version = null)
            : base(sourceName, version)
        {
        }

        /// <summary>
        /// Starts a trace span for processing a single item in a workflow step, optionally parented to an owning workflow's <see cref="ActivityContext"/>.
        /// </summary>
        /// <param name="stepName">The logical name of the workflow step.</param>
        /// <param name="parentContext">Optional parent <see cref="ActivityContext"/> propagated across TPL Dataflow threads.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is subscribed.</returns>
        public Activity? StartProcess(string stepName, ActivityContext parentContext = default)
        {
            var activity = StartSpan($"{stepName}.Process", ActivityKind.Internal, parentContext);
            activity?.SetTag("workflowstep.name", stepName);
            return activity;
        }
    }
}
