#nullable enable

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Interfaces;

    /// <summary>
    /// Base class for streaming one-to-many workflow process steps backed by <see cref="TransformManyBlock{TInput, TOutput}"/>
    /// that can also be executed standalone via <see cref="IStreamingService{TIn, TOut, TProgress}"/>.
    /// </summary>
    /// <typeparam name="TIn">The input item type.</typeparam>
    /// <typeparam name="TOut">The streamed output element type.</typeparam>
    public abstract class TransformManyProcessStepBaseAsync<TIn, TOut>
        : ProcessStepBase<TIn, TOut>, IStreamingService<TIn, TOut, WorkflowStepProgress>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TransformManyProcessStepBaseAsync{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="dataflowBlockOptions">Optional execution options for the underlying <see cref="TransformManyBlock{TInput, TOutput}"/>.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
        /// <param name="progress">Optional default progress reporter.</param>
        protected TransformManyProcessStepBaseAsync(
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
        public IAsyncEnumerable<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default)
            => ExecuteAsync(input, Progress, cancellationToken);

        /// <inheritdoc/>
        public virtual async IAsyncEnumerable<TOut> ExecuteAsync(
            TIn input,
            IProgress<WorkflowStepProgress>? progress,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!CanExecute(input))
            {
                throw new InvalidOperationException($"Step '{StepName}' cannot execute for the supplied input.");
            }

            using var itemScope = BeginItemScope(progress);
            using var activity = StartItemActivity();
            var stopwatch = Stopwatch.StartNew();
            long yieldedCount = 0;

            await using var enumerator = ProcessAsync(input, cancellationToken).GetAsyncEnumerator(cancellationToken);

            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    stopwatch.Stop();
                    RecordItemFailure(ex, activity, stopwatch.Elapsed, progress);
                    throw;
                }

                if (!hasNext)
                {
                    break;
                }

                yieldedCount++;
                yield return enumerator.Current;
            }

            stopwatch.Stop();
            if (!itemScope.HadHandledError)
            {
                RecordItemSuccess(stopwatch.Elapsed, progress, yieldedCount);
            }
        }

        /// <summary>
        /// When overridden in a derived class, asynchronously streams output items for a single input item.
        /// </summary>
        /// <param name="input">The input item to process.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>An asynchronous stream of output items.</returns>
        protected abstract IAsyncEnumerable<TOut> ProcessAsync(TIn input, CancellationToken cancellationToken = default);
    }
}
