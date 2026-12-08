#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.HostedServiceTests/DeviceEventLogHostedServiceTests.cs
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Configuration;
using Utah.Udot.Atspm.Infrastructure.Services.HostedServices;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Services;
using Utah.Udot.NetStandardToolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.HostedServiceTests
{
    /// <summary>
    /// Unit tests for <see cref="DeviceEventLogHostedService"/>.
    /// </summary>
    public class DeviceEventLogHostedServiceTests
    {
        private sealed class CountingDownloader : ExecutableServiceWithProgressAsyncBase<Device, Tuple<Device, FileInfo>, ControllerDownloadProgress>, IDeviceDownloader
        {
            private readonly Action<Device> _onExecute;

            public CountingDownloader(Action<Device> onExecute) : base(true)
            {
                _onExecute = onExecute;
            }

            public override bool CanExecute(Device parameter) => true;

            public override async IAsyncEnumerable<Tuple<Device, FileInfo>> Execute(Device parameter, IProgress<ControllerDownloadProgress> progress = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
            {
                _onExecute(parameter);
                await Task.CompletedTask;
                yield break;
            }
        }

        [Fact]
        public async Task Process_QueriesDevicesOnceAndProcessesAllEnabledDevices()
        {
            var devices = Enumerable.Range(1, 20).Select(i => new Device
            {
                Id = i,
                DeviceIdentifier = i.ToString(),
                LoggingEnabled = true,
                DeviceType = DeviceTypes.SignalController,
                DeviceStatus = DeviceStatus.Active,
                Location = new Location { LocationIdentifier = i.ToString() },
                DeviceConfiguration = new DeviceConfiguration { Protocol = TransportProtocols.Ftp }
            }).ToList();

            var getListCalls = 0;
            var repo = new Mock<IDeviceRepository>();
            repo.Setup(r => r.GetList()).Returns(() =>
            {
                getListCalls++;
                return devices.AsQueryable();
            });

            var processedCount = 0;
            var services = new ServiceCollection();
            services.AddScoped(_ => repo.Object);
            services.AddScoped<IDeviceDownloader>(_ => new CountingDownloader(_ => Interlocked.Increment(ref processedCount)));

            await using var provider = services.BuildServiceProvider();
            var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

            var options = Options.Create(new DeviceEventLoggingConfiguration
            {
                WorkflowBatchSize = 4,
                ParallelProcesses = 2,
                ProcessingBatchSize = 100
            });

            var sut = new DeviceEventLogHostedService(
                new Mock<ILogger<DeviceEventLogHostedService>>().Object,
                scopeFactory,
                options);

            await using var scope = scopeFactory.CreateAsyncScope();
            await sut.Process(scope, Stopwatch.StartNew(), CancellationToken.None);

            Assert.Equal(1, getListCalls);
            Assert.Equal(20, processedCount);
        }
    }
}
