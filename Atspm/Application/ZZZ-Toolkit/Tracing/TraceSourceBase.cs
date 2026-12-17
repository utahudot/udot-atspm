#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Toolkit.Tracing
{
    /// <summary>
    /// Provides a standardized base class for strongly-typed OpenTelemetry-compatible trace objects.
    /// </summary>
    public abstract class TraceSourceBase : ITraceSource
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TraceSourceBase"/> class.
        /// </summary>
        /// <param name="sourceName">The instrumentation source name used to subscribe to this trace source.</param>
        /// <param name="version">Optional semantic version of the instrumentation source.</param>
        protected TraceSourceBase(string sourceName, string? version = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

            SourceName = sourceName;
            ActivitySource = new ActivitySource(sourceName, version);
        }

        /// <inheritdoc/>
        public string SourceName { get; }

        /// <inheritdoc/>
        public ActivitySource ActivitySource { get; }

        /// <summary>
        /// Starts a new trace span and attaches any supplied metadata tags.
        /// </summary>
        /// <param name="spanName">The operation name for the span.</param>
        /// <param name="kind">The <see cref="ActivityKind"/> of the span.</param>
        /// <param name="parentContext">Optional explicit parent <see cref="ActivityContext"/> for cross-thread propagation.</param>
        /// <param name="metadata">Optional service metadata to attach under <c>service.metadata.*</c> tags.</param>
        /// <returns>The started <see cref="Activity"/>, or <see langword="null"/> if no listener is subscribed.</returns>
        protected Activity? StartSpan(
            string spanName,
            ActivityKind kind = ActivityKind.Internal,
            ActivityContext parentContext = default,
            IReadOnlyDictionary<string, object>? metadata = null)
        {
            var activity = parentContext != default
                ? ActivitySource.StartActivity(spanName, kind, parentContext)
                : ActivitySource.StartActivity(spanName, kind);

            ApplyMetadata(activity, metadata);
            return activity;
        }

        /// <summary>
        /// Attaches key-value service metadata as <c>service.metadata.*</c> tags on the specified span.
        /// </summary>
        /// <param name="activity">The target span, if any.</param>
        /// <param name="metadata">The metadata entries to attach.</param>
        protected static void ApplyMetadata(Activity? activity, IReadOnlyDictionary<string, object>? metadata)
        {
            if (activity is null || metadata is null)
            {
                return;
            }

            foreach (var (key, value) in metadata)
            {
                activity.SetTag($"service.metadata.{key}", value);
            }
        }

        /// <inheritdoc/>
        public virtual void MarkFailed(Activity? activity, Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            if (activity is null)
            {
                return;
            }

            activity.SetStatus(ActivityStatusCode.Error, exception.Message);
            activity.SetTag("exception.type", exception.GetType().FullName);
            activity.SetTag("exception.message", exception.Message);
        }

        /// <inheritdoc/>
        public virtual void RecordException(Activity? activity, Exception exception, string? details = null)
        {
            ArgumentNullException.ThrowIfNull(exception);

            if (activity is null)
            {
                return;
            }

            var tags = new ActivityTagsCollection
            {
                { "exception.type", exception.GetType().FullName },
                { "exception.message", exception.Message }
            };

            if (!string.IsNullOrWhiteSpace(details))
            {
                tags.Add("error.details", details);
            }

            activity.AddEvent(new ActivityEvent("exception", tags: tags));
        }
    }
}
