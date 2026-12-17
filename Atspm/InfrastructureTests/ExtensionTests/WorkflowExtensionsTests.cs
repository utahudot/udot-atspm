#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ExtensionTests/WorkflowExtensionsTests.cs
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
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Toolkit.Workflows;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ExtensionTests
{
    /// <summary>
    /// Unit tests for <see cref="WorkflowExtensions"/> and <see cref="DateTimeExtensions"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class WorkflowExtensionsTests
    {
        private sealed class RecordingWorkflow : WorkflowBase<int, int>
        {
            private readonly ConcurrentBag<int> _received;
            private TransformBlock<int, int> _passthrough;

            public RecordingWorkflow(ConcurrentBag<int> received)
            {
                _received = received;
            }

            protected override Task InstantiateStepsAsync(CancellationToken cancellationToken)
            {
                _passthrough = new TransformBlock<int, int>(i =>
                {
                    _received.Add(i);
                    return i;
                });

                return Task.CompletedTask;
            }

            protected override void AddStepsToTracker()
            {
                Steps.Add(_passthrough);
            }

            protected override void LinkSteps()
            {
                Input.LinkTo(_passthrough, new DataflowLinkOptions { PropagateCompletion = true });
                _passthrough.LinkTo(Output, new DataflowLinkOptions { PropagateCompletion = true });
            }
        }

        private sealed class StubInitializable : ISupportInitializeNotification
        {
            public bool IsInitialized { get; private set; }
            public event EventHandler Initialized;

            public void BeginInit() { }

            public void EndInit()
            {
                IsInitialized = true;
                Initialized?.Invoke(this, EventArgs.Empty);
            }
        }

        [Fact]
        public async Task BatchRunAsync_ChunksItemsRunsWorkflowsAndCompletes()
        {
            var received = new ConcurrentBag<int>();
            var workflowCount = 0;

            Func<WorkflowBase<int, int>> factory = () =>
            {
                Interlocked.Increment(ref workflowCount);
                return new RecordingWorkflow(received);
            };

            var source = Enumerable.Range(1, 10).ToAsyncEnumerable();

            await factory.BatchRunAsync(source, batchSize: 3, parallelInstances: 2, CancellationToken.None);

            Assert.Equal(4, workflowCount);
            Assert.Equal(10, received.Count);
            Assert.Equal(Enumerable.Range(1, 10), received.OrderBy(x => x));
        }

        [Fact]
        public async Task WhenInitialized_ReturnsImmediatelyWhenInitializedAndAwaitsWhenPending()
        {
            var alreadyInit = new StubInitializable();
            alreadyInit.EndInit();

            Assert.True(alreadyInit.WhenInitialized().IsCompletedSuccessfully);

            var pending = new StubInitializable();
            var task = pending.WhenInitialized();
            Assert.False(task.IsCompleted);

            pending.EndInit();
            await task;
            Assert.True(task.IsCompletedSuccessfully);
        }

        [Fact]
        public void DateTimeExtensions_Truncate_HandlesResolutionAndBoundaries()
        {
            var dt = new DateTime(2026, 12, 7, 13, 30, 45, DateTimeKind.Utc).AddTicks(1234567);

            Assert.Equal(DateTime.MinValue, DateTime.MinValue.Truncate(TimeSpan.FromSeconds(1)));
            Assert.Equal(DateTime.MaxValue, DateTime.MaxValue.Truncate(TimeSpan.FromSeconds(1)));
            Assert.Equal(dt, dt.Truncate(TimeSpan.Zero));

            var truncated = dt.Truncate(TimeSpan.FromTicks(10));
            Assert.Equal(DateTimeKind.Utc, truncated.Kind);
            Assert.Equal(0, truncated.Ticks % 10);
        }
    }
}
