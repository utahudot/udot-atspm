#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowTests/DeviceEventLogWorkflowTests.cs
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

using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.Atspm.Services;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Utah.Udot.NetStandardToolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowTests
{
    /// <summary>
    /// Integration tests for <see cref="DeviceEventLogWorkflow"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "EventLogUtility")]
    public class DeviceEventLogWorkflowTests
    {
        private sealed class FakeDownloader : ExecutableServiceWithProgressAsyncBase<Device, Tuple<Device, FileInfo>, ControllerDownloadProgress>, IDeviceDownloader
        {
            public FakeDownloader() : base(true) { }

            public override bool CanExecute(Device parameter) => true;

            public override async IAsyncEnumerable<Tuple<Device, FileInfo>> Execute(Device parameter, IProgress<ControllerDownloadProgress> progress = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
            {
                await Task.CompletedTask;
                yield return Tuple.Create(parameter, new FileInfo(Path.Combine(Path.GetTempPath(), "f.dat")));
            }
        }

        private sealed class FakeImporter : ExecutableServiceWithProgressAsyncBase<Tuple<Device, FileInfo>, Tuple<Device, EventLogModelBase>, ControllerDecodeProgress>, IEventLogImporter
        {
            public FakeImporter() : base(true) { }

            public override bool CanExecute(Tuple<Device, FileInfo> parameter) => true;

            public override async IAsyncEnumerable<Tuple<Device, EventLogModelBase>> Execute(Tuple<Device, FileInfo> parameter, IProgress<ControllerDecodeProgress> progress = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
            {
                await Task.CompletedTask;
                yield return Tuple.Create<Device, EventLogModelBase>(
                    parameter.Item1,
                    new IndianaEvent { LocationIdentifier = "7115", EventCode = 131, EventParam = 3, Timestamp = new DateTime(2026, 12, 7, 13, 0, 0) });
                yield return Tuple.Create<Device, EventLogModelBase>(
                    parameter.Item1,
                    new SpeedEvent { LocationIdentifier = "7115", DetectorId = "D1", Mph = 40, Kph = 64, Timestamp = new DateTime(2026, 12, 7, 13, 1, 0) });
            }
        }

        [Fact]
        public async Task Workflow_FansOutToArchiveAndSignalTimingPlansAndCompletes()
        {
            var archivedLogs = new ConcurrentBag<CompressedEventLogBase>();
            var savedPlans = new ConcurrentBag<SignalTimingPlan>();

            var eventRepo = new Mock<IEventLogRepository>();
            eventRepo.Setup(r => r.LookupAsync(It.IsAny<CompressedEventLogBase>()))
                .ReturnsAsync((CompressedEventLogBase)null);
            eventRepo.Setup(r => r.AddAsync(It.IsAny<CompressedEventLogBase>()))
                .Callback<CompressedEventLogBase>(archivedLogs.Add)
                .Returns(Task.CompletedTask);

            var planRepo = new Mock<ISignalTimingPlanRepository>();
            planRepo.Setup(r => r.GetPlansInWindowAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);
            planRepo.Setup(r => r.LookupAsync(It.IsAny<SignalTimingPlan>()))
                .ReturnsAsync((SignalTimingPlan)null);
            planRepo.Setup(r => r.AddAsync(It.IsAny<SignalTimingPlan>()))
                .Callback<SignalTimingPlan>(savedPlans.Add)
                .Returns(Task.CompletedTask);

            var services = new ServiceCollection();
            services.AddScoped<IDeviceDownloader, FakeDownloader>();
            services.AddScoped<IEventLogImporter, FakeImporter>();
            services.AddScoped(_ => eventRepo.Object);
            services.AddScoped(_ => planRepo.Object);
            await using var provider = services.BuildServiceProvider();

            var workflow = new DeviceEventLogWorkflow(provider.GetRequiredService<IServiceScopeFactory>(), batchSize: 10, parallelProcesses: 2);
            await workflow.InitializeAsync();
            workflow.Output.LinkTo(DataflowBlock.NullTarget<Tuple<Device, EventLogModelBase>>());

            await workflow.Input.SendAsync(new Device { Id = 7, DeviceIdentifier = "7115" });
            workflow.Input.Complete();

            await workflow.Output.Completion;

            Assert.Equal(2, archivedLogs.Count);
            Assert.Single(savedPlans);
            Assert.Equal(3, savedPlans.ToArray()[0].PlanNumber);
        }

        [Fact]
        public async Task Workflow_CancelledToken_CancelsDownstreamAndOutput()
        {
            var services = new ServiceCollection();
            await using var provider = services.BuildServiceProvider();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var workflow = new DeviceEventLogWorkflow(provider.GetRequiredService<IServiceScopeFactory>(), batchSize: 10, parallelProcesses: 2, cancellationToken: cts.Token);
            await workflow.InitializeAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.Output.Completion);
        }
    }
}
