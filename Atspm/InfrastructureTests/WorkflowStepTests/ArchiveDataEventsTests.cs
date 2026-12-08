#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests/ArchiveDataEventsTests.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.ATSPM.Infrastructure.WorkflowSteps;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.WorkflowStepTests
{
    /// <summary>
    /// Unit tests for <see cref="ArchiveDataEvents"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class ArchiveDataEventsTests
    {
        [Fact]
        public async Task Process_GroupsByLocationHourDeviceAndEventType()
        {
            var step = new ArchiveDataEvents();
            var device1 = new Device { Id = 10 };
            var device2 = new Device { Id = 20 };

            var batch = new[]
            {
                Tuple.Create<Device, EventLogModelBase>(device1, new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 1, Timestamp = new DateTime(2026, 12, 7, 13, 10, 0) }),
                Tuple.Create<Device, EventLogModelBase>(device1, new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = new DateTime(2026, 12, 7, 13, 45, 0) }),
                Tuple.Create<Device, EventLogModelBase>(device1, new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 3, Timestamp = new DateTime(2026, 12, 7, 14, 5, 0) }),
                Tuple.Create<Device, EventLogModelBase>(device2, new SpeedEvent { LocationIdentifier = "7115", DetectorId = "D1", Mph = 45, Kph = 72, Timestamp = new DateTime(2026, 12, 7, 13, 15, 0) })
            };

            await step.SendAsync(batch);
            step.Complete();

            var outputs = new List<CompressedEventLogBase>();
            while (await step.OutputAvailableAsync())
            {
                outputs.Add(await step.ReceiveAsync());
            }

            await step.Completion;

            Assert.Equal(3, outputs.Count);
            var hour13Indiana = Assert.IsType<CompressedEventLogs<IndianaEvent>>(outputs.Single(o => o.DeviceId == 10 && o.Start.Hour == 13));
            Assert.Equal(2, hour13Indiana.Data.Count);
            Assert.Equal("7115", hour13Indiana.LocationIdentifier);

            var hour14Indiana = Assert.IsType<CompressedEventLogs<IndianaEvent>>(outputs.Single(o => o.DeviceId == 10 && o.Start.Hour == 14));
            Assert.Single(hour14Indiana.Data);

            var speedGroup = Assert.IsType<CompressedEventLogs<SpeedEvent>>(outputs.Single(o => o.DeviceId == 20));
            Assert.Single(speedGroup.Data);
        }

        [Fact]
        public async Task Process_EmptyBatch_ProducesNoOutput()
        {
            var step = new ArchiveDataEvents();
            await step.SendAsync([]);
            step.Complete();

            Assert.False(await step.OutputAvailableAsync());
            await step.Completion;
        }

        [Fact]
        public async Task Process_CancelledToken_CancelsBlock()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var step = new ArchiveDataEvents(new ExecutionDataflowBlockOptions { CancellationToken = cts.Token });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => step.Completion);
        }
    }
}
