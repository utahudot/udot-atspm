#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowTests/SignalTimingPlansWorkflowTests.cs
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.InfrastructureTests.Fixtures;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowTests
{
    /// <summary>
    /// Integration tests for <see cref="SignalTimingPlansWorkflow"/> using an in-memory SQLite <see cref="AggregationContext"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "SignalTimingPlans")]
    public class SignalTimingPlansWorkflowTests : IClassFixture<EFContextFixture<AggregationContext>>
    {
        private readonly AggregationContext _context;
        private readonly Mock<IServiceScopeFactory> _mockScopeFactory;

        /// <summary>
        /// Initializes a new instance of <see cref="SignalTimingPlansWorkflowTests"/>.
        /// </summary>
        /// <param name="fixture">Database context fixture.</param>
        public SignalTimingPlansWorkflowTests(EFContextFixture<AggregationContext> fixture)
        {
            _context = fixture.Context;
            _context.SignalTimingPlans.RemoveRange(_context.SignalTimingPlans);
            _context.SaveChanges();

            var repo = new SignalTimingPlanEFRepository(_context, new Mock<ILogger<SignalTimingPlanEFRepository>>().Object);

            var mockProvider = new Mock<IServiceProvider>();
            mockProvider.Setup(x => x.GetService(typeof(ISignalTimingPlanRepository))).Returns(repo);

            var mockScope = new Mock<IServiceScope>();
            mockScope.Setup(x => x.ServiceProvider).Returns(mockProvider.Object);

            _mockScopeFactory = new Mock<IServiceScopeFactory>();
            _mockScopeFactory.Setup(x => x.CreateScope()).Returns(mockScope.Object);
        }

        [Fact]
        public async Task Workflow_TruncatesTimestampsToMicroseconds_BeforeReconcilingReplay()
        {
            const string location = "7178";
            var storedStart = new DateTime(2026, 11, 10, 21, 49, 22).AddTicks(6999990);
            var next = storedStart.AddMinutes(1);

            _context.SignalTimingPlans.Add(new SignalTimingPlan
            {
                LocationIdentifier = location,
                PlanNumber = 13,
                Start = storedStart,
                End = next.AddMinutes(1)
            });
            await _context.SaveChangesAsync();

            var workflow = new SignalTimingPlansWorkflow(_mockScopeFactory.Object, batchSize: 10, parallelProcesses: 1);
            await workflow.InitializeAsync();
            await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 13, Timestamp = storedStart.AddTicks(9) });
            await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 13, Timestamp = next.AddTicks(9) });
            workflow.Input.Complete();

            while (await workflow.Output.OutputAvailableAsync())
            {
                while (workflow.Output.TryReceive(out _)) { }
            }

            await workflow.Output.Completion;

            var rows = _context.SignalTimingPlans
                .AsNoTracking()
                .Where(p => p.LocationIdentifier == location)
                .OrderBy(p => p.Start)
                .ToList();

            Assert.Collection(rows,
                plan => Assert.Equal((storedStart, next), (plan.Start, plan.End)),
                plan => Assert.Equal((next, DateTime.MinValue), (plan.Start, plan.End)));
        }

        [Theory]
        [InlineData(false, 255)]
        [InlineData(true, 254)]
        public async Task Workflow_KeepsLastPlan_WhenSimultaneousPlanChangesOccur(bool repeatFirstPlan, short expectedPlan)
        {
            const string location = "7227";
            var start = new DateTime(2026, 11, 13, 12, 4, 23);
            var end = start.AddMilliseconds(6300);

            var workflow = new SignalTimingPlansWorkflow(_mockScopeFactory.Object, batchSize: 50000, parallelProcesses: 4);
            await workflow.InitializeAsync();
            await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 254, Timestamp = start });
            await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 255, Timestamp = start });
            if (repeatFirstPlan)
            {
                await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 254, Timestamp = start });
            }
            await workflow.Input.SendAsync(new IndianaEvent { LocationIdentifier = location, EventCode = 131, EventParam = 7, Timestamp = end });
            workflow.Input.Complete();

            while (await workflow.Output.OutputAvailableAsync())
            {
                while (workflow.Output.TryReceive(out _)) { }
            }

            await workflow.Output.Completion;

            var rows = _context.SignalTimingPlans
                .AsNoTracking()
                .Where(p => p.LocationIdentifier == location)
                .OrderBy(p => p.Start)
                .ToList();

            Assert.Collection(rows,
                plan => Assert.Equal((expectedPlan, start, end), (plan.PlanNumber, plan.Start, plan.End)),
                plan => Assert.Equal(((short)7, end, DateTime.MinValue), (plan.PlanNumber, plan.Start, plan.End)));

            var reportPlan = Assert.Single(new PlanService().GetPlans(location, start, end, rows));
            Assert.Equal(expectedPlan.ToString(), reportPlan.PlanNumber);
        }
    }
}
