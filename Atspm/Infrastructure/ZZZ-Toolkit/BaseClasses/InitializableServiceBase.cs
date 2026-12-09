#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Interfaces;
    /// <summary>
    /// Provides a base implementation for services that require asynchronous initialization with support for
    /// cancellation, timeouts, reinitialization, and lifecycle diagnostics.
    /// </summary>
    public abstract class InitializableServiceBase : AsyncDisposableServiceBase, IInitializableService
    {
        private TaskCompletionSource _initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource? _cts;
        private int _isInitializing;

        /// <inheritdoc/>
        public event EventHandler<InitializationEventArgs>? Initialized;

        /// <summary>
        /// Initializes a new instance of the <see cref="InitializableServiceBase"/> class.
        /// </summary>
        /// <param name="name">Optional logical name for the service.</param>
        /// <param name="cancellationToken">Optional default cancellation token for the service.</param>
        protected InitializableServiceBase(string name = "", CancellationToken cancellationToken = default)
            : base(name, cancellationToken)
        {
            InitializationInfo = new InitializationEventArgs(
                timestamp: DateTime.MinValue,
                duration: TimeSpan.Zero,
                isSuccessful: false,
                status: InitializationStatus.NotStarted);
        }

        /// <inheritdoc/>
        public InitializationEventArgs InitializationInfo { get; private set; }

        /// <inheritdoc/>
        public TimeSpan DefaultTimeout { get; set; } = TimeSpan.FromSeconds(10);

        /// <inheritdoc/>
        public Task Initialization => _initializationTcs.Task;

        /// <inheritdoc/>
        public async Task InitializeAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (cancellationToken.IsCancellationRequested)
            {
                _initializationTcs.TrySetCanceled(cancellationToken);
                OnInitialized(false, TimeSpan.Zero, InitializationStatus.Cancelled);
                throw new OperationCanceledException(cancellationToken);
            }

            if (Interlocked.CompareExchange(ref _isInitializing, 1, 0) != 0)
            {
                throw new InvalidOperationException("Service is already initializing.");
            }

            var stopwatch = Stopwatch.StartNew();

            try
            {
                InitializationInfo = new InitializationEventArgs(
                    DateTime.UtcNow,
                    TimeSpan.Zero,
                    false,
                    InitializationStatus.Initializing);

                await CleanupBeforeReinitializeAsync().ConfigureAwait(false);

                if (_initializationTcs.Task.IsCompleted)
                {
                    _initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var previousCts = Interlocked.Exchange(ref _cts, linkedCts);
                previousCts?.Dispose();

                var effectiveTimeout = timeout ?? DefaultTimeout;
                if (effectiveTimeout != Timeout.InfiniteTimeSpan)
                {
                    linkedCts.CancelAfter(effectiveTimeout);
                }

                await OnInitializeAsync(linkedCts.Token).ConfigureAwait(false);

                stopwatch.Stop();
                _initializationTcs.TrySetResult();
                OnInitialized(true, stopwatch.Elapsed);
            }
            catch (OperationCanceledException ex)
            {
                stopwatch.Stop();
                var cancelToken = ex.CancellationToken.CanBeCanceled
                    ? ex.CancellationToken
                    : (_cts?.Token ?? cancellationToken);
                _initializationTcs.TrySetCanceled(cancelToken);
                OnInitialized(false, stopwatch.Elapsed, InitializationStatus.Cancelled);
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _initializationTcs.TrySetException(ex);
                OnInitialized(false, stopwatch.Elapsed, InitializationStatus.Failed);
                throw;
            }
            finally
            {
                Interlocked.Exchange(ref _isInitializing, 0);
            }
        }

        /// <summary>
        /// When overridden in a derived class, performs the asynchronous initialization work.
        /// </summary>
        /// <param name="cancellationToken">A token to observe for cancellation or timeout.</param>
        /// <returns>A task that completes when initialization logic finishes.</returns>
        protected virtual Task OnInitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <summary>
        /// When overridden in a derived class, performs cleanup before reinitialization begins.
        /// </summary>
        /// <returns>A task that completes when cleanup finishes.</returns>
        protected virtual Task CleanupBeforeReinitializeAsync() => Task.CompletedTask;

        /// <summary>
        /// Updates <see cref="InitializationInfo"/> and raises the <see cref="Initialized"/> event.
        /// </summary>
        /// <param name="success">Whether initialization succeeded.</param>
        /// <param name="duration">The elapsed duration of the initialization attempt.</param>
        /// <param name="overrideStatus">An optional explicit status override.</param>
        protected virtual void OnInitialized(bool success, TimeSpan duration, InitializationStatus? overrideStatus = null)
        {
            var status = overrideStatus ?? (success ? InitializationStatus.Initialized : InitializationStatus.Failed);
            InitializationInfo = new InitializationEventArgs(DateTime.UtcNow, duration, success, status);

            if (Initialized is { } handlers)
            {
                foreach (EventHandler<InitializationEventArgs> handler in handlers.GetInvocationList())
                {
                    try
                    {
                        handler.Invoke(this, InitializationInfo);
                    }
                    catch
                    {
                    }
                }
            }
        }

        /// <inheritdoc/>
        protected override void DisposeManaged()
        {
            var cts = Interlocked.Exchange(ref _cts, null);
            if (cts is not null)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }

                cts.Dispose();
            }

            base.DisposeManaged();
        }
    }
}
