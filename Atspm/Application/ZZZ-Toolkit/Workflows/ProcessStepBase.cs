#nullable enable

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Metrics;
    using Utah.Udot.Atspm.Toolkit.Tracing;

    /// <summary>
    /// Exposes diagnostic telemetry parenting and progress summary capabilities for workflow process steps.
    /// </summary>
    public interface IWorkflowStepDiagnostics
    {
        /// <summary>
        /// Gets the logical name of the workflow step.
        /// </summary>
        string StepName { get; }

        /// <summary>
        /// Gets or sets the parent <see cref="ActivityContext"/> propagated from an owning workflow across TPL Dataflow threads.
        /// </summary>
        ActivityContext ParentActivityContext { get; set; }

        /// <summary>
        /// Captures a point-in-time <see cref="WorkflowStepProgress"/> summary for this step.
        /// </summary>
        /// <param name="elapsed">The elapsed workflow duration.</param>
        /// <returns>A <see cref="WorkflowStepProgress"/> snapshot.</returns>
        WorkflowStepProgress GetStepProgress(TimeSpan elapsed);
    }

    /// <summary>
    /// Base class for TPL Dataflow workflow process steps providing <see cref="IPropagatorBlock{TInput, TOutput}"/>,
    /// <see cref="IReceivableSourceBlock{TOutput}"/>, item-level progress tracking, <see cref="WorkflowStepMetrics"/>, and <see cref="WorkflowStepTrace"/>.
    /// </summary>
    /// <typeparam name="TIn">The input item type.</typeparam>
    /// <typeparam name="TOut">The output item type.</typeparam>
    public abstract class ProcessStepBase<TIn, TOut> : IPropagatorBlock<TIn, TOut>, IReceivableSourceBlock<TOut>, IWorkflowStepDiagnostics
    {
        private long _itemsProcessed;
        private long _itemsPassed;
        private long _itemsFailed;
        private readonly AsyncLocal<ItemExecutionScope?> _currentItemScope = new();

        /// <summary>
        /// Tracks per-item handled-error state across asynchronous execution flows.
        /// </summary>
        protected sealed class ItemExecutionScope : IDisposable
        {
            private readonly AsyncLocal<ItemExecutionScope?> _slot;
            private readonly ItemExecutionScope? _previous;

            internal ItemExecutionScope(AsyncLocal<ItemExecutionScope?> slot, IProgress<WorkflowStepProgress>? progress)
            {
                _slot = slot;
                _previous = slot.Value;
                Progress = progress;
                slot.Value = this;
            }

            /// <summary>
            /// Gets a value indicating whether <see cref="RecordHandledError"/> was called for the current item.
            /// </summary>
            public bool HadHandledError { get; internal set; }

            internal IProgress<WorkflowStepProgress>? Progress { get; }

            /// <inheritdoc/>
            public void Dispose()
            {
                _slot.Value = _previous;
            }
        }

        /// <summary>
        /// Gets or sets the underlying dataflow propagator block.
        /// </summary>
        protected IPropagatorBlock<TIn, TOut> WorkflowProcess { get; set; } = null!;

        /// <summary>
        /// Gets the dataflow block options configured for this step.
        /// </summary>
        protected DataflowBlockOptions BlockOptions { get; }

        /// <inheritdoc/>
        public string StepName { get; }

        /// <summary>
        /// Gets the trace source used to emit per-item spans for this workflow step.
        /// Override in a derived step to emit spans under a step-specific <see cref="WorkflowStepTrace"/>.
        /// </summary>
        protected virtual WorkflowStepTrace TraceSource => WorkflowStepTrace.Default;

        /// <summary>
        /// Gets or sets a value indicating whether each processed item emits an <see cref="Activity"/> span.
        /// </summary>
        public bool EnablePerItemTracing { get; set; }

        /// <inheritdoc/>
        public ActivityContext ParentActivityContext { get; set; }

        /// <summary>
        /// Gets or sets an optional default progress reporter for item-level step updates.
        /// </summary>
        public IProgress<WorkflowStepProgress>? Progress { get; set; }

        /// <summary>
        /// Gets the total number of items attempted by this step.
        /// </summary>
        public long ItemsProcessed => Interlocked.Read(ref _itemsProcessed);

        /// <summary>
        /// Gets the number of items that completed successfully in this step.
        /// </summary>
        public long ItemsPassed => Interlocked.Read(ref _itemsPassed);

        /// <summary>
        /// Gets the number of items that failed in this step.
        /// </summary>
        public long ItemsFailed => Interlocked.Read(ref _itemsFailed);

        /// <summary>
        /// Initializes a new instance of the <see cref="ProcessStepBase{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="dataflowBlockOptions">Optional block options for the underlying dataflow block.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item trace spans.</param>
        /// <param name="progress">Optional default step progress reporter.</param>
        protected ProcessStepBase(
            DataflowBlockOptions? dataflowBlockOptions = null,
            bool enablePerItemTracing = false,
            IProgress<WorkflowStepProgress>? progress = null)
        {
            StepName = GetType().Name;
            BlockOptions = dataflowBlockOptions ?? new DataflowBlockOptions();
            BlockOptions.NameFormat = StepName;
            EnablePerItemTracing = enablePerItemTracing;
            Progress = progress;
        }

        /// <inheritdoc/>
        public WorkflowStepProgress GetStepProgress(TimeSpan elapsed)
        {
            var status = Completion.Status switch
            {
                TaskStatus.RanToCompletion => "Completed",
                TaskStatus.Faulted => "Faulted",
                TaskStatus.Canceled => "Cancelled",
                _ => "Running"
            };

            return new WorkflowStepProgress(
                StepName,
                status,
                elapsed,
                ItemsProcessed,
                ItemsPassed,
                ItemsFailed,
                Completion.IsFaulted ? Completion.Exception?.GetBaseException().Message : null);
        }

        /// <summary>
        /// Begins an async-flow scope for tracking per-item handled errors during <c>ProcessAsync</c> execution.
        /// </summary>
        /// <param name="progress">Optional per-call progress reporter for the active item.</param>
        /// <returns>An <see cref="ItemExecutionScope"/> that restores the previous scope on disposal.</returns>
        protected ItemExecutionScope BeginItemScope(IProgress<WorkflowStepProgress>? progress = null)
            => new(_currentItemScope, progress);

        /// <summary>
        /// Starts an <see cref="Activity"/> span for a single item when <see cref="EnablePerItemTracing"/> is enabled.
        /// </summary>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if tracing is disabled or has no listeners.</returns>
        protected Activity? StartItemActivity()
        {
            if (!EnablePerItemTracing)
            {
                return null;
            }

            return TraceSource.StartProcess(StepName, ParentActivityContext);
        }

        /// <summary>
        /// Records successful item processing telemetry metrics and notifies the optional progress reporter.
        /// </summary>
        /// <param name="elapsed">The item processing duration.</param>
        /// <param name="progress">Optional per-call progress reporter overriding <see cref="Progress"/>.</param>
        /// <param name="itemCount">The number of output items produced.</param>
        protected void RecordItemSuccess(TimeSpan elapsed, IProgress<WorkflowStepProgress>? progress = null, long itemCount = 1)
        {
            var processed = Interlocked.Increment(ref _itemsProcessed);
            var passed = Interlocked.Increment(ref _itemsPassed);
            var failed = Interlocked.Read(ref _itemsFailed);

            WorkflowStepMetrics.RecordSuccess(StepName, elapsed.TotalMilliseconds, itemCount);

            var effectiveProgress = progress ?? Progress;
            effectiveProgress?.Report(new WorkflowStepProgress(
                StepName,
                "Running",
                elapsed,
                processed,
                passed,
                failed));
        }

        /// <summary>
        /// Records failed item processing telemetry metrics, marks the optional <see cref="Activity"/> as errored,
        /// and notifies the optional progress reporter.
        /// </summary>
        /// <param name="exception">The exception thrown while processing the item.</param>
        /// <param name="activity">The active item <see cref="Activity"/>, if any.</param>
        /// <param name="elapsed">The elapsed duration before failure.</param>
        /// <param name="progress">Optional per-call progress reporter overriding <see cref="Progress"/>.</param>
        protected void RecordItemFailure(Exception exception, Activity? activity, TimeSpan elapsed, IProgress<WorkflowStepProgress>? progress = null)
        {
            var processed = Interlocked.Increment(ref _itemsProcessed);
            var passed = Interlocked.Read(ref _itemsPassed);
            var failed = Interlocked.Increment(ref _itemsFailed);

            WorkflowStepMetrics.RecordFailure(StepName, exception, elapsed.TotalMilliseconds);
            TraceSource.MarkFailed(activity, exception);

            var effectiveProgress = progress ?? Progress;
            effectiveProgress?.Report(new WorkflowStepProgress(
                StepName,
                "Faulted",
                elapsed,
                processed,
                passed,
                failed,
                exception.Message));
        }

        /// <summary>
        /// Records a non-fatal handled exception caught while processing an item without faulting the step.
        /// Counts the item in <see cref="ItemsFailed"/>, emits a <c>workflowstep.items.handled_errors</c> metric,
        /// attaches an <c>exception</c> event to <see cref="Activity.Current"/>, and reports step progress.
        /// </summary>
        /// <param name="exception">The non-fatal exception that was caught and handled.</param>
        /// <param name="details">Optional contextual details describing the affected item (for example, controller identifier).</param>
        /// <param name="progress">Optional per-call progress reporter overriding the active item or default reporter.</param>
        protected void RecordHandledError(
            Exception exception,
            string? details = null,
            IProgress<WorkflowStepProgress>? progress = null)
        {
            ArgumentNullException.ThrowIfNull(exception);

            var scope = _currentItemScope.Value;
            long processed;
            long failed;

            if (scope is null || !scope.HadHandledError)
            {
                if (scope is not null)
                {
                    scope.HadHandledError = true;
                }

                processed = Interlocked.Increment(ref _itemsProcessed);
                failed = Interlocked.Increment(ref _itemsFailed);
            }
            else
            {
                processed = Interlocked.Read(ref _itemsProcessed);
                failed = Interlocked.Read(ref _itemsFailed);
            }

            var passed = Interlocked.Read(ref _itemsPassed);

            WorkflowStepMetrics.RecordHandledError(StepName, exception);
            TraceSource.RecordException(Activity.Current, exception, details);

            var effectiveProgress = progress ?? scope?.Progress ?? Progress;
            effectiveProgress?.Report(new WorkflowStepProgress(
                StepName,
                "Running",
                TimeSpan.Zero,
                processed,
                passed,
                failed,
                string.IsNullOrWhiteSpace(details) ? exception.Message : $"{details}: {exception.Message}"));
        }

        /// <inheritdoc/>
        public Task Completion => WorkflowProcess.Completion;

        /// <inheritdoc/>
        public void Complete() => WorkflowProcess.Complete();

        /// <inheritdoc/>
        public void Fault(Exception exception) => WorkflowProcess.Fault(exception);

        /// <inheritdoc/>
        public TOut? ConsumeMessage(DataflowMessageHeader messageHeader, ITargetBlock<TOut> target, out bool messageConsumed)
            => WorkflowProcess.ConsumeMessage(messageHeader, target, out messageConsumed);

        /// <inheritdoc/>
        public IDisposable LinkTo(ITargetBlock<TOut> target, DataflowLinkOptions linkOptions)
            => WorkflowProcess.LinkTo(target, linkOptions);

        /// <inheritdoc/>
        public void ReleaseReservation(DataflowMessageHeader messageHeader, ITargetBlock<TOut> target)
            => WorkflowProcess.ReleaseReservation(messageHeader, target);

        /// <inheritdoc/>
        public bool ReserveMessage(DataflowMessageHeader messageHeader, ITargetBlock<TOut> target)
            => WorkflowProcess.ReserveMessage(messageHeader, target);

        /// <inheritdoc/>
        public DataflowMessageStatus OfferMessage(DataflowMessageHeader messageHeader, TIn messageValue, ISourceBlock<TIn>? source, bool consumeToAccept)
            => WorkflowProcess.OfferMessage(messageHeader, messageValue, source, consumeToAccept);

        /// <inheritdoc/>
        public bool TryReceive(Predicate<TOut>? filter, [MaybeNullWhen(false)] out TOut item)
            => ((IReceivableSourceBlock<TOut>)WorkflowProcess).TryReceive(filter, out item);

        /// <inheritdoc/>
        public bool TryReceiveAll([NotNullWhen(true)] out IList<TOut>? items)
            => ((IReceivableSourceBlock<TOut>)WorkflowProcess).TryReceiveAll(out items);
    }
}
