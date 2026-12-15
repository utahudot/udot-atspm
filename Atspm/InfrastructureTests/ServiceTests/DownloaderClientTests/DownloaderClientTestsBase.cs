#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests/DownloaderClientTestsBase.cs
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
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients;
using Utah.Udot.Atspm.Services;
using Xunit;
using Xunit.Abstractions;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests
{
    /// <summary>
    /// Template-method base test suite verifying both the <see cref="IDownloaderClient"/> interface contract
    /// and <see cref="DownloaderClientBase"/> shared behavior for any concrete downloader client implementation.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "DownloaderClients")]
    [Trait("Interface", nameof(IDownloaderClient))]
    public abstract class DownloaderClientTestsBase
    {
        protected readonly ITestOutputHelper _output;

        /// <summary>
        /// Initializes a new instance of <see cref="DownloaderClientTestsBase"/>.
        /// </summary>
        /// <param name="output">xUnit test output helper.</param>
        protected DownloaderClientTestsBase(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>
        /// Gets the expected <see cref="TransportProtocols"/> value for the client under test.
        /// </summary>
        protected abstract TransportProtocols ExpectedProtocol { get; }

        /// <summary>
        /// Gets a sample remote resource URI appropriate for the client's protocol.
        /// </summary>
        protected virtual Uri SampleRemoteUri => new("ftp://127.0.0.1/Set1/file.dat");

        /// <summary>
        /// Gets a sample remote listing path appropriate for the client's protocol.
        /// </summary>
        protected virtual string SampleListPath => "/Set1";

        /// <summary>
        /// Gets a sample remote listing path used to trigger failure in <see cref="ListResourcesAsync_UnderlyingFailure_ThrowsListResourcesExceptionPreservingInnerException"/>.
        /// </summary>
        protected virtual string SampleListFailurePath => SampleListPath;

        /// <summary>
        /// Gets sample query filter terms for <see cref="IDownloaderClient.ListResourcesAsync"/>.
        /// </summary>
        protected virtual string[] SampleListQuery => [".dat"];

        /// <summary>
        /// Creates a disconnected instance of the client under test.
        /// </summary>
        protected abstract IDownloaderClient CreateDisconnectedClient();

        /// <summary>
        /// Creates a connected instance of the client under test configured for successful operations.
        /// </summary>
        protected abstract Task<IDownloaderClient> CreateConnectedClientAsync();

        /// <summary>
        /// Creates an instance configured so <see cref="IDownloaderClient.ConnectAsync"/> succeeds.
        /// </summary>
        protected abstract IDownloaderClient CreateConnectSuccessClient();

        /// <summary>
        /// Creates an instance configured so <see cref="IDownloaderClient.ConnectAsync"/> fails with an inner exception.
        /// </summary>
        protected abstract IDownloaderClient CreateConnectFailureClient();

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.ListResourcesAsync"/> succeeds.
        /// </summary>
        protected abstract Task<IDownloaderClient> CreateListSuccessClientAsync();

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.ListResourcesAsync"/> fails with an inner exception.
        /// </summary>
        protected abstract Task<IDownloaderClient> CreateListFailureClientAsync();

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.DownloadResourceAsync"/> succeeds.
        /// </summary>
        protected abstract Task<IDownloaderClient> CreateDownloadSuccessClientAsync();

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.DownloadResourceAsync"/> fails with an inner exception.
        /// </summary>
        protected abstract Task<IDownloaderClient> CreateDownloadFailureClientAsync();

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.DeleteResourceAsync"/> fails with an inner exception.
        /// </summary>
        protected virtual Task<IDownloaderClient> CreateDeleteFailureClientAsync() => Task.FromResult<IDownloaderClient>(null);

        /// <summary>
        /// Creates a connected instance configured so <see cref="IDownloaderClient.DisconnectAsync"/> fails with an inner exception.
        /// </summary>
        protected virtual Task<IDownloaderClient> CreateDisconnectFailureClientAsync() => Task.FromResult<IDownloaderClient>(null);

        [Fact]
        public void Protocol_MatchesExpectedProtocol()
        {
            using var sut = CreateDisconnectedClient();
            Assert.Equal(ExpectedProtocol, sut.Protocol);
        }

        [Fact]
        public async Task ConnectAsync_ValidParameters_SetsConnected()
        {
            using var sut = CreateConnectSuccessClient();
            var connection = new IPEndPoint(IPAddress.Loopback, 1000);
            var credentials = new NetworkCredential("user", "pass", IPAddress.Loopback.ToString());

            await sut.ConnectAsync(connection, credentials);

            Assert.True(sut.IsConnected);
        }

        [Fact]
        public async Task ConnectAsync_NullConnection_ThrowsConnectionExceptionWithArgumentNullInner()
        {
            using var sut = CreateDisconnectedClient();
            var credentials = new NetworkCredential("user", "pass", IPAddress.Loopback.ToString());

            var ex = await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.ConnectAsync(null, credentials));

            Assert.IsType<ArgumentNullException>(ex.InnerException);
        }

        [Fact]
        public async Task ConnectAsync_NullCredentials_ThrowsConnectionExceptionWithArgumentNullInner()
        {
            using var sut = CreateDisconnectedClient();
            var connection = new IPEndPoint(IPAddress.Loopback, 1000);

            var ex = await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.ConnectAsync(connection, null));

            Assert.IsType<ArgumentNullException>(ex.InnerException);
        }

        [Fact]
        public async Task ConnectAsync_UnderlyingFailure_ThrowsConnectionException()
        {
            using var sut = CreateConnectFailureClient();
            if (sut == null) return;

            var connection = new IPEndPoint(IPAddress.Loopback, 1000);
            var credentials = new NetworkCredential("user", "pass", IPAddress.Loopback.ToString());

            await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.ConnectAsync(connection, credentials));
        }

        [Fact]
        public async Task ConnectAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = CreateDisconnectedClient();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 1000), new NetworkCredential("u", "p"), token: cts.Token));
        }

        [Fact]
        public async Task DeleteResourceAsync_WhenConnected_Succeeds()
        {
            using var sut = await CreateConnectedClientAsync();
            await sut.DeleteResourceAsync(SampleRemoteUri);
        }

        [Fact]
        public async Task DeleteResourceAsync_NullResource_ThrowsDeleteResourceExceptionWithArgumentNullInner()
        {
            using var sut = await CreateConnectedClientAsync();

            var ex = await Assert.ThrowsAsync<DownloaderClientDeleteResourceException>(() => sut.DeleteResourceAsync(null));

            Assert.IsType<ArgumentNullException>(ex.InnerException);
        }

        [Fact]
        public async Task DeleteResourceAsync_WhenDisconnected_ThrowsConnectionException()
        {
            using var sut = CreateDisconnectedClient();

            await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.DeleteResourceAsync(SampleRemoteUri));
        }

        [Fact]
        public async Task DeleteResourceAsync_UnderlyingFailure_ThrowsDeleteResourceException()
        {
            using var sut = await CreateDeleteFailureClientAsync();
            if (sut == null) return;

            await Assert.ThrowsAsync<DownloaderClientDeleteResourceException>(() => sut.DeleteResourceAsync(SampleRemoteUri));
        }

        [Fact]
        public async Task DeleteResourceAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = await CreateConnectedClientAsync();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.DeleteResourceAsync(SampleRemoteUri, cts.Token));
        }

        [Fact]
        public async Task DisconnectAsync_WhenConnected_DisconnectsCleanly()
        {
            using var sut = await CreateConnectedClientAsync();

            await sut.DisconnectAsync();

            Assert.False(sut.IsConnected);
        }

        [Fact]
        public async Task DisconnectAsync_WhenDisconnected_DoesNotThrow()
        {
            using var sut = CreateDisconnectedClient();

            await sut.DisconnectAsync();

            Assert.False(sut.IsConnected);
        }

        [Fact]
        public async Task DisconnectAsync_UnderlyingFailure_ThrowsConnectionExceptionAndDisposeDoesNotThrow()
        {
            using var sut = await CreateDisconnectFailureClientAsync();
            if (sut == null) return;

            await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.DisconnectAsync());
        }

        [Fact]
        public async Task DisconnectAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = await CreateConnectedClientAsync();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.DisconnectAsync(cts.Token));
        }

        [Fact]
        public async Task DownloadResourceAsync_WindowsUncLocalhostAndStandardFileUri_Succeed()
        {
            using var sut = await CreateDownloadSuccessClientAsync();
            var uncTemp = Path.Combine(Path.GetTempPath(), $"atspm-unc-{Guid.NewGuid():N}.dat");
            var stdTemp = Path.Combine(Path.GetTempPath(), $"atspm-std-{Guid.NewGuid():N}.dat");

            try
            {
                var uncUri = new UriBuilder { Scheme = Uri.UriSchemeFile, Path = uncTemp }.Uri;
                var stdUri = new Uri(stdTemp);

                var r1 = await sut.DownloadResourceAsync(uncUri, SampleRemoteUri);
                var r2 = await sut.DownloadResourceAsync(stdUri, SampleRemoteUri);

                Assert.NotNull(r1);
                Assert.Equal(Path.GetFileName(uncTemp), r1.Name);
                Assert.NotNull(r2);
                Assert.Equal(Path.GetFileName(stdTemp), r2.Name);
            }
            finally
            {
                if (File.Exists(uncTemp)) File.Delete(uncTemp);
                if (File.Exists(stdTemp)) File.Delete(stdTemp);
            }
        }

        [Fact]
        public async Task DownloadResourceAsync_InvalidLocalPaths_ThrowsDownloadResourceExceptionWithUriFormatInner()
        {
            using var sut = await CreateConnectedClientAsync();
            var nonFile = new Uri("http://127.0.0.1/not-a-file");
            var noExt = new Uri(Path.Combine(Path.GetTempPath(), "noextension"));
            var withNewline = new UriBuilder { Scheme = Uri.UriSchemeFile, Path = Path.Combine(Path.GetTempPath(), "5859\n", "5859\n-1.datZ") }.Uri;

            var ex1 = await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(nonFile, SampleRemoteUri));
            var ex2 = await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(noExt, SampleRemoteUri));
            var ex3 = await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(withNewline, SampleRemoteUri));

            Assert.IsType<UriFormatException>(ex1.InnerException);
            Assert.IsType<UriFormatException>(ex2.InnerException);
            Assert.IsType<UriFormatException>(ex3.InnerException);
        }

        [Fact]
        public async Task DownloadResourceAsync_NullLocalOrRemote_ThrowsDownloadResourceExceptionWithArgumentNullInner()
        {
            using var sut = await CreateConnectedClientAsync();
            var local = new Uri(Path.Combine(Path.GetTempPath(), "file.dat"));

            var ex1 = await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(null, SampleRemoteUri));
            var ex2 = await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(local, null));

            Assert.IsType<ArgumentNullException>(ex1.InnerException);
            Assert.IsType<ArgumentNullException>(ex2.InnerException);
        }

        [Fact]
        public async Task DownloadResourceAsync_WhenDisconnected_ThrowsConnectionException()
        {
            using var sut = CreateDisconnectedClient();
            var local = new Uri(Path.Combine(Path.GetTempPath(), "file.dat"));

            await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.DownloadResourceAsync(local, SampleRemoteUri));
        }

        [Fact]
        public async Task DownloadResourceAsync_UnderlyingFailure_ThrowsDownloadResourceException()
        {
            using var sut = await CreateDownloadFailureClientAsync();
            var local = new Uri(Path.Combine(Path.GetTempPath(), $"atspm-fail-{Guid.NewGuid():N}.dat"));

            await Assert.ThrowsAsync<DownloaderClientDownloadResourceException>(() => sut.DownloadResourceAsync(local, SampleRemoteUri));
        }

        [Fact]
        public async Task DownloadResourceAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = await CreateConnectedClientAsync();
            var local = new Uri(Path.Combine(Path.GetTempPath(), "file.dat"));
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.DownloadResourceAsync(local, SampleRemoteUri, cts.Token));
        }

        [Fact]
        public async Task ListResourcesAsync_WhenConnected_ReturnsResources()
        {
            using var sut = await CreateListSuccessClientAsync();

            var result = (await sut.ListResourcesAsync(SampleListPath, default, SampleListQuery)).ToList();

            Assert.NotEmpty(result);
        }

        [Fact]
        public async Task ListResourcesAsync_WhenDisconnected_ThrowsConnectionException()
        {
            using var sut = CreateDisconnectedClient();

            await Assert.ThrowsAsync<DownloaderClientConnectionException>(() => sut.ListResourcesAsync(SampleListPath, default, SampleListQuery));
        }

        [Fact]
        public async Task ListResourcesAsync_UnderlyingFailure_ThrowsListResourcesExceptionPreservingInnerException()
        {
            using var sut = await CreateListFailureClientAsync();

            var ex = await Assert.ThrowsAsync<DownloaderClientListResourcesException>(() => sut.ListResourcesAsync(SampleListFailurePath, default, SampleListQuery));

            Assert.NotNull(ex.InnerException);
        }

        [Fact]
        public async Task ListResourcesAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = await CreateConnectedClientAsync();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.ListResourcesAsync(SampleListPath, cts.Token, SampleListQuery));
        }
    }

    /// <summary>
    /// Assembly-scanning and DI-activation contract tests automatically run against every concrete <see cref="IDownloaderClient"/> implementation.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "DownloaderClients")]
    [Trait("Interface", nameof(IDownloaderClient))]
    public class DownloaderClientDiscoveryTests
    {
        /// <summary>
        /// Discovers all concrete <see cref="IDownloaderClient"/> types in the Infrastructure assembly.
        /// </summary>
        public static IEnumerable<object[]> DiscoverClients()
        {
            var assembly = typeof(DownloaderClientBase).Assembly;
            return assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IDownloaderClient).IsAssignableFrom(t))
                .OrderBy(t => t.Name)
                .Select(t => new object[] { t });
        }

        [Fact]
        public async Task AddDownloaderClients_ResolvesAllConcreteImplementationsFromDIWithoutAmbiguity()
        {
            var services = new ServiceCollection();
            services.AddDownloaderClients();
            await using var provider = services.BuildServiceProvider();

            var resolved = provider.GetServices<IDownloaderClient>().ToList();
            var expectedTypes = DiscoverClients().Select(row => (Type)row[0]).ToList();

            Assert.Equal(expectedTypes.Count, resolved.Count);
            foreach (var expectedType in expectedTypes)
            {
                Assert.Contains(resolved, c => c.GetType() == expectedType);
            }

            foreach (var client in resolved)
            {
                Assert.NotEqual(TransportProtocols.Unknown, client.Protocol);
                Assert.False(client.IsConnected);
                client.Dispose();
                Assert.False(client.IsConnected);
            }
        }
    }
}
