#nullable enable

using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Workflows
{
    /// <summary>
    /// Extension methods for batch-executing <see cref="WorkflowBase{TIn, TOut}"/> instances across asynchronous streams.
    /// </summary>
    public static class WorkflowExtensions
    {
        /// <summary>
        /// Batches items from <paramref name="source"/> and executes them across concurrent workflow instances created by <paramref name="factory"/>.
        /// </summary>
        /// <typeparam name="TInput">The workflow input item type.</typeparam>
        /// <typeparam name="TOutput">The workflow output item type.</typeparam>
        /// <param name="factory">Factory creating a new <see cref="WorkflowBase{TIn, TOut}"/> instance per batch.</param>
        /// <param name="source">The asynchronous stream of input items.</param>
        /// <param name="batchSize">The maximum number of items per workflow batch.</param>
        /// <param name="parallelInstances">The maximum number of workflow instances to execute concurrently.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A <see cref="Task"/> that completes when all batches have finished processing.</returns>
        public static async Task BatchRunAsync<TInput, TOutput>(
            this Func<WorkflowBase<TInput, TOutput>> factory,
            IAsyncEnumerable<TInput> source,
            int batchSize,
            int parallelInstances,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(factory);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(batchSize, 0);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(parallelInstances, 0);

            var batcher = new BatchBlock<TInput>(batchSize, new GroupingDataflowBlockOptions
            {
                BoundedCapacity = batchSize * (parallelInstances + 2),
                CancellationToken = cancellationToken
            });

            var manager = new ActionBlock<TInput[]>(async chunk =>
            {
                await using var workflow = factory();

                await workflow.InitializeAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

                workflow.Output.LinkTo(DataflowBlock.NullTarget<TOutput>(), new DataflowLinkOptions { PropagateCompletion = true });

                foreach (var item in chunk)
                {
                    await workflow.Input.SendAsync(item, cancellationToken).ConfigureAwait(false);
                }

                workflow.Input.Complete();

                await workflow.Completion.ConfigureAwait(false);
            },
            new ExecutionDataflowBlockOptions
            {
                MaxDegreeOfParallelism = parallelInstances,
                BoundedCapacity = parallelInstances + 1,
                CancellationToken = cancellationToken
            });

            batcher.LinkTo(manager, new DataflowLinkOptions { PropagateCompletion = true });

            await foreach (var item in source.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                await batcher.SendAsync(item, cancellationToken).ConfigureAwait(false);
            }

            batcher.Complete();

            await manager.Completion.ConfigureAwait(false);
        }
    }
}
