#nullable enable

using Microsoft.Extensions.Logging;

namespace Utah.Udot.Atspm.Infrastructure.Extensions
{
    /// <summary>
    /// Extension methods for attaching structured, cloud-agnostic logging scope attributes to <see cref="ILogger"/> instances.
    /// </summary>
    public static class LoggerScopeExtensions
    {
        /// <summary>
        /// Returns an <see cref="ILogger"/> wrapper that attaches the specified string key-value pairs as a logging scope on every log entry.
        /// When OpenTelemetry logging is configured with <c>IncludeScopes = true</c>, each entry is exported as a structured log attribute.
        /// </summary>
        /// <param name="logger">The underlying logger instance.</param>
        /// <param name="attributes">The key-value attributes to attach to every log entry.</param>
        /// <returns>A wrapped <see cref="ILogger"/> that applies the scope attributes on each log call.</returns>
        public static ILogger WithScopeAttributes(this ILogger logger, IReadOnlyDictionary<string, string> attributes)
        {
            ArgumentNullException.ThrowIfNull(logger);
            ArgumentNullException.ThrowIfNull(attributes);

            if (attributes.Count == 0)
            {
                return logger;
            }

            var pairs = new KeyValuePair<string, object?>[attributes.Count];
            var index = 0;
            foreach (var kvp in attributes)
            {
                pairs[index++] = new KeyValuePair<string, object?>(kvp.Key, kvp.Value);
            }

            return new ScopedAttributeLogger(logger, pairs);
        }

        /// <summary>
        /// Returns an <see cref="ILogger"/> wrapper that attaches the specified object key-value pairs as a logging scope on every log entry.
        /// </summary>
        /// <param name="logger">The underlying logger instance.</param>
        /// <param name="attributes">The key-value attributes to attach to every log entry.</param>
        /// <returns>A wrapped <see cref="ILogger"/> that applies the scope attributes on each log call.</returns>
        public static ILogger WithScopeAttributes(this ILogger logger, IReadOnlyDictionary<string, object?> attributes)
        {
            ArgumentNullException.ThrowIfNull(logger);
            ArgumentNullException.ThrowIfNull(attributes);

            if (attributes.Count == 0)
            {
                return logger;
            }

            var pairs = new KeyValuePair<string, object?>[attributes.Count];
            var index = 0;
            foreach (var kvp in attributes)
            {
                pairs[index++] = new KeyValuePair<string, object?>(kvp.Key, kvp.Value);
            }

            return new ScopedAttributeLogger(logger, pairs);
        }

        private sealed class ScopedAttributeLogger(ILogger inner, IReadOnlyList<KeyValuePair<string, object?>> attributes) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
                => inner.BeginScope(state);

            public bool IsEnabled(LogLevel logLevel)
                => inner.IsEnabled(logLevel);

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (!inner.IsEnabled(logLevel))
                {
                    return;
                }

                using (inner.BeginScope(attributes))
                {
                    inner.Log(logLevel, eventId, state, exception, formatter);
                }
            }
        }
    }
}
