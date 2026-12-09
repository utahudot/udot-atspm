#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses;
using Utah.Udot.Atspm.Infrastructure.Toolkit.Common;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class InitializableServiceBaseTests
    {
        private sealed class ConfigurableInitializableService(string name = "", CancellationToken token = default)
            : InitializableServiceBase(name, token)
        {
            public bool InitCalled { get; private set; }
            public bool CleanupCalled { get; private set; }
            public bool ShouldFail { get; set; }
            public bool ShouldBlock { get; set; }
            public InitializationStatus? StatusObservedDuringInit { get; private set; }
            public TaskCompletionSource? Blocker { get; set; }

            protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
            {
                InitCalled = true;
                StatusObservedDuringInit = InitializationInfo.Status;

                if (Blocker is not null)
                {
                    await Blocker.Task.WaitAsync(cancellationToken);
                }

                if (ShouldBlock)
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }

                if (ShouldFail)
                {
                    throw new InvalidOperationException("Simulated failure");
                }

                await Task.Delay(15, cancellationToken);
            }

            protected override Task CleanupBeforeReinitializeAsync()
            {
                CleanupCalled = true;
                return Task.CompletedTask;
            }
        }

        [Fact]
        public async Task InitializeAsync_Succeeds_SetsInitializingStateAndFiresEvent()
        {
            await using var service = new ConfigurableInitializableService("InitSvc");
            InitializationEventArgs? captured = null;
            service.Initialized += (_, args) => captured = args;

            await service.InitializeAsync();

            Assert.Equal("InitSvc", service.Name);
            Assert.True(service.InitCalled);
            Assert.Equal(InitializationStatus.Initializing, service.StatusObservedDuringInit);
            Assert.True(service.Initialization.IsCompletedSuccessfully);
            Assert.Equal(InitializationStatus.Initialized, service.InitializationInfo.Status);
            Assert.True(service.InitializationInfo.IsSuccessful);
            Assert.NotNull(captured);
            Assert.Equal(InitializationStatus.Initialized, captured.Status);
        }

        [Fact]
        public async Task InitializeAsync_WithPreCancelledToken_SetsCancelledStatusAndFiresEvent()
        {
            await using var service = new ConfigurableInitializableService();
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            InitializationEventArgs? captured = null;
            service.Initialized += (_, args) => captured = args;

            var ex = await Record.ExceptionAsync(() => service.InitializeAsync(cancellationToken: cts.Token));

            Assert.IsAssignableFrom<OperationCanceledException>(ex);
            Assert.False(service.InitCalled);
            Assert.True(service.Initialization.IsCanceled);
            Assert.Equal(InitializationStatus.Cancelled, service.InitializationInfo.Status);
            Assert.NotNull(captured);
            Assert.Equal(InitializationStatus.Cancelled, captured.Status);
        }

        [Fact]
        public async Task InitializeAsync_RespectsTimeout()
        {
            await using var service = new ConfigurableInitializableService { ShouldBlock = true };

            var ex = await Record.ExceptionAsync(() => service.InitializeAsync(timeout: TimeSpan.FromMilliseconds(25)));

            Assert.IsAssignableFrom<OperationCanceledException>(ex);
            Assert.True(service.Initialization.IsCanceled);
            Assert.Equal(InitializationStatus.Cancelled, service.InitializationInfo.Status);
        }

        [Fact]
        public async Task InitializeAsync_RejectsConcurrentCallImmediately()
        {
            var blocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var service = new ConfigurableInitializableService { Blocker = blocker };

            var first = service.InitializeAsync();

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.InitializeAsync());
            Assert.Equal("Service is already initializing.", ex.Message);

            blocker.SetResult();
            await first;
        }

        [Fact]
        public async Task InitializeAsync_SupportsReinitializationWithCleanup()
        {
            await using var service = new ConfigurableInitializableService();

            await service.InitializeAsync();
            var firstTask = service.Initialization;

            await service.InitializeAsync();
            var secondTask = service.Initialization;

            Assert.NotSame(firstTask, secondTask);
            Assert.True(service.CleanupCalled);
            Assert.True(secondTask.IsCompletedSuccessfully);
        }

        [Fact]
        public async Task InitializeAsync_FaultsTaskAndSetsFailedStatus_OnException()
        {
            await using var service = new ConfigurableInitializableService { ShouldFail = true };

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.InitializeAsync());

            Assert.True(service.Initialization.IsFaulted);
            Assert.Equal(InitializationStatus.Failed, service.InitializationInfo.Status);
            Assert.False(service.InitializationInfo.IsSuccessful);
        }

        [Fact]
        public async Task DisposeAsync_CancelsActiveInitializationAndDoesNotDoubleDispose()
        {
            var service = new ConfigurableInitializableService { ShouldBlock = true };
            service.DefaultTimeout = Timeout.InfiniteTimeSpan;

            var initTask = service.InitializeAsync();
            await Task.Delay(25);

            await service.DisposeAsync();

            var ex = await Record.ExceptionAsync(() => initTask);
            Assert.IsAssignableFrom<OperationCanceledException>(ex);
            Assert.True(service.IsDisposed);
            await Assert.ThrowsAsync<ObjectDisposedException>(() => service.InitializeAsync());
        }

        [Fact]
        public async Task InitializedEvent_NotifiesRemainingSubscribers_WhenOneThrows()
        {
            await using var service = new ConfigurableInitializableService();
            var calls = new List<string>();
            service.Initialized += (_, _) => throw new InvalidOperationException("Boom");
            service.Initialized += (_, _) => calls.Add("second");

            await service.InitializeAsync();

            Assert.Equal(["second"], calls);
        }
    }
}
