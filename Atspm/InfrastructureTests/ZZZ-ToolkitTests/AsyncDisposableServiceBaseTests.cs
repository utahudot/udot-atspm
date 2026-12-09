#nullable enable

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class AsyncDisposableServiceBaseTests
    {
        private sealed class TestAsyncDisposableService(string name = "", CancellationToken token = default)
            : AsyncDisposableServiceBase(name, token)
        {
            public List<string> DisposalOrder { get; } = [];
            public int AsyncDisposeCount { get; private set; }
            public int ManagedDisposeCount { get; private set; }

            protected override async ValueTask DisposeAsyncCore(CancellationToken cancellationToken)
            {
                await Task.Delay(10, cancellationToken);
                AsyncDisposeCount++;
                DisposalOrder.Add("Async");
            }

            protected override void DisposeManaged()
            {
                ManagedDisposeCount++;
                DisposalOrder.Add("Managed");
                base.DisposeManaged();
            }
        }

        [Fact]
        public async Task DisposeAsync_RunsAsyncCoreBeforeManaged_AndIsIdempotent()
        {
            var service = new TestAsyncDisposableService("AsyncSvc");

            await service.DisposeAsync();
            await service.DisposeAsync();

            Assert.True(service.IsDisposed);
            Assert.Equal(1, service.AsyncDisposeCount);
            Assert.Equal(1, service.ManagedDisposeCount);
            Assert.Equal(["Async", "Managed"], service.DisposalOrder);
        }

        [Fact]
        public async Task DisposeAsync_HandlesConcurrentCallsWithoutThrowing()
        {
            var service = new TestAsyncDisposableService();

            await Task.WhenAll(
                service.DisposeAsync().AsTask(),
                service.DisposeAsync().AsTask(),
                service.DisposeAsync().AsTask());

            Assert.True(service.IsDisposed);
            Assert.Equal(1, service.AsyncDisposeCount);
            Assert.Equal(1, service.ManagedDisposeCount);
        }

        [Fact]
        public async Task DisposeAsync_SkipsAsyncCore_WhenAlreadySynchronouslyDisposed()
        {
            var service = new TestAsyncDisposableService();

            service.Dispose();
            await service.DisposeAsync();

            Assert.True(service.IsDisposed);
            Assert.Equal(0, service.AsyncDisposeCount);
            Assert.Equal(1, service.ManagedDisposeCount);
        }
    }
}
