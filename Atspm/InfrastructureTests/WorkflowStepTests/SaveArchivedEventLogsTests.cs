#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests/SaveArchivedEventLogsTests.cs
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
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.ATSPM.Infrastructure.WorkflowSteps;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests
{
    /// <summary>
    /// Unit tests for <see cref="SaveArchivedEventLogs"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class SaveArchivedEventLogsTests
    {
        [Fact]
        public async Task Process_ValidCompressedLog_InvokesRepositoryAddOrUpdateAndForwardsOutput()
        {
            var repo = new Mock<IEventLogRepository>();
            repo.Setup(r => r.LookupAsync(It.IsAny<CompressedEventLogBase>()))
                .ReturnsAsync((CompressedEventLogBase)null);
            repo.Setup(r => r.AddAsync(It.IsAny<CompressedEventLogBase>()))
                .Returns(Task.CompletedTask);

            var services = new ServiceCollection();
            services.AddScoped(_ => repo.Object);
            await using var provider = services.BuildServiceProvider();

            var step = new SaveArchivedEventLogs(provider.GetRequiredService<IServiceScopeFactory>());
            var compressed = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 10,
                Start = new DateTime(2026, 12, 7, 13, 0, 0),
                End = new DateTime(2026, 12, 7, 14, 0, 0),
                DataType = typeof(IndianaEvent),
                Data = [new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = new DateTime(2026, 12, 7, 13, 5, 0) }]
            };

            await step.SendAsync(compressed);
            step.Complete();

            var outputs = new List<CompressedEventLogBase>();
            while (await step.OutputAvailableAsync())
            {
                outputs.Add(await step.ReceiveAsync());
            }

            await step.Completion;

            Assert.Single(outputs);
            Assert.Same(compressed, outputs[0]);
            repo.Verify(r => r.AddAsync(compressed), Times.Once);
        }

        [Fact]
        public async Task Process_ExistingCompressedLog_UpdatesExistingRecord()
        {
            var existing = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 10,
                Start = new DateTime(2026, 12, 7, 13, 0, 0),
                End = new DateTime(2026, 12, 7, 14, 0, 0),
                DataType = typeof(IndianaEvent),
                Data = [new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 1, Timestamp = new DateTime(2026, 12, 7, 13, 1, 0) }]
            };

            var incoming = new CompressedEventLogs<IndianaEvent>
            {
                LocationIdentifier = "7115",
                DeviceId = 10,
                Start = new DateTime(2026, 12, 7, 13, 0, 0),
                End = new DateTime(2026, 12, 7, 14, 0, 0),
                DataType = typeof(IndianaEvent),
                Data = [new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = new DateTime(2026, 12, 7, 13, 5, 0) }]
            };

            var repo = new Mock<IEventLogRepository>();
            repo.Setup(r => r.LookupAsync(incoming)).ReturnsAsync(existing);
            repo.Setup(r => r.UpdateAsync(It.IsAny<CompressedEventLogBase>())).Returns(Task.CompletedTask);

            var services = new ServiceCollection();
            services.AddScoped(_ => repo.Object);
            await using var provider = services.BuildServiceProvider();

            var step = new SaveArchivedEventLogs(provider.GetRequiredService<IServiceScopeFactory>());
            await step.SendAsync(incoming);
            step.Complete();

            var outputs = new List<CompressedEventLogBase>();
            while (await step.OutputAvailableAsync())
            {
                outputs.Add(await step.ReceiveAsync());
            }

            await step.Completion;

            Assert.Single(outputs);
            repo.Verify(r => r.UpdateAsync(It.IsAny<CompressedEventLogBase>()), Times.Once);
            repo.Verify(r => r.AddAsync(It.IsAny<CompressedEventLogBase>()), Times.Never);
        }

        [Fact]
        public async Task Process_CancelledToken_CancelsBlock()
        {
            var services = new ServiceCollection();
            await using var provider = services.BuildServiceProvider();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var step = new SaveArchivedEventLogs(
                provider.GetRequiredService<IServiceScopeFactory>(),
                new ExecutionDataflowBlockOptions { CancellationToken = cts.Token });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => step.Completion);
        }
    }
}
