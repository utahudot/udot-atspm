#nullable enable

using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Workflows
{
    /// <summary>
    /// Configuration options for <see cref="WorkflowBase{TIn, TOut}"/> instances.
    /// </summary>
    public class WorkflowOptions
    {
        /// <summary>
        /// Gets or sets the <see cref="DataflowBlockOptions"/> applied to the workflow's <c>Input</c> and <c>Output</c> buffers.
        /// </summary>
        public DataflowBlockOptions BlockOptions { get; init; } = new();

        /// <summary>
        /// Gets or sets a value indicating whether <c>ExecuteAsync</c> automatically initializes (or reinitializes after a completed run) the workflow.
        /// Defaults to <see langword="true"/>.
        /// </summary>
        public bool AutoInitialize { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether individual items processed by steps emit OpenTelemetry <see cref="System.Diagnostics.Activity"/> spans.
        /// Defaults to <see langword="false"/> to avoid high-cardinality trace overhead in high-throughput pipelines.
        /// </summary>
        public bool EnablePerItemTracing { get; init; }

        /// <summary>
        /// Gets or sets an optional default progress reporter for coarse-grained workflow lifecycle notifications.
        /// </summary>
        public IProgress<WorkflowProgress>? Progress { get; init; }
    }
}
