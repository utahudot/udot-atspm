#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowTests/ImportEventLogsWorkflowTests.cs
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
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Services;
using Utah.Udot.ATSPM.Infrastructure.Workflows;
using Utah.Udot.NetStandardToolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowTests
{
    /// <summary>
    /// Integration tests for <see cref="ImportEventLogsWorkflow"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "EventLogUtility")]
    public class ImportEventLogsWorkflowTests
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
                    new IndianaEvent { LocationIdentifier = "7115", EventCode = 131, EventParam = 2, Timestamp = new DateTime(2026, 12, 7, 13, 0, 0) });
            }
        }

        [Fact]
        public async Task Workflow_FlowsDeviceThroughDownloadAndDecodeToOutput()
        {
            var services = new ServiceCollection();
            services.AddScoped<IDeviceDownloader, FakeDownloader>();
            services.AddScoped<IEventLogImporter, FakeImporter>();
            await using var provider = services.BuildServiceProvider();

            var workflow = new ImportEventLogsWorkflow(provider.GetRequiredService<IServiceScopeFactory>(), parallelProcesses: 2);
            await workflow.InitializeAsync();

            await workflow.Input.SendAsync(new Device { Id = 1, DeviceIdentifier = "7115" });
            workflow.Input.Complete();

            var outputs = new List<Tuple<Device, EventLogModelBase>>();
            while (await workflow.Output.OutputAvailableAsync())
            {
                outputs.Add(await workflow.Output.ReceiveAsync());
            }

            await workflow.Output.Completion;

            Assert.Single(outputs);
            var ev = Assert.IsType<IndianaEvent>(outputs[0].Item2);
            Assert.Equal(131, ev.EventCode);
        }

        [Fact]
        public async Task Workflow_CancelledToken_CancelsCompletion()
        {
            var services = new ServiceCollection();
            await using var provider = services.BuildServiceProvider();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var workflow = new ImportEventLogsWorkflow(provider.GetRequiredService<IServiceScopeFactory>(), parallelProcesses: 2, cancellationToken: cts.Token);
            await workflow.InitializeAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.Output.Completion);
        }
    }
}
