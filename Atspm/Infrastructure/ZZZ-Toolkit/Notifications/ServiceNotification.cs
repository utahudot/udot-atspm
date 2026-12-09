#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Notifications
{
    /// <summary>
    /// Represents the severity level of a <see cref="ServiceNotification"/>.
    /// </summary>
    public enum NotificationSeverity
    {
        /// <summary>
        /// Informational summary or status notification.
        /// </summary>
        Info,

        /// <summary>
        /// Partial failure or degraded condition requiring attention.
        /// </summary>
        Warning,

        /// <summary>
        /// Operation or device failure.
        /// </summary>
        Error,

        /// <summary>
        /// System-wide or urgent failure requiring immediate intervention.
        /// </summary>
        Critical
    }

    /// <summary>
    /// Represents a domain-level notification published to a subscribable topic for delivery via webhooks, Apprise, ntfy, or email.
    /// </summary>
    /// <param name="Topic">Hierarchical topic name such as <c>eventlog.run.completed</c> or <c>eventlog.device.connection_error</c>.</param>
    /// <param name="SourceName">The logical name of the service or workflow that emitted the notification.</param>
    /// <param name="Severity">The severity level of the notification.</param>
    /// <param name="Title">A short headline suitable for push notifications or email subjects.</param>
    /// <param name="Summary">A human-readable summary of the event or run outcome.</param>
    /// <param name="Timestamp">The UTC timestamp when the notification was created.</param>
    /// <param name="Details">Optional structured domain payload (for example succeeded/failed device lists).</param>
    public sealed record ServiceNotification(
        string Topic,
        string SourceName,
        NotificationSeverity Severity,
        string Title,
        string Summary,
        DateTimeOffset Timestamp,
        IReadOnlyDictionary<string, object>? Details = null);
}
