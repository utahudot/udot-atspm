#nullable enable

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Reflection;

namespace Utah.Udot.Atspm.Infrastructure.Extensions
{
    /// <summary>
    /// Extension methods for configuring cloud-agnostic OpenTelemetry tracing, metrics, and logging
    /// from external configuration and standard <c>OTEL_*</c> environment variables.
    /// </summary>
    public static class OpenTelemetryExtensions
    {
        /// <summary>
        /// Registers OpenTelemetry tracing, metrics, and logging OTLP exporters when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured,
        /// resolving the default service name from <see cref="HostBuilderContext.HostingEnvironment"/>.
        /// </summary>
        /// <param name="services">The service collection to register OpenTelemetry with.</param>
        /// <param name="host">The host builder context providing configuration and application name.</param>
        /// <param name="defaultServiceName">Optional fallback service name overriding <see cref="IHostEnvironment.ApplicationName"/> when <c>OTEL_SERVICE_NAME</c> is not set.</param>
        /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
        public static IServiceCollection AddAtspmOpenTelemetry(
            this IServiceCollection services,
            HostBuilderContext host,
            string? defaultServiceName = null)
        {
            ArgumentNullException.ThrowIfNull(host);

            var resolvedDefault = !string.IsNullOrWhiteSpace(defaultServiceName)
                ? defaultServiceName
                : host.HostingEnvironment?.ApplicationName;

            return services.AddAtspmOpenTelemetry(host.Configuration, resolvedDefault);
        }

        /// <summary>
        /// Registers OpenTelemetry tracing, metrics, and logging OTLP exporters when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured.
        /// </summary>
        /// <param name="services">The service collection to register OpenTelemetry with.</param>
        /// <param name="configuration">The application configuration containing <c>OTEL_*</c> keys and the optional <c>OpenTelemetry</c> section.</param>
        /// <param name="defaultServiceName">Optional fallback service name used when <c>OTEL_SERVICE_NAME</c> is not set.</param>
        /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
        public static IServiceCollection AddAtspmOpenTelemetry(
            this IServiceCollection services,
            IConfiguration configuration,
            string? defaultServiceName = null)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            var endpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return services;
            }

            var serviceName = ResolveServiceName(configuration, defaultServiceName);
            var serviceVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString();

            var traceSources = configuration.GetSection("OpenTelemetry:Tracing:Sources").Get<string[]>() ?? [];
            var metricMeters = configuration.GetSection("OpenTelemetry:Metrics:Meters").Get<string[]>() ?? [];
            var loggingEnabled = configuration.GetValue("OpenTelemetry:Logging:Enabled", true);

            var otelBuilder = services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName, serviceVersion: serviceVersion));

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
                otelBuilder.WithLogging(
                    l => l.AddOtlpExporter(),
                    o =>
                    {
                        o.IncludeFormattedMessage = true;
                        o.IncludeScopes = true;
                        o.ParseStateValues = true;
                    });
            }

            return services;
        }

        /// <summary>
        /// Resolves the OpenTelemetry service name from <c>OTEL_SERVICE_NAME</c>, <paramref name="defaultServiceName"/>,
        /// or the entry assembly name.
        /// </summary>
        /// <param name="configuration">The application configuration.</param>
        /// <param name="defaultServiceName">Optional fallback service name.</param>
        /// <returns>The resolved service name.</returns>
        public static string ResolveServiceName(IConfiguration configuration, string? defaultServiceName = null)
        {
            var configured = configuration["OTEL_SERVICE_NAME"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured;
            }

            if (!string.IsNullOrWhiteSpace(defaultServiceName))
            {
                return defaultServiceName;
            }

            return Assembly.GetEntryAssembly()?.GetName().Name
                ?? AppDomain.CurrentDomain.FriendlyName;
        }
    }
}
