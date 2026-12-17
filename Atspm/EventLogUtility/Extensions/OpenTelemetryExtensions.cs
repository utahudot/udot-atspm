#nullable enable

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Utah.Udot.Atspm.EventLogUtility.Extensions
{
    /// <summary>
    /// Extension methods for configuring OpenTelemetry from external configuration and standard <c>OTEL_*</c> environment variables.
    /// </summary>
    public static class OpenTelemetryExtensions
    {
        /// <summary>
        /// Registers OpenTelemetry tracing, metrics, and logging OTLP exporters when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured.
        /// </summary>
        /// <param name="services">The service collection to register OpenTelemetry with.</param>
        /// <param name="configuration">The application configuration containing <c>OTEL_*</c> keys and the optional <c>OpenTelemetry</c> section.</param>
        /// <param name="defaultServiceName">The fallback service name used when <c>OTEL_SERVICE_NAME</c> is not set.</param>
        /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
        public static IServiceCollection AddAtspmOpenTelemetry(
            this IServiceCollection services,
            IConfiguration configuration,
            string defaultServiceName = "Atspm.EventLogUtility")
        {
            var endpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return services;
            }

            var serviceName = configuration["OTEL_SERVICE_NAME"];
            if (string.IsNullOrWhiteSpace(serviceName))
            {
                serviceName = defaultServiceName;
            }

            var traceSources = configuration.GetSection("OpenTelemetry:Tracing:Sources").Get<string[]>() ?? [];
            var metricMeters = configuration.GetSection("OpenTelemetry:Metrics:Meters").Get<string[]>() ?? [];
            var loggingEnabled = configuration.GetValue("OpenTelemetry:Logging:Enabled", true);

            var otelBuilder = services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName));

            if (traceSources.Length > 0)
            {
                otelBuilder.WithTracing(t =>
                {
                    foreach (var source in traceSources)
                    {
                        if (!string.IsNullOrWhiteSpace(source))
                        {
                            t.AddSource(source);
                        }
                    }

                    t.AddOtlpExporter();
                });
            }

            if (metricMeters.Length > 0)
            {
                otelBuilder.WithMetrics(m =>
                {
                    foreach (var meter in metricMeters)
                    {
                        if (!string.IsNullOrWhiteSpace(meter))
                        {
                            m.AddMeter(meter);
                        }
                    }

                    m.AddOtlpExporter();
                });
            }

            if (loggingEnabled)
            {
                otelBuilder.WithLogging(l => l.AddOtlpExporter());
            }

            return services;
        }
    }
}
