#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Infrastructure.WorkflowSteps;
using Utah.Udot.Atspm.Toolkit.Common;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Utah.Udot.NetStandardToolkit.Common;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "Aggregation")]
    public class AggregationWorkflowMigrationTests
    {
        private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
        {
            public void Report(T value) => handler(value);
        }

        [Fact]
        public async Task RestorArchivedEventsProcess_StandaloneExecuteAsync_TracksStepProgress()
        {
            var step = new RestorArchivedEventsProcess();
            var progressUpdates = new List<WorkflowStepProgress>();
            var reporter = new SynchronousProgress<WorkflowStepProgress>(p => progressUpdates.Add(p));

            var location = new Location { LocationIdentifier = "1001" };
            var input = Tuple.Create<Location, IEnumerable<CompressedEventLogBase>>(location, []);

            var result = await step.ExecuteAsync(input, reporter);

            Assert.Equal("1001", result.Item1.LocationIdentifier);
            Assert.Empty(result.Item2);
            Assert.Equal(1, step.ItemsPassed);
            Assert.Equal(0, step.ItemsFailed);
            Assert.Single(progressUpdates);
        }

        [Fact]
        public async Task ArchiveAggregationsProcess_StandaloneExecuteAsync_CompressesGroupedAggregations()
        {
            var step = new ArchiveAggregationsProcess();
            var agg = new DetectorEventCountAggregation
            {
                LocationIdentifier = "1001",
                Start = new DateTime(2026, 1, 15, 0, 0, 0),
                End = new DateTime(2026, 1, 15, 0, 15, 0),
                EventCount = 42
            };

            var results = new List<CompressedAggregationBase>();
            await foreach (var item in step.ExecuteAsync([agg]))
            {
                results.Add(item);
            }

            Assert.Single(results);
            Assert.Equal("1001", results[0].LocationIdentifier);
            Assert.Equal(1, step.ItemsPassed);
        }

        [Fact]
        public async Task AggregationWorkflow_InitializesAndTracksStepDiagnostics()
        {
            var services = new ServiceCollection().BuildServiceProvider();
            var scopeFactory = services.GetRequiredService<IServiceScopeFactory>();
            var timeline = new Timeline<StartEndRange>(
                new DateTime(2026, 1, 15, 0, 0, 0),
                new DateTime(2026, 1, 15, 1, 0, 0),
                TimeSpan.FromMinutes(15));

            await using var workflow = new AggregationWorkflow(scopeFactory, timeline, parallelProcesses: 1);

            await workflow.InitializeAsync();

            Assert.True(workflow.Initialization.IsCompletedSuccessfully);
            var statuses = workflow.GetStepStatuses();
            Assert.Contains(statuses, s => s.Name == nameof(RestorArchivedEventsProcess));
            Assert.Contains(statuses, s => s.Name == nameof(ArchiveAggregationsProcess));
            Assert.Contains(statuses, s => s.Name == nameof(SaveArchivedAggregationsProcess));
            Assert.Contains(statuses, s => s.Name == nameof(SaveSignalTimingPlansStep));

            var stepProgresses = workflow.GetStepProgresses(TimeSpan.Zero);
            Assert.Equal(4, stepProgresses.Count);
        }
    }
}
