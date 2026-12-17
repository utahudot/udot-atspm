#nullable enable

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Infrastructure.LogMessages;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.Toolkit.BaseClasses;
using Utah.Udot.Atspm.Toolkit.Tracing;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Utah.Udot.NetStandardToolkit.Common;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    /// <summary>
    /// Opt-in end-to-end telemetry tests that export real traces, metrics, and logs via OTLP
    /// to a local <c>grafana/otel-lgtm</c> container (<c>http://localhost:4317</c>).
    /// </summary>
    [Trait("Category", "EndToEnd")]
    [Trait("Feature", "Aggregation")]
    [Trait("Requires", "Docker")]
    public class OpenTelemetryEndToEndTests
    {
        private sealed class SampleReportService : ExecutableServiceBase<int, int>
        {
            public SampleReportService()
                : base(nameof(SampleReportService), autoInitialize: true)
            {
                SetMetadata("LocationId", "1001");
                SetMetadata("ReportType", "SmokeTest");
            }

            public bool ShouldFault { get; set; }

            protected override Task<int> ProcessAsync(
                int input,
                IProgress<Utah.Udot.Atspm.Toolkit.Common.ServiceProgress>? progress,
                CancellationToken cancellationToken = default)
            {
                if (ShouldFault)
                {
                    throw new InvalidOperationException("Intentional smoke-test fault for exception.type telemetry.");
                }

                return Task.FromResult(input * 2);
            }
        }

        [Fact]
        public async Task AddAtspmOpenTelemetry_ExportsWorkflowStepExecutableMetricsTracesAndLogs_ToLocalOtlp()
        {
            var configValues = new Dictionary<string, string?>
            {
                ["OTEL_SERVICE_NAME"] = "Atspm.EventLogUtility",
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://localhost:4317",
                ["OpenTelemetry:Tracing:Sources:0"] = WorkflowTrace.DefaultSourceName,
                ["OpenTelemetry:Tracing:Sources:1"] = WorkflowStepTrace.DefaultSourceName,
                ["OpenTelemetry:Tracing:Sources:2"] = ExecutableServiceTrace.DefaultSourceName,
                ["OpenTelemetry:Metrics:Meters:0"] = "Utah.Udot.Atspm.Toolkit.*",
                ["OpenTelemetry:Logging:Enabled"] = "true"
            };

            var mockAggregationRepo = new Mock<IAggregationRepository>();

            using var host = Host.CreateDefaultBuilder()
                .ConfigureAppConfiguration(cfg => cfg.AddInMemoryCollection(configValues))
                .ConfigureServices((ctx, services) =>
                {
                    services.AddSingleton(mockAggregationRepo.Object);
                    services.AddAtspmOpenTelemetry(ctx.Configuration);
                })
                .Build();

            await host.StartAsync();

            try
            {
                var logger = host.Services.GetRequiredService<ILogger<OpenTelemetryEndToEndTests>>();
                var hostedMessages = new HostedServiceLogMessages(logger, "SmokeTestHostedService");
                hostedMessages.StartingService("SmokeTestHostedService");

                var scopeFactory = host.Services.GetRequiredService<IServiceScopeFactory>();
                var start = new DateTime(2026, 1, 15, 8, 0, 0);
                var end = new DateTime(2026, 1, 15, 8, 30, 0);
                var timeline = new Timeline<StartEndRange>(start, end, TimeSpan.FromMinutes(15));

                await using var workflow = new AggregationWorkflow(
                    scopeFactory,
                    timeline,
                    parallelProcesses: 1,
                    cancellationToken: CancellationToken.None,
                    enablePerItemTracing: true);

                var location = new Location
                {
                    LocationIdentifier = "1001"
                };

                var approach = new Approach
                {
                    Id = 1,
                    Location = location,
                    ProtectedPhaseNumber = 2,
                    Detectors = []
                };

                var detector = new Detector
                {
                    Id = 1,
                    Approach = approach,
                    DetectorChannel = 1,
                    DetectionTypes = []
                };

                approach.Detectors.Add(detector);
                location.Approaches = [approach];

                var compressedEvents = new CompressedEventLogs<IndianaEvent>
                {
                    LocationIdentifier = "1001",
                    Start = start,
                    End = end,
                    Data =
                    [
                        new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(1), EventCode = 82, EventParam = 1 },
                        new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(2), EventCode = 82, EventParam = 1 },
                        new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(3), EventCode = 1, EventParam = 2 }
                    ]
                };

                var inputs = new[]
                {
                    Tuple.Create<Location, IEnumerable<CompressedEventLogBase>>(location, [compressedEvents])
                };

                var outputs = new List<CompressedAggregationBase>();
                await foreach (var output in workflow.ExecuteAsync(inputs))
                {
                    outputs.Add(output);
                }

                Assert.NotEmpty(outputs);

                await using var reportService = new SampleReportService();
                Assert.Equal(42, await reportService.ExecuteAsync(21));

                reportService.ShouldFault = true;
                await Assert.ThrowsAsync<InvalidOperationException>(() => reportService.ExecuteAsync(21));

                logger.LogInformation("Completed OpenTelemetry OTLP smoke test with {OutputCount} aggregated outputs.", outputs.Count);
            }
            finally
            {
                await host.StopAsync();
            }
        }
    }
}
