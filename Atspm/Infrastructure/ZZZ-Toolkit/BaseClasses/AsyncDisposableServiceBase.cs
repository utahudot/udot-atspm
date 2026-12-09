#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Interfaces;

    /// <summary>
    /// Provides a base implementation for services supporting asynchronous disposal and cancellation token propagation.
    /// </summary>
    /// <param name="name">Optional logical name for the service.</param>
    /// <param name="cancellationToken">Optional default cancellation token for service operations.</param>
    public abstract class AsyncDisposableServiceBase(string name = "", CancellationToken cancellationToken = default)
        : DisposableServiceBase(name), IAsyncService
    {
        private readonly object _asyncDisposeLock = new();
        private Task? _disposeAsyncTask;

        /// <inheritdoc/>
        public CancellationToken Token { get; protected set; } = cancellationToken;

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            if (IsDisposed)
            {
                return ValueTask.CompletedTask;
            }

            Task disposeTask;
            lock (_asyncDisposeLock)
            {
                if (IsDisposed)
                {
                    return ValueTask.CompletedTask;
                }

                _disposeAsyncTask ??= DisposeAsyncInternalAsync();
                disposeTask = _disposeAsyncTask;
            }

            return new ValueTask(disposeTask);
        }

        private async Task DisposeAsyncInternalAsync()
        {
            try
            {
                await DisposeAsyncCore(Token).ConfigureAwait(false);
            }
            finally
            {
                Dispose();
            }
        }

        /// <summary>
        /// When overridden in a derived class, asynchronously releases resources prior to synchronous disposal.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token associated with the service.</param>
        /// <returns>A <see cref="ValueTask"/> representing the asynchronous dispose operation.</returns>
        protected virtual ValueTask DisposeAsyncCore(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
