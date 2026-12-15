#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests/DecodeDeviceDataTests.cs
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
using Utah.Udot.ATSPM.Infrastructure.WorkflowSteps;
using Utah.Udot.NetStandardToolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests
{
    /// <summary>
    /// Unit tests for <see cref="DecodeDeviceData"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class DecodeDeviceDataTests
    {
        private sealed class ScopeTrackingImporter : ExecutableServiceWithProgressAsyncBase<Tuple<Device, FileInfo>, Tuple<Device, EventLogModelBase>, ControllerDecodeProgress>, IEventLogImporter
        {
            public ScopeTrackingImporter() : base(true) { }

            public bool IsDisposed { get; private set; }
            public bool WasDisposedDuringEnumeration { get; private set; }

            public override bool CanExecute(Tuple<Device, FileInfo> parameter) => true;

            public override async IAsyncEnumerable<Tuple<Device, EventLogModelBase>> Execute(Tuple<Device, FileInfo> parameter, IProgress<ControllerDecodeProgress> progress = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
            {
                await Task.Yield();
                WasDisposedDuringEnumeration = IsDisposed;
                yield return Tuple.Create<Device, EventLogModelBase>(
                    parameter.Item1,
                    new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = DateTime.UtcNow });
            }

            protected override void DisposeManagedCode()
            {
                IsDisposed = true;
            }
        }

        [Fact]
        public async Task Process_KeepsScopeAliveUntilAsyncEnumerableCompletes()
        {
            var tracker = new ScopeTrackingImporter();
            var services = new ServiceCollection();
            services.AddScoped<IEventLogImporter>(_ => tracker);
            await using var provider = services.BuildServiceProvider();

            var step = new DecodeDeviceData(provider.GetRequiredService<IServiceScopeFactory>());
            var input = Tuple.Create(new Device { Id = 1 }, new FileInfo(Path.Combine(Path.GetTempPath(), "sample.dat")));

            await step.SendAsync(input);
            step.Complete();

            var outputs = new List<Tuple<Device, EventLogModelBase>>();
            while (await step.OutputAvailableAsync())
            {
                outputs.Add(await step.ReceiveAsync());
            }

            await step.Completion;

            Assert.Single(outputs);
            Assert.False(tracker.WasDisposedDuringEnumeration);
            Assert.True(tracker.IsDisposed);
        }

        [Fact]
        public async Task Process_NoRegisteredImporter_CompletesWithoutOutput()
        {
            var services = new ServiceCollection();
            await using var provider = services.BuildServiceProvider();

            var step = new DecodeDeviceData(provider.GetRequiredService<IServiceScopeFactory>());
            await step.SendAsync(Tuple.Create(new Device { Id = 1 }, new FileInfo(Path.Combine(Path.GetTempPath(), "sample.dat"))));
            step.Complete();

            Assert.False(await step.OutputAvailableAsync());
            await step.Completion;
        }

        [Fact]
        public async Task Process_CancelledToken_CancelsBlock()
        {
            var services = new ServiceCollection();
            await using var provider = services.BuildServiceProvider();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var step = new DecodeDeviceData(
                provider.GetRequiredService<IServiceScopeFactory>(),
                new ExecutionDataflowBlockOptions { CancellationToken = cts.Token });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => step.Completion);
        }
    }
}
