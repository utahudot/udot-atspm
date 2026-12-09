#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Represents diagnostic status information for a single dataflow block within a workflow.
    /// </summary>
    /// <param name="Name">The logical name of the step or block.</param>
    /// <param name="BlockType">The concrete CLR type name of the dataflow block.</param>
    /// <param name="Status">The current <see cref="TaskStatus"/> of the block's completion task.</param>
    /// <param name="Exception">The fault exception if the block faulted; otherwise <see langword="null"/>.</param>
    public sealed record WorkflowStepStatus(
        string Name,
        string BlockType,
        TaskStatus Status,
        Exception? Exception);
}
