#nullable enable

using System.Diagnostics;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Interfaces;

    /// <summary>
    /// Base class for one-to-many workflow process steps backed by <see cref="TransformManyBlock{TInput, TOutput}"/>
    /// that can also be executed standalone via <see cref="IExecutableService{TIn, TOut, TProgress}"/>.
    /// </summary>
    /// <typeparam name="TIn">The input item type.</typeparam>
    /// <typeparam name="TOut">The output element type.</typeparam>
    public abstract class TransformManyProcessStepBase<TIn, TOut>
        : ProcessStepBase<TIn, TOut>, IExecutableService<TIn, IEnumerable<TOut>, WorkflowStepProgress>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TransformManyProcessStepBase{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="dataflowBlockOptions">Optional execution options for the underlying <see cref="TransformManyBlock{TInput, TOutput}"/>.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
        /// <param name="progress">Optional default progress reporter.</param>
        protected TransformManyProcessStepBase(
            ExecutionDataflowBlockOptions? dataflowBlockOptions = null,
            bool enablePerItemTracing = false,
            IProgress<WorkflowStepProgress>? progress = null)
            : base(dataflowBlockOptions ?? new ExecutionDataflowBlockOptions(), enablePerItemTracing, progress)
        {
            WorkflowProcess = new TransformManyBlock<TIn, TOut>(
                input => ExecuteAsync(input, Progress, BlockOptions.CancellationToken),
                (ExecutionDataflowBlockOptions)BlockOptions);
        }

        /// <inheritdoc/>
        public virtual bool CanExecute(TIn input) => true;

        /// <inheritdoc/>
        public Task<IEnumerable<TOut>> ExecuteAsync(TIn input, CancellationToken cancellationToken = default)
            => ExecuteAsync(input, Progress, cancellationToken);

        /// <inheritdoc/>
        public virtual async Task<IEnumerable<TOut>> ExecuteAsync(
            TIn input,
            IProgress<WorkflowStepProgress>? progress,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!CanExecute(input))
            {
                throw new InvalidOperationException($"Step '{StepName}' cannot execute for the supplied input.");
            }

            using var itemScope = BeginItemScope(progress);
            using var activity = StartItemActivity();
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var results = await ProcessAsync(input, cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();

                if (!itemScope.HadHandledError)
                {
                    RecordItemSuccess(stopwatch.Elapsed, progress);
                }

                return results;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                RecordItemFailure(ex, activity, stopwatch.Elapsed, progress);
                throw;
            }
        }

        /// <summary>
        /// When overridden in a derived class, transforms a single input item into zero or more output items.
        /// </summary>
        /// <param name="input">The input item to process.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task producing the sequence of output items.</returns>
        protected abstract Task<IEnumerable<TOut>> ProcessAsync(TIn input, CancellationToken cancellationToken = default);
    }
}
