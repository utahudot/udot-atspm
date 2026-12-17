#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.Tracing
{
    /// <summary>
    /// Provides strongly-typed trace spans for standalone executable services.
    /// </summary>
    public class ExecutableServiceTrace : TraceSourceBase
    {
        /// <summary>
        /// The default instrumentation source name for executable service traces.
        /// </summary>
        public const string DefaultSourceName = "Utah.Udot.Atspm.Toolkit.Executable";

        /// <summary>
        /// Gets the default shared <see cref="ExecutableServiceTrace"/> instance.
        /// </summary>
        public static ExecutableServiceTrace Default { get; } = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="ExecutableServiceTrace"/> class.
        /// </summary>
        /// <param name="sourceName">The instrumentation source name.</param>
        /// <param name="version">Optional semantic version of the instrumentation source.</param>
        public ExecutableServiceTrace(string sourceName = DefaultSourceName, string? version = null)
            : base(sourceName, version)
        {
        }

        /// <summary>
        /// Starts a trace span for an executable service run and attaches service metadata tags.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="metadata">Optional service metadata to attach as span tags.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is subscribed.</returns>
        public Activity? StartExecute(string serviceName, IReadOnlyDictionary<string, object>? metadata = null)
        {
            var activity = StartSpan($"{serviceName}.Execute", ActivityKind.Internal, metadata: metadata);
            activity?.SetTag("service.name", serviceName);
            return activity;
        }
    }
}
