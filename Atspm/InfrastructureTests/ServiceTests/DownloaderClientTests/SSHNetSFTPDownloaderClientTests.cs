#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests/SSHNetSFTPDownloaderClientTests.cs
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

using Moq;
using Renci.SshNet;
using Renci.SshNet.Sftp;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients;
using Utah.Udot.Atspm.Services;
using Xunit;
using Xunit.Abstractions;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests
{
    /// <summary>
    /// Unit tests for <see cref="SSHNetSFTPDownloaderClient"/>.
    /// </summary>
    public class SSHNetSFTPDownloaderClientTests : DownloaderClientTestsBase
    {
        /// <inheritdoc/>
        public SSHNetSFTPDownloaderClientTests(ITestOutputHelper output) : base(output) { }

        /// <inheritdoc/>
        protected override TransportProtocols ExpectedProtocol => TransportProtocols.Sftp;

        /// <inheritdoc/>
        protected override Uri SampleRemoteUri => new("sftp://127.0.0.1:22/Set1/file.dat");

        private static Mock<ISftpClientWrapper> CreateMockClient(bool connected = false)
        {
            var client = new Mock<ISftpClientWrapper>();
            client.SetupGet(p => p.IsConnected).Returns(connected);
            client.SetupProperty(p => p.OperationTimeout);
            client.SetupGet(p => p.ConnectionInfo).Returns(new ConnectionInfo(
                IPAddress.Loopback.ToString(),
                22,
                "user",
                new PasswordAuthenticationMethod("user", "pass")));
            return client;
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateDisconnectedClient() => new SSHNetSFTPDownloaderClient(CreateMockClient(false).Object);

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateConnectedClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            client.Setup(s => s.Disconnect()).Callback(() => client.SetupGet(p => p.IsConnected).Returns(false));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectSuccessClient()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.ConnectAsync(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(true))
                .Returns(Task.CompletedTask);
            return new SSHNetSFTPDownloaderClient(client.Object);
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectFailureClient()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.ConnectAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("ssh connect failed"));
            return new SSHNetSFTPDownloaderClient(client.Object);
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateListSuccessClientAsync()
        {
            var older = new Mock<ISftpFile>();
            older.SetupGet(f => f.FullName).Returns("/Set1/older.dat");
            older.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 0, 0));

            var newest = new Mock<ISftpFile>();
            newest.SetupGet(f => f.FullName).Returns("/Set1/newest.dat");
            newest.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 15, 0));

            var client = CreateMockClient(true);
            client.Setup(s => s.ListDirectoryAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ReturnsAsync([older.Object, newest.Object]);

            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateListFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.ListDirectoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ThrowsAsync(new InvalidOperationException("list failed"));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadSuccessClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), "/Set1/file.dat", It.IsAny<CancellationToken>()))
                .ReturnsAsync((string localPath, string _, CancellationToken _) => new FileInfo(localPath));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("download failed"));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDeleteFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("delete failed"));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDisconnectFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.Disconnect()).Throws(new InvalidOperationException("disconnect failed"));
            return Task.FromResult<IDownloaderClient>(new SSHNetSFTPDownloaderClient(client.Object));
        }

        [Fact]
        public async Task ListResourcesAsync_EmptyOrSingleFileDirectory_ReturnsEmpty()
        {
            var onlyFile = new Mock<ISftpFile>();
            onlyFile.SetupGet(f => f.FullName).Returns("/Set1/only.datZ");
            onlyFile.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 15, 0));

            var client = CreateMockClient(true);
            client.Setup(s => s.ListDirectoryAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ReturnsAsync([onlyFile.Object]);

            using var sut = new SSHNetSFTPDownloaderClient(client.Object);

            Assert.Empty(await sut.ListResourcesAsync("/Set1", default, ".datZ"));

            client.Setup(s => s.ListDirectoryAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ReturnsAsync([]);

            Assert.Empty(await sut.ListResourcesAsync("/Set1", default, ".datZ"));
        }

        [Fact]
        public async Task ListResourcesAsync_MultipleFiles_ExcludesNewestLastWriteTime()
        {
            var f1 = new Mock<ISftpFile>();
            f1.SetupGet(f => f.FullName).Returns("/Set1/old1.datZ");
            f1.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 0, 0));

            var f2 = new Mock<ISftpFile>();
            f2.SetupGet(f => f.FullName).Returns("/Set1/old2.datZ");
            f2.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 5, 0));

            var f3 = new Mock<ISftpFile>();
            f3.SetupGet(f => f.FullName).Returns("/Set1/active.datZ");
            f3.SetupGet(f => f.LastWriteTime).Returns(new DateTime(2026, 12, 7, 13, 15, 0));

            var client = CreateMockClient(true);
            client.Setup(s => s.ListDirectoryAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ReturnsAsync([f1.Object, f2.Object, f3.Object]);

            using var sut = new SSHNetSFTPDownloaderClient(client.Object);
            var resources = (await sut.ListResourcesAsync("/Set1", default, ".datZ")).ToList();

            Assert.Equal(2, resources.Count);
            Assert.DoesNotContain(resources, u => u.AbsolutePath.EndsWith("active.datZ"));
        }

        [Fact]
        public async Task ConnectAsync_SetsOperationTimeoutOnClient()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.ConnectAsync(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(true))
                .Returns(Task.CompletedTask);

            using var sut = new SSHNetSFTPDownloaderClient(client.Object);
            await sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 22), new NetworkCredential("u", "p"), 3000, 4500);

            Assert.Equal(TimeSpan.FromMilliseconds(4500), client.Object.OperationTimeout);
        }
    }
}
