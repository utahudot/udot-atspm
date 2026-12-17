#nullable enable

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Toolkit.Workflows
{
    using Utah.Udot.Atspm.Toolkit.BaseClasses;
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Interfaces;
    using Utah.Udot.Atspm.Toolkit.Metrics;
    using Utah.Udot.Atspm.Toolkit.Tracing;

    /// <summary>
    /// Base class for composable, lossless TPL Dataflow workflows with asynchronous initialization,
    /// full-graph completion tracking, <see cref="WorkflowMetrics"/>, <see cref="WorkflowTrace"/>, and aggregated <see cref="WorkflowProgress"/> reporting.
    /// </summary>
    /// <typeparam name="TIn">The workflow input item type.</typeparam>
    /// <typeparam name="TOut">The workflow output item type.</typeparam>
    public abstract class WorkflowBase<TIn, TOut>
        : InitializableServiceBase, IStreamingService<TIn, TOut, WorkflowProgress>
    {
        /// <summary>
        /// Gets the <see cref="DataflowBlockOptions"/> applied to <see cref="Input"/> and <see cref="Output"/>.
        /// </summary>
        protected DataflowBlockOptions BlockOptions { get; }

        /// <summary>
        /// Gets the lossless FIFO input buffer block for the workflow.
        /// </summary>
        public BufferBlock<TIn> Input { get; protected set; } = null!;

        /// <summary>
        /// Gets the lossless FIFO output buffer block for the workflow.
        /// </summary>
        public BufferBlock<TOut> Output { get; protected set; } = null!;

        /// <summary>
        /// Gets the list of tracked dataflow blocks participating in this workflow.
        /// </summary>
        public List<IDataflowBlock> Steps { get; } = [];

        /// <summary>
        /// Gets a value indicating whether <see cref="ExecuteAsync(TIn, CancellationToken)"/> automatically initializes
        /// or reinitializes the workflow when not yet ready.
        /// </summary>
        public bool AutoInitialize { get; init; }

        /// <summary>
        /// Gets a value indicating whether per-item tracing is enabled by default for steps created by this workflow.
        /// </summary>
        public bool EnablePerItemTracing { get; init; }

        /// <summary>
        /// Gets the trace source used to emit spans for this workflow.
        /// Override in a derived workflow to emit spans under a workflow-specific <see cref="WorkflowTrace"/>.
        /// </summary>
        protected virtual WorkflowTrace TraceSource => WorkflowTrace.Default;

        /// <summary>
        /// Gets or sets an optional default progress reporter for workflow summary notifications.
        /// </summary>
        public IProgress<WorkflowProgress>? Progress { get; set; }

        /// <summary>
        /// Gets a task that completes when every tracked block in <see cref="Steps"/> has completed,
        /// ensuring faults on side-branches are observed.
        /// </summary>
        public Task Completion => Steps.Count == 0
            ? Task.CompletedTask
            : Task.WhenAll(Steps.Select(s => s.Completion));

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowBase{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="options">Optional workflow configuration options.</param>
        /// <param name="name">Optional logical name for the workflow.</param>
        protected WorkflowBase(WorkflowOptions? options = null, string name = "")
            : base(name, options?.BlockOptions.CancellationToken ?? default)
        {
            var resolved = options ?? new WorkflowOptions();
            BlockOptions = resolved.BlockOptions ?? new DataflowBlockOptions();
            BlockOptions.NameFormat = Name;
            AutoInitialize = resolved.AutoInitialize;
            EnablePerItemTracing = resolved.EnablePerItemTracing;
            Progress = resolved.Progress;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkflowBase{TIn, TOut}"/> class.
        /// </summary>
        /// <param name="blockOptions">Optional dataflow block options for <see cref="Input"/> and <see cref="Output"/>.</param>
        /// <param name="autoInitialize">Whether <see cref="ExecuteAsync(TIn, CancellationToken)"/> automatically initializes the workflow.</param>
        /// <param name="name">Optional logical name for the workflow.</param>
        protected WorkflowBase(DataflowBlockOptions? blockOptions, bool autoInitialize = true, string name = "")
            : this(new WorkflowOptions
            {
                BlockOptions = blockOptions ?? new DataflowBlockOptions(),
                AutoInitialize = autoInitialize
            }, name)
        {
        }

        /// <inheritdoc/>
        protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            using var activity = TraceSource.StartOperation(Name, "Initialize", Metadata);

            Steps.Clear();

            Input = new BufferBlock<TIn>(BlockOptions);
            Output = new BufferBlock<TOut>(BlockOptions);

            await InstantiateStepsAsync(cancellationToken).ConfigureAwait(false);

            Steps.Add(Input);
            AddStepsToTracker();

            if (!Steps.Contains(Output))
            {
                Steps.Add(Output);
            }

            LinkSteps();
            OnStepsLinked();
        }

        /// <summary>
        /// When overridden in a derived class, instantiates workflow steps and asynchronously initializes any child workflows.
        /// </summary>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task that completes when all steps and child workflows are instantiated and initialized.</returns>
        protected abstract Task InstantiateStepsAsync(CancellationToken cancellationToken);

        /// <summary>
        /// When overridden in a derived class, adds internal steps to <see cref="Steps"/> for completion tracking and diagnostics.
        /// </summary>
        protected abstract void AddStepsToTracker();

        /// <summary>
        /// When overridden in a derived class, links <see cref="Input"/>, internal steps, and <see cref="Output"/>.
        /// </summary>
        protected abstract void LinkSteps();

        /// <summary>
        /// When overridden in a derived class, performs post-link setup such as starting composite fan-out completion tracking.
        /// </summary>
        protected virtual void OnStepsLinked()
        {
        }

        /// <summary>
        /// Faults all tracked blocks in the workflow with the specified <paramref name="exception"/>.
        /// </summary>
        /// <param name="exception">The exception causing the workflow to fault.</param>
        public void Fault(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            if (Steps.Count > 0)
            {
                foreach (var step in Steps)
                {
                    step.Fault(exception);
                }

                return;
            }

            ((IDataflowBlock?)Input)?.Fault(exception);
            ((IDataflowBlock?)Output)?.Fault(exception);
        }

        /// <summary>
        /// Returns diagnostic status snapshots for every tracked block in <see cref="Steps"/>.
        /// </summary>
        /// <returns>A read-only list of <see cref="WorkflowStepStatus"/> records.</returns>
        public IReadOnlyList<WorkflowStepStatus> GetStepStatuses()
        {
            var statuses = new List<WorkflowStepStatus>(Steps.Count);

            foreach (var step in Steps)
            {
                var stepName = ResolveStepName(step);
                var completion = step.Completion;
                var exception = completion.IsFaulted
                    ? completion.Exception?.GetBaseException()
                    : null;

                statuses.Add(new WorkflowStepStatus(
                    stepName,
                    step.GetType().Name,
                    completion.Status,
                    exception));
            }

            return statuses;
        }

        /// <summary>
        /// Collects <see cref="WorkflowStepProgress"/> summaries from all tracked steps implementing <see cref="IWorkflowStepDiagnostics"/>.
        /// </summary>
        /// <param name="elapsed">The elapsed workflow duration.</param>
        /// <returns>A read-only list of per-step progress summaries.</returns>
        public IReadOnlyList<WorkflowStepProgress> GetStepProgresses(TimeSpan elapsed)
        {
            var summaries = new List<WorkflowStepProgress>();

            foreach (var step in Steps)
            {
                if (step is IWorkflowStepDiagnostics diagnostics)
                {
                    summaries.Add(diagnostics.GetStepProgress(elapsed));
                }
            }

            return summaries;
        }

        /// <inheritdoc/>
        public virtual bool CanExecute(TIn input) => Initialization.IsCompletedSuccessfully && !Completion.IsCompleted;

        /// <inheritdoc/>
        public IAsyncEnumerable<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default)
            => ExecuteAsync(input, Progress, cancellationToken);

        /// <inheritdoc/>
        public IAsyncEnumerable<TOut> ExecuteAsync(
            TIn input,
            IProgress<WorkflowProgress>? progress,
            CancellationToken cancellationToken = default)
            => ExecuteAsync([input], progress, cancellationToken);

        /// <summary>
        /// Executes the workflow for a sequence of input items and streams all resulting outputs until full workflow completion.
        /// </summary>
        /// <param name="inputs">The input items to feed into the workflow.</param>
        /// <param name="progress">Optional progress reporter overriding <see cref="Progress"/> for this run.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>An asynchronous stream of output items.</returns>
        public IAsyncEnumerable<TOut> ExecuteAsync(
            IEnumerable<TIn> inputs,
            IProgress<WorkflowProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            return ExecuteAsync(ToAsyncEnumerable(inputs), progress, cancellationToken);
        }

        /// <summary>
        /// Executes the workflow for an asynchronous stream of input items, feeding inputs concurrently while streaming outputs until full workflow completion.
        /// </summary>
        /// <param name="inputs">The asynchronous stream of input items to feed into the workflow.</param>
        /// <param name="progress">Optional progress reporter overriding <see cref="Progress"/> for this run.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>An asynchronous stream of output items.</returns>
        public async IAsyncEnumerable<TOut> ExecuteAsync(
            IAsyncEnumerable<TIn> inputs,
            IProgress<WorkflowProgress>? progress = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            await EnsureReadyForExecutionAsync(cancellationToken).ConfigureAwait(false);

            var effectiveProgress = progress ?? Progress;
            using var activity = TraceSource.StartOperation(Name, "Execute", Metadata);
            PropagateActivityContextToSteps(activity?.Context ?? default);

            WorkflowMetrics.IncrementActive(Name);

            var stopwatch = Stopwatch.StartNew();
            long outputCount = 0;

            effectiveProgress?.Report(new WorkflowProgress(Name, "Started", TimeSpan.Zero, 0));

            Task? producerTask = null;

            try
            {
                producerTask = Task.Run(async () =>
                {
                    try
                    {
                        await foreach (var item in inputs.WithCancellation(cancellationToken).ConfigureAwait(false))
                        {
                            await Input.SendAsync(item, cancellationToken).ConfigureAwait(false);
                        }

                        Input.Complete();
                    }
                    catch (Exception ex)
                    {
                        Fault(ex);
                        throw;
                    }
                }, cancellationToken);

                await using var enumerator = Output.ReceiveAllAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);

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
                        WorkflowMetrics.RecordFailure(Name, ex, stopwatch.Elapsed.TotalMilliseconds);
                        TraceSource.MarkFailed(activity, ex);
                        effectiveProgress?.Report(new WorkflowProgress(
                            Name,
                            "Faulted",
                            stopwatch.Elapsed,
                            outputCount,
                            GetStepProgresses(stopwatch.Elapsed),
                            ex.Message));
                        throw;
                    }

                    if (!hasNext)
                    {
                        break;
                    }

                    outputCount++;
                    yield return enumerator.Current;
                }

                try
                {
                    await producerTask.ConfigureAwait(false);
                    await Completion.ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    stopwatch.Stop();
                    WorkflowMetrics.RecordFailure(Name, ex, stopwatch.Elapsed.TotalMilliseconds);
                    TraceSource.MarkFailed(activity, ex);
                    effectiveProgress?.Report(new WorkflowProgress(
                        Name,
                        "Faulted",
                        stopwatch.Elapsed,
                        outputCount,
                        GetStepProgresses(stopwatch.Elapsed),
                        ex.Message));
                    throw;
                }

                stopwatch.Stop();
                WorkflowMetrics.RecordSuccess(Name, stopwatch.Elapsed.TotalMilliseconds, outputCount);
                effectiveProgress?.Report(new WorkflowProgress(
                    Name,
                    "Completed",
                    stopwatch.Elapsed,
                    outputCount,
                    GetStepProgresses(stopwatch.Elapsed)));
            }
            finally
            {
                WorkflowMetrics.DecrementActive(Name);
                PropagateActivityContextToSteps(default);
            }
        }

        private static async IAsyncEnumerable<TIn> ToAsyncEnumerable(IEnumerable<TIn> items)
        {
            foreach (var item in items)
            {
                yield return item;
            }

            await Task.CompletedTask;
        }

        private void PropagateActivityContextToSteps(ActivityContext context)
        {
            foreach (var step in Steps)
            {
                if (step is IWorkflowStepDiagnostics diagnostics)
                {
                    diagnostics.ParentActivityContext = context;
                }
            }
        }

        private async Task EnsureReadyForExecutionAsync(CancellationToken cancellationToken)
        {
            var isReady = Initialization.IsCompletedSuccessfully && Input is not null && !Completion.IsCompleted;

            if (isReady)
            {
                return;
            }

            if (AutoInitialize)
            {
                await InitializeAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
                return;
            }

            throw new InvalidOperationException($"Workflow '{Name}' must be initialized via InitializeAsync before executing.");
        }

        private void RecordWorkflowFault(
            Exception exception,
            Activity? activity,
            TimeSpan elapsed,
            long outputCount,
            IProgress<WorkflowProgress>? progress)
        {
            WorkflowMetrics.RecordFailure(Name, exception, elapsed.TotalMilliseconds);
            TraceSource.MarkFailed(activity, exception);
            progress?.Report(new WorkflowProgress(
                Name,
                "Faulted",
                elapsed,
                outputCount,
                GetStepProgresses(elapsed),
                exception.Message));
        }

        private string ResolveStepName(IDataflowBlock step)
        {
            if (ReferenceEquals(step, Input))
            {
                return "Input";
            }

            if (ReferenceEquals(step, Output))
            {
                return "Output";
            }

            if (step is IWorkflowStepDiagnostics diagnostics)
            {
                return diagnostics.StepName;
            }

            return step.GetType().Name;
        }
    }
}
