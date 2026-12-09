#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests/HttpDownloaderClientTests.cs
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
using Moq.Protected;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients;
using Utah.Udot.Atspm.Services;
using Xunit;
using Xunit.Abstractions;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.DownloaderClientTests
{
    /// <summary>
    /// Unit tests for <see cref="HttpDownloaderClient"/>.
    /// </summary>
    public class HttpDownloaderClientTests : DownloaderClientTestsBase
    {
        /// <inheritdoc/>
        public HttpDownloaderClientTests(ITestOutputHelper output) : base(output) { }

        /// <inheritdoc/>
        protected override TransportProtocols ExpectedProtocol => TransportProtocols.Http;

        /// <inheritdoc/>
        protected override Uri SampleRemoteUri => new("http://127.0.0.1/v1/asclog/xml/full");

        /// <inheritdoc/>
        protected override string SampleListPath => "v1/asclog/xml/full";

        /// <inheritdoc/>
        protected override string SampleListFailurePath => "http://[invalid";

        /// <inheritdoc/>
        protected override string[] SampleListQuery => ["?since=12-07-2026 13:18:11.0"];

        private static HttpClient CreateMockHttpClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handlerFunc)
        {
            var handler = new Mock<HttpMessageHandler>();
            handler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .Returns(handlerFunc);

            return new HttpClient(handler.Object);
        }

        private static IHttpClientFactory CreateMockFactory(HttpClient httpClient = null)
        {
            var factory = new Mock<IHttpClientFactory>();
            factory.Setup(f => f.CreateClient(nameof(HttpDownloaderClient)))
                .Returns(() => httpClient ?? new HttpClient());
            return factory.Object;
        }

        private static async Task<IDownloaderClient> CreateConnectedAsync(HttpClient httpClient = null)
        {
            var client = new HttpDownloaderClient(CreateMockFactory(httpClient));
            await client.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 80), new NetworkCredential("u", "p"));
            return client;
        }

        /// <inheritdoc/>
        protected override IDownloaderClient CreateDisconnectedClient() => new HttpDownloaderClient(CreateMockFactory());

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateConnectedClientAsync() => CreateConnectedAsync();

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectSuccessClient() => new HttpDownloaderClient(CreateMockFactory());

        /// <inheritdoc/>
        protected override IDownloaderClient CreateConnectFailureClient() => null;

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateListSuccessClientAsync() => CreateConnectedAsync();

        /// <inheritdoc/>
        protected override async Task<IDownloaderClient> CreateListFailureClientAsync()
        {
            return await CreateConnectedAsync();
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadSuccessClientAsync()
        {
            var httpClient = CreateMockHttpClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("event-data")
            }));
            return CreateConnectedAsync(httpClient);
        }

        /// <inheritdoc/>
        protected override Task<IDownloaderClient> CreateDownloadFailureClientAsync()
        {
            var httpClient = CreateMockHttpClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
            return CreateConnectedAsync(httpClient);
        }

        [Fact]
        public async Task ListResourcesAsync_EscapesSpacesInQueryAndRejectsMalformedPath()
        {
            using var sut = await CreateConnectedAsync();

            var result = (await sut.ListResourcesAsync("v1/asclog/xml/full", default, "?since=12-07-2026 13:18:11.0")).ToList();

            Assert.Single(result);
            Assert.Equal("http://127.0.0.1/v1/asclog/xml/full?since=12-07-2026%2013:18:11.0", result[0].AbsoluteUri);
            await Assert.ThrowsAsync<DownloaderClientListResourcesException>(() => sut.ListResourcesAsync("http://[invalid", default));
        }

        [Fact]
        public async Task ConnectAsync_WithFactory_UsesHttpClientFactoryAndHeaders()
        {
            HttpRequestMessage captured = null;
            var httpClient = CreateMockHttpClient((req, _) =>
            {
                captured = req;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<xml>payload</xml>")
                });
            });

            var factory = new Mock<IHttpClientFactory>();
            factory.Setup(f => f.CreateClient(nameof(HttpDownloaderClient))).Returns(httpClient);

            using var sut = new HttpDownloaderClient(factory.Object);
            await sut.ConnectAsync(
                new IPEndPoint(IPAddress.Loopback, 80),
                new NetworkCredential("admin", "secret"),
                connectionProperties: new Dictionary<string, string> { ["X-Custom"] = "atspm" });

            var tempPath = Path.Combine(Path.GetTempPath(), $"http-test-{Guid.NewGuid():N}.xml");
            try
            {
                var file = await sut.DownloadResourceAsync(new Uri(tempPath), SampleRemoteUri);

                Assert.True(file.Exists);
                Assert.Equal("<xml>payload</xml>", await File.ReadAllTextAsync(file.FullName));
                Assert.NotNull(captured);
                Assert.Equal("Basic", captured.Headers.Authorization?.Scheme);
                Assert.True(captured.Headers.TryGetValues("X-Custom", out var vals) && vals.Contains("atspm"));
                factory.Verify(f => f.CreateClient(nameof(HttpDownloaderClient)), Times.Once);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        [Fact]
        public async Task ListResourcesAsync_EmptyQuery_ReturnsBaseAddressUri()
        {
            using var sut = await CreateConnectedAsync();

            var result = (await sut.ListResourcesAsync("v1/asclog/xml/full", default)).ToList();

            Assert.Single(result);
            Assert.Equal("http://127.0.0.1/v1/asclog/xml/full", result[0].AbsoluteUri);
        }

        [Fact]
        public async Task ConnectAsync_EmptyCredentials_OmitsAuthorizationHeader()
        {
            HttpRequestMessage captured = null;
            var httpClient = CreateMockHttpClient((req, _) =>
            {
                captured = req;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("ok")
                });
            });

            using var sut = new HttpDownloaderClient(CreateMockFactory(httpClient));
            await sut.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 80), new NetworkCredential(string.Empty, string.Empty));

            var tempPath = Path.Combine(Path.GetTempPath(), $"http-noauth-{Guid.NewGuid():N}.xml");
            try
            {
                await sut.DownloadResourceAsync(new Uri(tempPath), SampleRemoteUri);

                Assert.NotNull(captured);
                Assert.Null(captured.Headers.Authorization);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }
    }
}
