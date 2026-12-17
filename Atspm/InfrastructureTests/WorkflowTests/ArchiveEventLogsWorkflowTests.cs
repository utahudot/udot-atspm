#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowTests/ArchiveEventLogsWorkflowTests.cs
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
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowTests
{
    /// <summary>
    /// Integration tests for <see cref="ArchiveEventLogsWorkflow"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "EventLogUtility")]
    public class ArchiveEventLogsWorkflowTests
    {
        [Fact]
        public async Task Workflow_BatchesCompressesAndPersistsEvents()
        {
            var saved = new List<CompressedEventLogBase>();
            var repo = new Mock<IEventLogRepository>();
            repo.Setup(r => r.LookupAsync(It.IsAny<CompressedEventLogBase>()))
                .ReturnsAsync((CompressedEventLogBase)null);
            repo.Setup(r => r.AddAsync(It.IsAny<CompressedEventLogBase>()))
                .Callback<CompressedEventLogBase>(saved.Add)
                .Returns(Task.CompletedTask);

            var services = new ServiceCollection();
            services.AddScoped(_ => repo.Object);
            await using var provider = services.BuildServiceProvider();

            var workflow = new ArchiveEventLogsWorkflow(provider.GetRequiredService<IServiceScopeFactory>(), batchSize: 10, parallelProcesses: 2);
            await workflow.InitializeAsync();

            var device = new Device { Id = 42 };
            await workflow.Input.SendAsync(Tuple.Create<Device, EventLogModelBase>(device, new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 1, Timestamp = new DateTime(2026, 12, 7, 13, 1, 0) }));
            await workflow.Input.SendAsync(Tuple.Create<Device, EventLogModelBase>(device, new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = new DateTime(2026, 12, 7, 13, 2, 0) }));
            workflow.Input.Complete();

            var outputs = new List<CompressedEventLogBase>();
            while (await workflow.Output.OutputAvailableAsync())
            {
                outputs.Add(await workflow.Output.ReceiveAsync());
            }

            await workflow.Output.Completion;

            Assert.Single(outputs);
            Assert.Single(saved);
            Assert.Equal(42, saved[0].DeviceId);
        }
    }
}
