#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Interfaces
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;

    /// <summary>
    /// Defines the base contract for a disposable service with identity and metadata.
    /// </summary>
    public interface IService : IDisposable
    {
        /// <summary>
        /// Gets the logical name of the service.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets read-only metadata associated with the service.
        /// </summary>
        IReadOnlyDictionary<string, object> Metadata { get; }

        /// <summary>
        /// Gets a value indicating whether the service has been disposed.
        /// </summary>
        bool IsDisposed { get; }
    }

    /// <summary>
    /// Defines a service that supports asynchronous disposal and exposes a default cancellation token.
    /// </summary>
    public interface IAsyncService : IService, IAsyncDisposable
    {
        /// <summary>
        /// Gets the default cancellation token associated with the service.
        /// </summary>
        CancellationToken Token { get; }
    }

    /// <summary>
    /// Defines a contract for services that support asynchronous initialization with diagnostics, cancellation, and timeout control.
    /// </summary>
    public interface IInitializableService
    {
        /// <summary>
        /// Occurs when initialization completes, fails, or is cancelled.
        /// </summary>
        event EventHandler<InitializationEventArgs>? Initialized;

        /// <summary>
        /// Initializes the service asynchronously, enforcing single-threaded access and supporting cancellation and timeouts.
        /// </summary>
        /// <param name="timeout">An optional timeout to override <see cref="DefaultTimeout"/>.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task that completes when initialization finishes, fails, or is cancelled.</returns>
        Task InitializeAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets a task that represents the current or most recent initialization attempt.
        /// </summary>
        Task Initialization { get; }

        /// <summary>
        /// Gets metadata about the most recent initialization attempt, including timestamp, duration, and status.
        /// </summary>
        InitializationEventArgs InitializationInfo { get; }

        /// <summary>
        /// Gets or sets the default timeout applied to <see cref="InitializeAsync"/> if none is specified.
        /// </summary>
        TimeSpan DefaultTimeout { get; set; }
    }

    /// <summary>
    /// Defines a service or process step that asynchronously transforms a single input into a single output.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The output type.</typeparam>
    public interface IExecutableService<in TIn, TOut>
    {
        /// <summary>
        /// Determines whether the service can execute for the given <paramref name="input"/>.
        /// </summary>
        /// <param name="input">The input value to evaluate.</param>
        /// <returns><see langword="true"/> if execution is permitted; otherwise <see langword="false"/>.</returns>
        bool CanExecute(TIn input);

        /// <summary>
        /// Executes the service asynchronously for the given <paramref name="input"/>.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task representing the asynchronous operation result.</returns>
        Task<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Defines an executable service or process step that reports typed progress updates during execution.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The output type.</typeparam>
    /// <typeparam name="TProgress">The progress payload type.</typeparam>
    public interface IExecutableService<in TIn, TOut, TProgress> : IExecutableService<TIn, TOut>
    {
        /// <summary>
        /// Executes the service asynchronously for the given <paramref name="input"/> and reports progress to <paramref name="progress"/>.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="progress">An optional progress reporter.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task representing the asynchronous operation result.</returns>
        Task<TOut> ExecuteAsync(TIn input, IProgress<TProgress>? progress, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Defines a service or workflow that asynchronously transforms an input into an asynchronous stream of outputs.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The streamed output element type.</typeparam>
    public interface IStreamingService<in TIn, out TOut>
    {
        /// <summary>
        /// Determines whether the service can execute for the given <paramref name="input"/>.
        /// </summary>
        /// <param name="input">The input value to evaluate.</param>
        /// <returns><see langword="true"/> if execution is permitted; otherwise <see langword="false"/>.</returns>
        bool CanExecute(TIn input);

        /// <summary>
        /// Executes the service asynchronously and yields output elements as they become available.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>An asynchronous stream of output values.</returns>
        IAsyncEnumerable<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Defines a streaming service or workflow that reports typed progress updates during execution.
    /// </summary>
    /// <typeparam name="TIn">The input type.</typeparam>
    /// <typeparam name="TOut">The streamed output element type.</typeparam>
    /// <typeparam name="TProgress">The progress payload type.</typeparam>
    public interface IStreamingService<in TIn, out TOut, TProgress> : IStreamingService<TIn, TOut>
    {
        /// <summary>
        /// Executes the service asynchronously, reporting progress to <paramref name="progress"/> and yielding output elements.
        /// </summary>
        /// <param name="input">The input value to process.</param>
        /// <param name="progress">An optional progress reporter.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>An asynchronous stream of output values.</returns>
        IAsyncEnumerable<TOut> ExecuteAsync(TIn input, IProgress<TProgress>? progress, CancellationToken cancellationToken = default);
    }
}
