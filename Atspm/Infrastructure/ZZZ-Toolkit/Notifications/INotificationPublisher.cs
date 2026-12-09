#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Notifications
{
    /// <summary>
    /// Publishes domain-level <see cref="ServiceNotification"/> messages to matching topic subscribers.
    /// </summary>
    public interface INotificationPublisher
    {
        /// <summary>
        /// Publishes a notification to all subscribers whose topic pattern matches <see cref="ServiceNotification.Topic"/>.
        /// </summary>
        /// <param name="notification">The notification to publish.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task that completes when the notification has been accepted for delivery.</returns>
        Task PublishAsync(ServiceNotification notification, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Delivers a <see cref="ServiceNotification"/> to a specific external channel target (such as a Webhook URL, Apprise URL, ntfy topic, or email address).
    /// </summary>
    public interface INotificationChannel
    {
        /// <summary>
        /// Gets the channel type identifier (for example <c>Webhook</c>, <c>Apprise</c>, <c>Ntfy</c>, or <c>Email</c>).
        /// </summary>
        string ChannelType { get; }

        /// <summary>
        /// Sends the notification to the specified <paramref name="target"/>.
        /// </summary>
        /// <param name="notification">The notification payload to deliver.</param>
        /// <param name="target">The channel-specific destination address or URL.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A task that completes when delivery finishes.</returns>
        Task SendAsync(ServiceNotification notification, string target, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// A no-op <see cref="INotificationPublisher"/> implementation used when no notification backend is registered.
    /// </summary>
    public sealed class NullNotificationPublisher : INotificationPublisher
    {
        /// <summary>
        /// Gets the shared singleton instance of <see cref="NullNotificationPublisher"/>.
        /// </summary>
        public static NullNotificationPublisher Instance { get; } = new();

        private NullNotificationPublisher()
        {
        }

        /// <inheritdoc/>
        public Task PublishAsync(ServiceNotification notification, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(notification);
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Evaluates dot-delimited topic names against subscription patterns supporting <c>*</c> (single segment) and <c>#</c> (multi-segment) wildcards.
    /// </summary>
    public static class TopicMatcher
    {
        /// <summary>
        /// Determines whether <paramref name="topic"/> matches the dot-delimited subscription <paramref name="pattern"/>.
        /// </summary>
        /// <param name="topic">The published topic name (for example <c>eventlog.device.connection_error</c>).</param>
        /// <param name="pattern">The subscription pattern (for example <c>eventlog.*</c> or <c>eventlog.#</c>).</param>
        /// <returns><see langword="true"/> if the topic matches the pattern; otherwise <see langword="false"/>.</returns>
        public static bool IsMatch(string? topic, string? pattern)
        {
            if (string.IsNullOrWhiteSpace(topic) || string.IsNullOrWhiteSpace(pattern))
            {
                return false;
            }

            var topicSegments = topic.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var patternSegments = pattern.Split('.', StringSplitOptions.RemoveEmptyEntries);

            return MatchSegments(topicSegments, 0, patternSegments, 0);
        }

        private static bool MatchSegments(string[] topic, int tIndex, string[] pattern, int pIndex)
        {
            while (pIndex < pattern.Length)
            {
                var segment = pattern[pIndex];

                if (segment == "#")
                {
                    if (pIndex == pattern.Length - 1)
                    {
                        return true;
                    }

                    for (var nextT = tIndex; nextT <= topic.Length; nextT++)
                    {
                        if (MatchSegments(topic, nextT, pattern, pIndex + 1))
                        {
                            return true;
                        }
                    }

                    return false;
                }

                if (tIndex >= topic.Length)
                {
                    return false;
                }

                if (segment != "*" && !string.Equals(segment, topic[tIndex], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                tIndex++;
                pIndex++;
            }

            return tIndex == topic.Length;
        }
    }
}
