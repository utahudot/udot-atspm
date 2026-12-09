#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Represents event data for a service initialization lifecycle event, including timing, outcome, and status.
    /// </summary>
    /// <param name="timestamp">The UTC timestamp when initialization transitioned or completed.</param>
    /// <param name="duration">The total time taken to initialize.</param>
    /// <param name="isSuccessful">Indicates whether initialization completed successfully.</param>
    /// <param name="status">The status of the initialization process.</param>
    public class InitializationEventArgs(DateTime timestamp, TimeSpan duration, bool isSuccessful, InitializationStatus status) : EventArgs
    {
        /// <summary>
        /// Gets the UTC timestamp of the initialization event.
        /// </summary>
        public DateTime Timestamp { get; } = timestamp;

        /// <summary>
        /// Gets the total duration of the initialization process.
        /// </summary>
        public TimeSpan Duration { get; } = duration;

        /// <summary>
        /// Gets a value indicating whether initialization completed successfully.
        /// </summary>
        public bool IsSuccessful { get; } = isSuccessful;

        /// <summary>
        /// Gets the status of the initialization process.
        /// </summary>
        public InitializationStatus Status { get; } = status;
    }
}
