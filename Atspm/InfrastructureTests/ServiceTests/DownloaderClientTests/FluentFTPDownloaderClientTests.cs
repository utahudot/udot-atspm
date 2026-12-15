#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests/FluentFTPDownloaderClientTests.cs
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

using FluentFTP;
using Moq;
using System;
using System.Collections.Generic;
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
    /// Unit tests for <see cref="FluentFTPDownloaderClient"/>.
    /// </summary>
    public class FluentFTPDownloaderClientTests : DownloaderClientTestsBase
    {
        /// <inheritdoc/>
        public FluentFTPDownloaderClientTests(ITestOutputHelper output) : base(output) { }

        /// <inheritdoc/>
        protected override TransportProtocols ExpectedProtocol => TransportProtocols.Ftp;

        private static Mock<IAsyncFtpClient> CreateMockClient(bool connected = false)
        {
            var client = new Mock<IAsyncFtpClient>();
            client.SetupProperty(p => p.Host, IPAddress.Loopback.ToString());
            client.SetupProperty(p => p.Port, 21);
            client.SetupProperty(p => p.Credentials);
            client.SetupProperty(p => p.Encoding);
            client.SetupGet(p => p.Config).Returns(new FtpConfig());
            client.SetupGet(p => p.IsConnected).Returns(connected);
            return client;
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateDisconnectedClient() => new FluentFTPDownloaderClient(CreateMockClient(false).Object);

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateConnectedClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DeleteFile(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            client.Setup(s => s.Disconnect(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(false))
                .Returns(Task.CompletedTask);
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectSuccessClient()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.Connect(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(true))
                .Returns(Task.CompletedTask);
            return new FluentFTPDownloaderClient(client.Object);
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectFailureClient()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.Connect(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("connect failed"));
            return new FluentFTPDownloaderClient(client.Object);
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateListSuccessClientAsync()
        {
            var client = CreateMockClient(true);
            var items = new[]
            {
                new FtpListItem { Type = FtpObjectType.File, Name = "older.dat", FullName = "/Set1/older.dat", RawModified = new DateTime(2026, 12, 7, 13, 0, 0) },
                new FtpListItem { Type = FtpObjectType.File, Name = "newest.dat", FullName = "/Set1/newest.dat", RawModified = new DateTime(2026, 12, 7, 13, 15, 0) }
            };
            client.Setup(s => s.GetListing("/Set1", FtpListOption.Auto, It.IsAny<CancellationToken>())).ReturnsAsync(items);
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateListFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.GetListing(It.IsAny<string>(), It.IsAny<FtpListOption>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("list failed"));
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadSuccessClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DownloadFile(It.IsAny<string>(), "/Set1/file.dat", FtpLocalExists.Overwrite, FtpVerify.None, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(FtpStatus.Success);
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DownloadFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FtpLocalExists>(), It.IsAny<FtpVerify>(), It.IsAny<IProgress<FtpProgress>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(FtpStatus.Failed);
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDeleteFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.DeleteFile(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("delete failed"));
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDisconnectFailureClientAsync()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.Disconnect(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("disconnect failed"));
            return Task.FromResult<IDownloaderClient>(new FluentFTPDownloaderClient(client.Object));
        }

        [Fact]
        public async Task ConnectAsync_ConnectionProperties_AppliesFtpConfigAndAutoConnect()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.AutoConnect(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(true))
                .ReturnsAsync(new FtpProfile());

            using var sut = new FluentFTPDownloaderClient(client.Object);

            var props = new Dictionary<string, string>
            {
                ["DataConnectionConnectTimeout"] = "3500",
                ["DataConnectionReadTimeout"] = "4500",
                ["WriteTimeout"] = "5500",
                ["DataConnectionType"] = "PASV",
                ["Encoding"] = "ASCII",
                ["RetryAttempts"] = "3",
                ["NoopInterval"] = "15000",
                ["AutoConnect"] = "true"
            };

            await sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 2121), new NetworkCredential("u", "p"), 2000, 3000, props);

            Assert.Equal("127.0.0.1", client.Object.Host);
            Assert.Equal(2121, client.Object.Port);
            Assert.Equal(3500, client.Object.Config.DataConnectionConnectTimeout);
            Assert.Equal(4500, client.Object.Config.DataConnectionReadTimeout);
            Assert.Equal(5500, client.Object.Config.WriteTimeout);
            Assert.Equal(FtpDataConnectionType.PASV, client.Object.Config.DataConnectionType);
            Assert.Equal(System.Text.Encoding.ASCII, client.Object.Encoding);
            Assert.Equal(3, client.Object.Config.RetryAttempts);
            Assert.Equal(15000, client.Object.Config.NoopInterval);
            client.Verify(s => s.AutoConnect(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ListResourcesAsync_NormalizesDoubleSlashAndStripsLeadingTimePrefix()
        {
            var client = CreateMockClient(true);
            var items = new[]
            {
                new FtpListItem { Type = FtpObjectType.Directory, Name = ".", FullName = "/Set1/.", RawModified = new DateTime(2026, 12, 7, 14, 0, 0) },
                new FtpListItem { Type = FtpObjectType.File, Name = "14:30 ECON_1.datZ", FullName = "//Set1/14:30 ECON_1.datZ", RawModified = new DateTime(2026, 12, 7, 13, 0, 0) },
                new FtpListItem { Type = FtpObjectType.File, Name = "ECON_2.datZ", FullName = "//Set1/ECON_2.datZ", RawModified = new DateTime(2026, 12, 7, 13, 15, 0) }
            };

            client.Setup(s => s.GetListing("/Set1", FtpListOption.Auto, It.IsAny<CancellationToken>())).ReturnsAsync(items);

            using var sut = new FluentFTPDownloaderClient(client.Object);

            var resources = (await sut.ListResourcesAsync("//Set1", default, ".datZ")).ToList();

            Assert.Single(resources);
            Assert.Equal("/Set1/ECON_1.datZ", resources[0].AbsolutePath);
        }

        [Fact]
        public async Task ListResourcesAsync_EmptyOrSingleFileDirectory_ReturnsEmpty()
        {
            var client = CreateMockClient(true);
            client.Setup(s => s.GetListing("/Set1", FtpListOption.Auto, It.IsAny<CancellationToken>()))
                .ReturnsAsync([new FtpListItem { Type = FtpObjectType.File, Name = "only.dat", FullName = "/Set1/only.dat", RawModified = new DateTime(2026, 12, 7, 13, 15, 0) }]);

            using var sut = new FluentFTPDownloaderClient(client.Object);

            var singleResult = (await sut.ListResourcesAsync("/Set1", default, ".dat")).ToList();
            Assert.Empty(singleResult);

            client.Setup(s => s.GetListing("/Set1", FtpListOption.Auto, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            var emptyResult = (await sut.ListResourcesAsync("/Set1", default, ".dat")).ToList();
            Assert.Empty(emptyResult);
        }

        [Fact]
        public async Task ConnectAsync_InvalidConnectionProperties_IgnoresMalformedValuesAndConnects()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.Connect(It.IsAny<CancellationToken>()))
                .Callback(() => client.SetupGet(p => p.IsConnected).Returns(true))
                .Returns(Task.CompletedTask);

            using var sut = new FluentFTPDownloaderClient(client.Object);
            var props = new Dictionary<string, string>
            {
                ["DataConnectionConnectTimeout"] = "not-an-int",
                ["DataConnectionType"] = "InvalidEnum",
                ["Encoding"] = "UnknownEncoding",
                ["AutoConnect"] = "not-a-bool"
            };

            await sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 21), new NetworkCredential("u", "p"), 2000, 3000, props);

            Assert.True(sut.IsConnected);
            client.Verify(s => s.Connect(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ConnectAsync_AutoConnectReturnsNull_ThrowsDownloaderClientConnectionException()
        {
            var client = CreateMockClient(false);
            client.Setup(s => s.AutoConnect(It.IsAny<CancellationToken>()))
                .ReturnsAsync((FtpProfile)null);

            using var sut = new FluentFTPDownloaderClient(client.Object);
            var props = new Dictionary<string, string>
            {
                ["AutoConnect"] = "true"
            };

            var ex = await Assert.ThrowsAsync<Utah.Udot.Atspm.Exceptions.DownloaderClientConnectionException>(() =>
                sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 21), new NetworkCredential("u", "p"), 2000, 3000, props));

            Assert.IsType<FluentFTP.Exceptions.FtpException>(ex.InnerException);
            client.Verify(s => s.AutoConnect(It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
