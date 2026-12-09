#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Defines the common contract implemented by all service, step, and workflow progress payloads so generic
    /// infrastructure (CLI, SignalR, Webhooks, Apprise) can consume any progress update via <see cref="IProgress{T}"/> contravariance.
    /// </summary>
    public interface IServiceProgress
    {
        /// <summary>
        /// Gets the name of the service, step, or workflow that emitted this progress update.
        /// </summary>
        string SourceName { get; }

        /// <summary>
        /// Gets a short lifecycle status label such as Started, Running, Completed, or Faulted.
        /// </summary>
        string Status { get; }

        /// <summary>
        /// Gets the elapsed duration since execution started.
        /// </summary>
        TimeSpan Elapsed { get; }

        /// <summary>
        /// Gets an optional human-readable progress message.
        /// </summary>
        string? Message { get; }
    }

    /// <summary>
    /// Represents a progress notification emitted by a standalone executable service.
    /// </summary>
    /// <param name="SourceName">The logical name of the executing service.</param>
    /// <param name="Status">A short lifecycle status label such as Started, Running, Completed, or Faulted.</param>
    /// <param name="Elapsed">The elapsed time since execution started.</param>
    /// <param name="PercentComplete">An optional completion percentage between 0 and 100.</param>
    /// <param name="Message">An optional human-readable progress message.</param>
    /// <param name="Data">Optional service-specific key/value metadata.</param>
    public sealed record ServiceProgress(
        string SourceName,
        string Status,
        TimeSpan Elapsed,
        double? PercentComplete = null,
        string? Message = null,
        IReadOnlyDictionary<string, object>? Data = null) : IServiceProgress;

    /// <summary>
    /// Represents item-level execution progress emitted by a workflow process step.
    /// </summary>
    /// <param name="SourceName">The logical name of the process step.</param>
    /// <param name="Status">A short lifecycle status label such as Running, Completed, or Faulted.</param>
    /// <param name="Elapsed">The elapsed time for the step or item.</param>
    /// <param name="ItemsProcessed">The total number of items attempted by this step.</param>
    /// <param name="ItemsPassed">The number of items that succeeded.</param>
    /// <param name="ItemsFailed">The number of items that failed.</param>
    /// <param name="Message">An optional human-readable progress message.</param>
    public sealed record WorkflowStepProgress(
        string SourceName,
        string Status,
        TimeSpan Elapsed,
        long ItemsProcessed,
        long ItemsPassed,
        long ItemsFailed,
        string? Message = null) : IServiceProgress;

    /// <summary>
    /// Represents a summary progress notification emitted by a workflow, optionally including per-step progress summaries.
    /// </summary>
    /// <param name="SourceName">The logical name of the executing workflow.</param>
    /// <param name="Status">A short lifecycle status label such as Started, Running, Completed, or Faulted.</param>
    /// <param name="Elapsed">The elapsed time since workflow execution started.</param>
    /// <param name="ItemsOutput">The total number of output items yielded by the workflow so far.</param>
    /// <param name="StepProgresses">Optional per-step progress summaries collected from tracked steps.</param>
    /// <param name="Message">An optional human-readable progress message.</param>
    public sealed record WorkflowProgress(
        string SourceName,
        string Status,
        TimeSpan Elapsed,
        long ItemsOutput,
        IReadOnlyList<WorkflowStepProgress>? StepProgresses = null,
        string? Message = null) : IServiceProgress;

    /// <summary>
    /// Fans out progress notifications to multiple <see cref="IProgress{T}"/> subscribers (for example CLI, SignalR, and Webhooks simultaneously).
    /// </summary>
    /// <typeparam name="T">The progress payload type.</typeparam>
    public sealed class CompositeProgress<T> : IProgress<T>
    {
        private readonly IReadOnlyList<IProgress<T>> _reporters;

        /// <summary>
        /// Initializes a new instance of the <see cref="CompositeProgress{T}"/> class.
        /// </summary>
        /// <param name="reporters">The downstream progress reporters to notify.</param>
        public CompositeProgress(params IProgress<T>[] reporters)
            : this((IEnumerable<IProgress<T>>)reporters)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CompositeProgress{T}"/> class.
        /// </summary>
        /// <param name="reporters">The downstream progress reporters to notify.</param>
        public CompositeProgress(IEnumerable<IProgress<T>> reporters)
        {
            ArgumentNullException.ThrowIfNull(reporters);
            _reporters = reporters.Where(r => r is not null).ToList();
        }

        /// <inheritdoc/>
        public void Report(T value)
        {
            foreach (var reporter in _reporters)
            {
                reporter.Report(value);
            }
        }
    }
}
