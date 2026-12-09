#nullable enable

using System.Diagnostics;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Shared instrumentation naming constants and span helpers for the toolkit telemetry classes.
    /// </summary>
    public static class TelemetryConstants
    {
        /// <summary>
        /// The root instrumentation prefix shared by all toolkit <see cref="ActivitySource"/> and <see cref="System.Diagnostics.Metrics.Meter"/> names.
        /// </summary>
        public const string RootPrefix = "Utah.Udot.Services";

        /// <summary>
        /// Wildcard pattern for subscribing to all toolkit telemetry sources and meters in OpenTelemetry (<c>Utah.Udot.Services.*</c>).
        /// </summary>
        public const string WildcardFilter = "Utah.Udot.Services.*";

        internal static void MarkSpanFailed(Activity? activity, Exception exception)
        {
            if (activity is null)
            {
                return;
            }

            activity.SetStatus(ActivityStatusCode.Error, exception.Message);
            activity.SetTag("exception.type", exception.GetType().FullName);
            activity.SetTag("exception.message", exception.Message);
        }
    }
}
