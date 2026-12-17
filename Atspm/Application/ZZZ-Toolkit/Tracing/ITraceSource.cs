#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.Tracing
{
    /// <summary>
    /// Defines a standardized, strongly-typed OpenTelemetry-compatible trace source.
    /// </summary>
    public interface ITraceSource
    {
        /// <summary>
        /// Gets the instrumentation source name used to subscribe to this trace source in OpenTelemetry.
        /// </summary>
        string SourceName { get; }

        /// <summary>
        /// Gets the underlying <see cref="System.Diagnostics.ActivitySource"/> for creating spans.
        /// </summary>
        ActivitySource ActivitySource { get; }

        /// <summary>
        /// Marks an active trace span as errored and records exception attributes.
        /// </summary>
        /// <param name="activity">The active span, if any.</param>
        /// <param name="exception">The exception that caused the failure.</param>
        void MarkFailed(Activity? activity, Exception exception);

        /// <summary>
        /// Records a non-fatal handled exception as an <c>exception</c> event on the specified span without marking the span as fatally failed.
        /// </summary>
        /// <param name="activity">The active span, if any.</param>
        /// <param name="exception">The handled exception to record.</param>
        /// <param name="details">Optional contextual details describing the affected item or operation.</param>
        void RecordException(Activity? activity, Exception exception, string? details = null);
    }
}
