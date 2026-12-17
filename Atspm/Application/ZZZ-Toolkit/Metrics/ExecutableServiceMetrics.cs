#nullable enable

using Microsoft.Extensions.Diagnostics.Metrics;
using System.Diagnostics.Metrics;

namespace Utah.Udot.Atspm.Toolkit.Metrics
{
    /// <summary>
    /// Tag dimensions for executable service metrics.
    /// </summary>
    public readonly struct ExecutableServiceTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExecutableServiceTag"/> struct.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        public ExecutableServiceTag(string serviceName)
        {
            ServiceName = serviceName;
        }

        /// <summary>
        /// Gets the logical name of the executable service.
        /// </summary>
        [TagName("service.name")]
        public string ServiceName { get; }
    }

    /// <summary>
    /// Tag dimensions for faulted executable service metrics.
    /// </summary>
    public readonly struct ExecutableServiceFaultTag
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExecutableServiceFaultTag"/> struct.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="exceptionType">The type name of the exception that caused the fault.</param>
        public ExecutableServiceFaultTag(string serviceName, string exceptionType)
        {
            ServiceName = serviceName;
            ExceptionType = exceptionType;
        }

        /// <summary>
        /// Gets the logical name of the executable service.
        /// </summary>
        [TagName("service.name")]
        public string ServiceName { get; }

        /// <summary>
        /// Gets the type name of the exception that caused the fault.
        /// </summary>
        [TagName("exception.type")]
        public string ExceptionType { get; }
    }

    /// <summary>
    /// Provides source-generated OpenTelemetry-compatible metrics for standalone executable services.
    /// </summary>
    public static partial class ExecutableServiceMetrics
    {
        /// <summary>
        /// Gets the meter name for executable service metrics.
        /// </summary>
        public const string MeterName = "Utah.Udot.Atspm.Toolkit.Executable";

        /// <summary>
        /// Gets the <see cref="System.Diagnostics.Metrics.Meter"/> used for executable service metrics.
        /// </summary>
        public static Meter Meter { get; } = new(MeterName);

        private static readonly ExecutableExecutionsCounter Executions = CreateExecutionsCounter(Meter);
        private static readonly ExecutableFaultsCounter Faults = CreateFaultsCounter(Meter);
        private static readonly ExecutableDurationHistogram DurationMs = CreateDurationHistogram(Meter);

        [Counter<long>(typeof(ExecutableServiceTag), Name = "executable.executions")]
        internal static partial ExecutableExecutionsCounter CreateExecutionsCounter(Meter meter);

        [Counter<long>(typeof(ExecutableServiceFaultTag), Name = "executable.faults")]
        internal static partial ExecutableFaultsCounter CreateFaultsCounter(Meter meter);

        [Histogram<double>(typeof(ExecutableServiceTag), Name = "executable.duration")]
        internal static partial ExecutableDurationHistogram CreateDurationHistogram(Meter meter);

        /// <summary>
        /// Records a successful executable service run.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="elapsedMs">The execution duration in milliseconds.</param>
        public static void RecordSuccess(string serviceName, double elapsedMs)
        {
            var tag = new ExecutableServiceTag(serviceName);
            Executions.Add(1, tag);
            DurationMs.Record(elapsedMs, tag);
        }

        /// <summary>
        /// Records a failed executable service run.
        /// </summary>
        /// <param name="serviceName">The logical name of the executable service.</param>
        /// <param name="exception">The exception thrown during execution.</param>
        /// <param name="elapsedMs">The elapsed duration prior to failure in milliseconds.</param>
        public static void RecordFailure(string serviceName, Exception exception, double elapsedMs)
        {
            Faults.Add(1, new ExecutableServiceFaultTag(serviceName, exception.GetType().Name));
            DurationMs.Record(elapsedMs, new ExecutableServiceTag(serviceName));
        }
    }
}
