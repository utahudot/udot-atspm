#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DeviceDownloaderTests/DeviceDownloaderTests.cs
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

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Infrastructure.Configuration;
using Utah.Udot.Atspm.Infrastructure.Services.DeviceDownloaders;
using Utah.Udot.Atspm.Services;
using Utah.Udot.NetStandardToolkit.Exceptions;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DeviceDownloaderTests
{
    /// <summary>
    /// Unit tests for <see cref="DeviceDownloader"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    [Trait("Interface", nameof(IDeviceDownloader))]
    public class DeviceDownloaderTests : ExecutableServiceTestsBase<DeviceDownloader, Device, Tuple<Device, FileInfo>, ControllerDownloadProgress>
    {
        /// <inheritdoc/>
        protected override DeviceDownloader CreateService() => CreateSut(new Mock<IDownloaderClient>().Object);

        /// <inheritdoc/>
        protected override Device CreateValidInput() => CreateValidDevice();

        /// <inheritdoc/>
        protected override Device CreateInvalidInput() => CreateValidDevice(loggingEnabled: false);

        private static Device CreateValidDevice(
            string deviceId = "1001",
            string ip = "10.0.0.1",
            TransportProtocols protocol = TransportProtocols.Ftp,
            bool loggingEnabled = true)
        {
            return new Device
            {
                Id = 1,
                DeviceIdentifier = deviceId,
                Ipaddress = ip,
                LoggingEnabled = loggingEnabled,
                DeviceType = DeviceTypes.SignalController,
                Location = new Location { LocationIdentifier = "7115" },
                DeviceConfiguration = new DeviceConfiguration
                {
                    Protocol = protocol,
                    Port = 21,
                    UserName = "user",
                    Password = "pass",
                    Path = "/Set1",
                    Query = [".dat"],
                    ConnectionTimeout = 2000,
                    OperationTimeout = 2000
                }
            };
        }

        private static DeviceDownloader CreateSut(
            IDownloaderClient client,
            DeviceDownloaderConfiguration config = null,
            Mock<ILogger<IDeviceDownloader>> loggerMock = null)
        {
            config ??= new DeviceDownloaderConfiguration
            {
                BasePath = Path.Combine(Path.GetTempPath(), "atspm-downloader-tests"),
                DeleteRemoteFile = true,
                Ping = false
            };

            var options = new Mock<IOptionsSnapshot<DeviceDownloaderConfiguration>>();
            options.Setup(o => o.Get(nameof(DeviceDownloader))).Returns(config);
            options.SetupGet(o => o.Value).Returns(config);

            loggerMock ??= new Mock<ILogger<IDeviceDownloader>>();
            return new DeviceDownloader([client], loggerMock.Object, options.Object);
        }

        [Fact]
        public void CanExecute_NullConfigOrUnknownProtocol_ReturnsFalse()
        {
            var client = new Mock<IDownloaderClient>();
            using var sut = CreateSut(client.Object);

            var noConfig = CreateValidDevice();
            noConfig.DeviceConfiguration = null;

            Assert.False(sut.CanExecute(noConfig));
            Assert.False(sut.CanExecute(CreateValidDevice(protocol: TransportProtocols.Unknown)));
        }

        [Fact]
        public async Task Execute_CannotExecuteDevice_ThrowsExecuteException()
        {
            var client = new Mock<IDownloaderClient>();
            using var sut = CreateSut(client.Object);

            await Assert.ThrowsAsync<ExecuteException>(async () =>
            {
                await foreach (var _ in sut.Execute(CreateValidDevice(loggingEnabled: false))) { }
            });
        }

        [Fact]
        public void GenerateLocalFilePath_SanitizesNewlinesAndInvalidChars()
        {
            var client = new Mock<IDownloaderClient>();
            using var sut = CreateSut(client.Object);
            var device = CreateValidDevice(deviceId: "5859\r\n", ip: "10.232.16.227\n");
            device.Location.LocationIdentifier = " 5859\n ";

            var uri = sut.GenerateLocalFilePath(device, new Uri("sftp://10.232.16.227:22/opt/econolite/set1/ECON_1.datZ"));

            Assert.DoesNotContain("\r", uri.LocalPath);
            Assert.DoesNotContain("\n", uri.LocalPath);
            Assert.EndsWith(".datZ", uri.LocalPath, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Execute_InvalidIpAddress_YieldsNothingAndDoesNotConnect()
        {
            var client = new Mock<IDownloaderClient>();
            client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
            using var sut = CreateSut(client.Object);

            var results = new List<Tuple<Device, FileInfo>>();
            await foreach (var item in sut.Execute(CreateValidDevice(ip: "not-an-ip")))
            {
                results.Add(item);
            }

            Assert.Empty(results);
            client.Verify(
                c => c.ConnectAsync(
                    It.IsAny<IPEndPoint>(),
                    It.IsAny<NetworkCredential>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Dictionary<string, string>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task Execute_DownloadSuccessWithNonEmptyFile_YieldsFileAndDeletesRemote()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-dl-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "non-empty-payload");

            try
            {
                var remoteUri = new Uri("ftp://10.0.0.1/Set1/ECON_1.dat");
                var client = new Mock<IDownloaderClient>();
                client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
                client.SetupGet(c => c.IsConnected).Returns(true);
                client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                    .ReturnsAsync([remoteUri]);
                client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), remoteUri, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new FileInfo(tempFile));

                using var sut = CreateSut(client.Object);
                var results = new List<Tuple<Device, FileInfo>>();
                var reports = new List<ControllerDownloadProgress>();
                var progress = new Mock<IProgress<ControllerDownloadProgress>>();
                progress.Setup(p => p.Report(It.IsAny<ControllerDownloadProgress>())).Callback<ControllerDownloadProgress>(reports.Add);

                await foreach (var item in sut.Execute(CreateValidDevice(), progress.Object))
                {
                    results.Add(item);
                }

                Assert.Single(results);
                Assert.Single(reports);
                Assert.Equal(1, reports[0].Current);
                Assert.Equal(1, reports[0].Total);
                Assert.Equal(tempFile, results[0].Item2.FullName);
                client.Verify(c => c.DeleteResourceAsync(remoteUri, It.IsAny<CancellationToken>()), Times.Once);
                client.Verify(c => c.DisconnectAsync(It.IsAny<CancellationToken>()), Times.Once);
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }

        [Fact]
        public async Task Execute_EmptyDownloadedFile_DoesNotDeleteRemoteFile()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-empty-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, string.Empty);

            try
            {
                var remoteUri = new Uri("ftp://10.0.0.1/Set1/empty.dat");
                var client = new Mock<IDownloaderClient>();
                client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
                client.SetupGet(c => c.IsConnected).Returns(true);
                client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                    .ReturnsAsync([remoteUri]);
                client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), remoteUri, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new FileInfo(tempFile));

                using var sut = CreateSut(client.Object);
                await foreach (var _ in sut.Execute(CreateValidDevice())) { }

                client.Verify(c => c.DeleteResourceAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>()), Times.Never);
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }

        [Fact]
        public async Task Execute_ClientDisconnectsMidLoop_BreaksOutOfRemainingDownloads()
        {
            var uri1 = new Uri("sftp://10.0.0.1:22/Set1/1.datZ");
            var uri2 = new Uri("sftp://10.0.0.1:22/Set1/2.datZ");
            var uri3 = new Uri("sftp://10.0.0.1:22/Set1/3.datZ");

            var connected = true;
            var client = new Mock<IDownloaderClient>();
            client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Sftp);
            client.SetupGet(c => c.IsConnected).Returns(() => connected);
            client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                .ReturnsAsync([uri1, uri2, uri3]);
            client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), uri1, It.IsAny<CancellationToken>()))
                .Callback(() => connected = false)
                .ThrowsAsync(new DownloaderClientDownloadResourceException(uri1, client.Object, "Client not connected."));

            using var sut = CreateSut(client.Object);
            await foreach (var _ in sut.Execute(CreateValidDevice(protocol: TransportProtocols.Sftp))) { }

            client.Verify(
                c => c.DownloadResourceAsync(It.IsAny<Uri>(), It.IsAny<Uri>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task Execute_WhenCancelledDuringConnect_PropagatesOperationCanceledException()
        {
            var client = new Mock<IDownloaderClient>();
            client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
            client.Setup(c => c.ConnectAsync(
                    It.IsAny<IPEndPoint>(),
                    It.IsAny<NetworkCredential>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Dictionary<string, string>>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OperationCanceledException());

            using var sut = CreateSut(client.Object);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                await foreach (var _ in sut.Execute(CreateValidDevice())) { }
            });
        }

        [Fact]
        public void GenerateLocalFilePath_RemoteWithoutExtension_DefaultsToTxt()
        {
            var client = new Mock<IDownloaderClient>();
            using var sut = CreateSut(client.Object);

            var uri = sut.GenerateLocalFilePath(CreateValidDevice(), new Uri("http://10.0.0.1/v1/asclog/xml/full"));

            Assert.EndsWith(".txt", uri.LocalPath, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Execute_NoMatchingProtocolClient_YieldsNothing()
        {
            var client = new Mock<IDownloaderClient>();
            client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Http);
            using var sut = CreateSut(client.Object);

            var results = new List<Tuple<Device, FileInfo>>();
            await foreach (var item in sut.Execute(CreateValidDevice(protocol: TransportProtocols.Ftp)))
            {
                results.Add(item);
            }

            Assert.Empty(results);
        }

        [Fact]
        public async Task Execute_DeleteRemoteFileFalse_DoesNotDeleteRemote()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-keep-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "payload");

            try
            {
                var remoteUri = new Uri("ftp://10.0.0.1/Set1/keep.dat");
                var client = new Mock<IDownloaderClient>();
                client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
                client.SetupGet(c => c.IsConnected).Returns(true);
                client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                    .ReturnsAsync([remoteUri]);
                client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), remoteUri, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new FileInfo(tempFile));

                var config = new DeviceDownloaderConfiguration
                {
                    BasePath = Path.Combine(Path.GetTempPath(), "atspm-downloader-tests"),
                    DeleteRemoteFile = false,
                    Ping = false
                };

                using var sut = CreateSut(client.Object, config);
                await foreach (var _ in sut.Execute(CreateValidDevice())) { }

                client.Verify(c => c.DeleteResourceAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>()), Times.Never);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public async Task Execute_DeleteResourceThrows_ContinuesAndDoesNotCrash()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-delerr-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "payload");

            try
            {
                var remoteUri = new Uri("ftp://10.0.0.1/Set1/file.dat");
                var client = new Mock<IDownloaderClient>();
                client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
                client.SetupGet(c => c.IsConnected).Returns(true);
                client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                    .ReturnsAsync([remoteUri]);
                client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), remoteUri, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new FileInfo(tempFile));
                client.Setup(c => c.DeleteResourceAsync(remoteUri, It.IsAny<CancellationToken>()))
                    .ThrowsAsync(new DownloaderClientDeleteResourceException(remoteUri, client.Object, "550 not found"));

                using var sut = CreateSut(client.Object);
                var results = new List<Tuple<Device, FileInfo>>();
                await foreach (var item in sut.Execute(CreateValidDevice()))
                {
                    results.Add(item);
                }

                Assert.Single(results);
                client.Verify(c => c.DisconnectAsync(It.IsAny<CancellationToken>()), Times.Once);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public async Task Execute_ConsumerDeletesLocalFileDuringEnumeration_StillDeletesRemoteFile()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-race-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "non-empty-payload");

            try
            {
                var remoteUri = new Uri("ftp://10.0.0.1/Set1/race.dat");
                var client = new Mock<IDownloaderClient>();
                client.SetupGet(c => c.Protocol).Returns(TransportProtocols.Ftp);
                client.SetupGet(c => c.IsConnected).Returns(true);
                client.Setup(c => c.ListResourcesAsync("/Set1", It.IsAny<CancellationToken>(), It.IsAny<string[]>()))
                    .ReturnsAsync([remoteUri]);
                client.Setup(c => c.DownloadResourceAsync(It.IsAny<Uri>(), remoteUri, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new FileInfo(tempFile));

                using var sut = CreateSut(client.Object);

                await foreach (var item in sut.Execute(CreateValidDevice()))
                {
                    item.Item2.Delete();
                }

                Assert.False(File.Exists(tempFile));
                client.Verify(c => c.DeleteResourceAsync(remoteUri, It.IsAny<CancellationToken>()), Times.Once);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void ObjectPropertyParser_ParsesDateTimeLogStartTimeDevicePropertyAndLiterals()
        {
            var device = CreateValidDevice(deviceId: "4242", ip: "10.1.2.3");
            device.DeviceConfiguration.LoggingOffset = 15;

            var literal = new ObjectPropertyParser(device, "/opt/econolite/set1").ToString();
            var withDate = new ObjectPropertyParser(device, "prefix-[DateTime:yyyy]-suffix").ToString();
            var withLogStart = new ObjectPropertyParser(device, "?since=[LogStartTime:MM-dd-yyyy]").ToString();
            var withProp = new ObjectPropertyParser(device, "id=[Device:DeviceIdentifier]").ToString();

            Assert.Equal("/opt/econolite/set1", literal);
            Assert.Equal($"prefix-{DateTime.Now:yyyy}-suffix", withDate);
            Assert.StartsWith("?since=", withLogStart);
            Assert.Equal("id=4242", withProp);
        }
    }
}
