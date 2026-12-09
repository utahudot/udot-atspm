#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Represents the current state of a service's initialization lifecycle.
    /// </summary>
    public enum InitializationStatus
    {
        /// <summary>
        /// Initialization has not yet started.
        /// </summary>
        NotStarted,

        /// <summary>
        /// Initialization is currently in progress.
        /// </summary>
        Initializing,

        /// <summary>
        /// Initialization completed successfully.
        /// </summary>
        Initialized,

        /// <summary>
        /// Initialization failed due to an error.
        /// </summary>
        Failed,

        /// <summary>
        /// Initialization was cancelled before completion.
        /// </summary>
        Cancelled
    }
}
