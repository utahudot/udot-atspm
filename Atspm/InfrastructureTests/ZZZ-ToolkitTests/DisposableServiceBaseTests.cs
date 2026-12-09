#nullable enable

using System;
using Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class DisposableServiceBaseTests
    {
        private sealed class TestDisposableService(string name = "") : DisposableServiceBase(name)
        {
            public int ManagedDisposeCount { get; private set; }
            public int UnmanagedDisposeCount { get; private set; }

            public void AddMetadata(string key, object value) => SetMetadata(key, value);

            public void GuardDisposed() => ThrowIfDisposed();

            protected override void DisposeManaged() => ManagedDisposeCount++;

            protected override void DisposeUnmanaged() => UnmanagedDisposeCount++;
        }

        [Fact]
        public void Name_DefaultsToConcreteTypeName_WhenNotSpecified()
        {
            using var service = new TestDisposableService();

            Assert.Equal(nameof(TestDisposableService), service.Name);
        }

        [Fact]
        public void Name_ReturnsCustomName_WhenSpecified()
        {
            using var service = new TestDisposableService("CustomService");

            Assert.Equal("CustomService", service.Name);
        }

        [Fact]
        public void SetMetadata_ExposesEntriesViaReadOnlyMetadata()
        {
            using var service = new TestDisposableService();

            service.AddMetadata("Version", 2);

            Assert.Equal(2, service.Metadata["Version"]);
        }

        [Fact]
        public void Dispose_CallsBothManagedAndUnmanagedOnce_AndSetsIsDisposed()
        {
            var service = new TestDisposableService();

            service.Dispose();
            service.Dispose();

            Assert.True(service.IsDisposed);
            Assert.Equal(1, service.ManagedDisposeCount);
            Assert.Equal(1, service.UnmanagedDisposeCount);
        }

        [Fact]
        public void ThrowIfDisposed_ThrowsObjectDisposedException_AfterDispose()
        {
            var service = new TestDisposableService();
            service.Dispose();

            Assert.Throws<ObjectDisposedException>(() => service.GuardDisposed());
        }
    }
}
