#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Analysis.Workflows;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Toolkit.Common;
using Utah.Udot.NetStandardToolkit.Common;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "Aggregation")]
    public class AggregateWorkflowMigrationTests
    {
        private static (AggregationWorkflowOptions Options, Tuple<Location, IEnumerable<EventLogModelBase>> Input) CreateSampleInput()
        {
            var start = new DateTime(2026, 1, 15, 8, 0, 0);
            var end = new DateTime(2026, 1, 15, 8, 30, 0);
            var options = new AggregationWorkflowOptions
            {
                Timeline = new Timeline<StartEndRange>(start, end, TimeSpan.FromMinutes(15)),
                MaxDegreeOfParallelism = 1
            };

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

            var events = new List<EventLogModelBase>
            {
                new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(1), EventCode = 82, EventParam = 1 },
                new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(2), EventCode = 82, EventParam = 1 },
                new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(3), EventCode = 1, EventParam = 2 },
                new IndianaEvent { LocationIdentifier = "1001", Timestamp = start.AddMinutes(4), EventCode = 131, EventParam = 1 }
            };

            return (options, Tuple.Create<Location, IEnumerable<EventLogModelBase>>(location, events));
        }

        [Fact]
        public async Task AllTenChildAggregateWorkflows_InitializeExecuteAndDisposeCleanly()
        {
            var (options, input) = CreateSampleInput();

            await VerifyWorkflowAsync(new AggregateApproachSplitFailWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregateDetectorEventCountWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePedestrianPhasesWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePhaseCyclesWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePhaseSplitMonitorWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePhaseTerminationsWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePreemptionWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregatePriorityWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregateSignalEventCountWorkflow(options), input);
            await VerifyWorkflowAsync(new AggregateSignalTimingPlansWorkflow(options), input);
        }

        [Fact]
        public async Task AggregationWorkflowBase_AllowsNullOptionsWithoutThrowing()
        {
            await using var workflow = new AggregateSignalTimingPlansWorkflow(options: null);

            await workflow.InitializeAsync();

            Assert.True(workflow.Initialization.IsCompletedSuccessfully);
            Assert.NotEmpty(workflow.Steps);
        }

        private static async Task VerifyWorkflowAsync<TOut>(
            Utah.Udot.Atspm.Toolkit.Workflows.WorkflowBase<Tuple<Location, IEnumerable<EventLogModelBase>>, TOut> workflow,
            Tuple<Location, IEnumerable<EventLogModelBase>> input)
        {
            await using (workflow)
            {
                await workflow.InitializeAsync();
                Assert.True(workflow.Initialization.IsCompletedSuccessfully);

                var outputCount = 0;
                await foreach (var _ in workflow.ExecuteAsync(input))
                {
                    outputCount++;
                }

                Assert.Equal(1, outputCount);
                Assert.True(workflow.Completion.IsCompletedSuccessfully);
            }
        }
    }
}
