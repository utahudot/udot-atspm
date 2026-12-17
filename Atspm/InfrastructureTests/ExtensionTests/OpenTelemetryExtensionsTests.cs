#nullable enable

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ExtensionTests
{
    /// <summary>
    /// Unit tests for <see cref="OpenTelemetryExtensions"/> and <see cref="LoggerScopeExtensions"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class OpenTelemetryExtensionsTests
    {
        private sealed class CapturingLogger : ILogger
        {
            public List<object> CapturedScopes { get; } = [];
            public List<string> CapturedMessages { get; } = [];

            public IDisposable BeginScope<TState>(TState state) where TState : notnull
            {
                CapturedScopes.Add(state);
                return NoopDisposable.Instance;
            }

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                CapturedMessages.Add(formatter(state, exception));
            }

            private sealed class NoopDisposable : IDisposable
            {
                public static readonly NoopDisposable Instance = new();
                public void Dispose() { }
            }
        }

        [Fact]
        public void AddAtspmOpenTelemetry_DoesNothing_WhenOtlpEndpointIsMissing()
        {
            var services = new ServiceCollection();
            var config = new ConfigurationBuilder().AddInMemoryCollection([]).Build();

            services.AddAtspmOpenTelemetry(config, defaultServiceName: "Atspm.Test");

            Assert.Empty(services);
        }

        [Fact]
        public void ResolveServiceName_PrioritizesOtelServiceNameThenDefaultThenEntryAssembly()
        {
            var explicitConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["OTEL_SERVICE_NAME"] = "Custom.Otel.Name" })
                .Build();
            Assert.Equal("Custom.Otel.Name", OpenTelemetryExtensions.ResolveServiceName(explicitConfig, "Fallback.Name"));

            var emptyConfig = new ConfigurationBuilder().AddInMemoryCollection([]).Build();
            Assert.Equal("Fallback.Name", OpenTelemetryExtensions.ResolveServiceName(emptyConfig, "Fallback.Name"));
            Assert.False(string.IsNullOrWhiteSpace(OpenTelemetryExtensions.ResolveServiceName(emptyConfig)));
        }

        [Fact]
        public void WithScopeAttributes_WrapsLogCallsInKeyValueScope()
        {
            var inner = new CapturingLogger();
            var wrapped = inner.WithScopeAttributes(new Dictionary<string, string>
            {
                ["service"] = "EventAggregationHostedService",
                ["region"] = "us-west3"
            });

            wrapped.LogInformation("Started");

            Assert.Single(inner.CapturedMessages);
            Assert.Single(inner.CapturedScopes);
            var pairs = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(inner.CapturedScopes[0]);
            Assert.Contains(pairs, p => p.Key == "service" && Equals(p.Value, "EventAggregationHostedService"));
            Assert.Contains(pairs, p => p.Key == "region" && Equals(p.Value, "us-west3"));
        }
    }
}
