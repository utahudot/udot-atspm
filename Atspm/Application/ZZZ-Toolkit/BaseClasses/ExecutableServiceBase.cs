#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.BaseClasses
{
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Interfaces;
    using Utah.Udot.Atspm.Toolkit.Metrics;
    using Utah.Udot.Atspm.Toolkit.Tracing;

    /// <summary>
    /// Provides a base implementation for initializable services that execute a single input-to-output operation
    /// with typed progress reporting, built-in <see cref="ExecutableServiceMetrics"/> and <see cref="ExecutableServiceTrace"/>,
    /// configurable <see cref="ExecutionType"/> semantics, and optional lazy initialization.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The output type.</typeparam>
    /// <typeparam name="TProgress">The progress payload type.</typeparam>
    public abstract class ExecutableServiceBase<TIn, TOut, TProgress>
        : InitializableServiceBase, IExecutableService<TIn, TOut, TProgress>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExecutableServiceBase{TIn, TOut, TProgress}"/> class.
        /// </summary>
        /// <param name="name">Optional logical name for the service.</param>
        /// <param name="autoInitialize">Whether execution automatically initializes the service when not yet initialized.</param>
        /// <param name="progress">Optional default progress reporter.</param>
        /// <param name="cancellationToken">Optional default cancellation token for the service.</param>
        protected ExecutableServiceBase(
            string name = "",
            bool autoInitialize = true,
            IProgress<TProgress>? progress = null,
            CancellationToken cancellationToken = default)
            : base(name, cancellationToken)
        {
            AutoInitialize = autoInitialize;
            Progress = progress;
        }

        /// <summary>
        /// Gets a value indicating whether execution automatically invokes <see cref="InitializableServiceBase.InitializeAsync"/> when the service has not yet been initialized.
        /// </summary>
        public bool AutoInitialize { get; init; }

        /// <summary>
        /// Gets the trace source used to emit spans for this executable service.
        /// Override in a derived service to emit spans under a service-specific <see cref="ExecutableServiceTrace"/>.
        /// </summary>
        protected virtual ExecutableServiceTrace TraceSource => ExecutableServiceTrace.Default;

        /// <summary>
        /// Gets or sets an optional default progress reporter used when no per-call reporter is supplied.
        /// </summary>
        public IProgress<TProgress>? Progress { get; set; }

        /// <inheritdoc/>
        public virtual bool CanExecute(TIn input) => Initialization.IsCompletedSuccessfully;

        /// <inheritdoc/>
        public Task<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default)
            => ExecuteAsync(input, ExecutionType.Require, Progress, cancellationToken);

        /// <inheritdoc/>
        public Task<TOut> ExecuteAsync(TIn input, IProgress<TProgress>? progress, CancellationToken cancellationToken = default)
            => ExecuteAsync(input, ExecutionType.Require, progress, cancellationToken);

        /// <summary>
        /// Executes the service asynchronously using the specified <see cref="ExecutionType"/> policy and optional progress reporter.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="executionType">The policy governing how <see cref="CanExecute"/> is evaluated.</param>
        /// <param name="progress">Optional progress reporter overriding <see cref="Progress"/> for this execution.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task representing the execution result.</returns>
        public async Task<TOut> ExecuteAsync(
            TIn input,
            ExecutionType executionType,
            IProgress<TProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            await EnsureInitializedForExecutionAsync(cancellationToken).ConfigureAwait(false);

            if (executionType != ExecutionType.Force)
            {
                var canExecute = CanExecute(input);
                if (!canExecute)
                {
                    return executionType switch
                    {
                        ExecutionType.Require => throw new InvalidOperationException($"Service '{Name}' cannot execute for the supplied input."),
                        ExecutionType.Fallback => FallbackResult(input),
                        ExecutionType.Conditional => default!,
                        _ => throw new ArgumentOutOfRangeException(nameof(executionType), executionType, null)
                    };
                }
            }

            var effectiveProgress = progress ?? Progress;
            using var activity = TraceSource.StartExecute(Name, Metadata);
            var stopwatch = Stopwatch.StartNew();

            var started = CreateStartedProgress(input);
            if (started is not null)
            {
                effectiveProgress?.Report(started);
            }

            try
            {
                var result = await ProcessAsync(input, effectiveProgress, cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();

                ExecutableServiceMetrics.RecordSuccess(Name, stopwatch.Elapsed.TotalMilliseconds);

                var completed = CreateCompletedProgress(input, result, stopwatch.Elapsed);
                if (completed is not null)
                {
                    effectiveProgress?.Report(completed);
                }

                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();

                ExecutableServiceMetrics.RecordFailure(Name, ex, stopwatch.Elapsed.TotalMilliseconds);
                TraceSource.MarkFailed(activity, ex);

                var faulted = CreateFaultedProgress(input, ex, stopwatch.Elapsed);
                if (faulted is not null)
                {
                    effectiveProgress?.Report(faulted);
                }

                throw;
            }
        }

        /// <summary>
        /// Ensures the service is initialized according to <see cref="AutoInitialize"/> before execution proceeds.
        /// </summary>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        protected async Task EnsureInitializedForExecutionAsync(CancellationToken cancellationToken)
        {
            if (Initialization.IsCompletedSuccessfully)
            {
                return;
            }

            if (AutoInitialize)
            {
                await InitializeAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
                return;
            }

            throw new InvalidOperationException($"Service '{Name}' must be initialized via InitializeAsync before executing.");
        }

        /// <summary>
        /// When overridden in a derived class, performs the core processing logic for <paramref name="input"/>.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="progress">An optional progress reporter for mid-flight updates.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task representing the processing result.</returns>
        protected abstract Task<TOut> ProcessAsync(TIn input, IProgress<TProgress>? progress, CancellationToken cancellationToken);

        /// <summary>
        /// When overridden in a derived class, creates a progress payload reported when execution starts.
        /// </summary>
        /// <param name="input">The input value being processed.</param>
        /// <returns>The started progress payload, or <see langword="default"/> to skip reporting.</returns>
        protected virtual TProgress? CreateStartedProgress(TIn input) => default;

        /// <summary>
        /// When overridden in a derived class, creates a progress payload reported when execution completes successfully.
        /// </summary>
        /// <param name="input">The input value processed.</param>
        /// <param name="output">The resulting output value.</param>
        /// <param name="elapsed">The total execution duration.</param>
        /// <returns>The completed progress payload, or <see langword="default"/> to skip reporting.</returns>
        protected virtual TProgress? CreateCompletedProgress(TIn input, TOut output, TimeSpan elapsed) => default;

        /// <summary>
        /// When overridden in a derived class, creates a progress payload reported when execution faults.
        /// </summary>
        /// <param name="input">The input value processed.</param>
        /// <param name="exception">The exception thrown during execution.</param>
        /// <param name="elapsed">The elapsed duration prior to failure.</param>
        /// <returns>The faulted progress payload, or <see langword="default"/> to skip reporting.</returns>
        protected virtual TProgress? CreateFaultedProgress(TIn input, Exception exception, TimeSpan elapsed) => default;

        /// <summary>
        /// When overridden in a derived class, returns the fallback value used when <see cref="ExecutionType.Fallback"/> is specified and <see cref="CanExecute"/> returns <see langword="false"/>.
        /// </summary>
        /// <param name="input">The input value.</param>
        /// <returns>The fallback result.</returns>
        protected virtual TOut FallbackResult(TIn input) => default!;
    }

    /// <summary>
    /// Convenience base class for executable services using the standard <see cref="ServiceProgress"/> payload.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The output type.</typeparam>
    public abstract class ExecutableServiceBase<TIn, TOut> : ExecutableServiceBase<TIn, TOut, ServiceProgress>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExecutableServiceBase{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="name">Optional logical name for the service.</param>
        /// <param name="autoInitialize">Whether execution automatically initializes the service when not yet initialized.</param>
        /// <param name="progress">Optional default progress reporter.</param>
        /// <param name="cancellationToken">Optional default cancellation token for the service.</param>
        protected ExecutableServiceBase(
            string name = "",
            bool autoInitialize = true,
            IProgress<ServiceProgress>? progress = null,
            CancellationToken cancellationToken = default)
            : base(name, autoInitialize, progress, cancellationToken)
        {
        }

        /// <inheritdoc/>
        protected override ServiceProgress? CreateStartedProgress(TIn input)
            => new(Name, "Started", TimeSpan.Zero, PercentComplete: 0);

        /// <inheritdoc/>
        protected override ServiceProgress? CreateCompletedProgress(TIn input, TOut output, TimeSpan elapsed)
            => new(Name, "Completed", elapsed, PercentComplete: 100);

        /// <inheritdoc/>
        protected override ServiceProgress? CreateFaultedProgress(TIn input, Exception exception, TimeSpan elapsed)
            => new(Name, "Faulted", elapsed, Message: exception.Message);
    }
}
