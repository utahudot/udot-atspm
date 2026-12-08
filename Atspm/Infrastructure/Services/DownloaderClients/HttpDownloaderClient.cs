#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients/HttpDownloaderClient.cs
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

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients
{
    /// <summary>
    /// Connect to services and interact with their file directories using <see cref="HttpClient"/>
    /// </summary>
    public class HttpDownloaderClient : DownloaderClientBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly bool _ownsClient;
        private HttpClient _client;
        private Uri _baseAddress;
        private TimeSpan _operationTimeout = TimeSpan.FromMilliseconds(2000);
        private Dictionary<string, string> _requestHeaders;
        private AuthenticationHeaderValue _authHeader;
        private CancellationTokenSource _disconnectCts;

        /// <inheritdoc/>
        public HttpDownloaderClient()
        {
            _ownsClient = true;
        }

        /// <summary>
        /// Initializes a new instance of <see cref="HttpDownloaderClient"/> using <see cref="IHttpClientFactory"/>.
        /// </summary>
        /// <param name="httpClientFactory">Factory used to create managed <see cref="HttpClient"/> instances.</param>
        public HttpDownloaderClient(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _ownsClient = false;
        }

        /// <summary>
        /// Initializes a new instance of <see cref="HttpDownloaderClient"/> with an external <see cref="HttpClient"/>.
        /// </summary>
        /// <param name="client">External client used for special settings and mocking</param>
        public HttpDownloaderClient(HttpClient client)
        {
            _client = client;
            _baseAddress = client?.BaseAddress;
            _ownsClient = false;
        }

        #region IDownloaderClient

        /// <inheritdoc/>
        public override TransportProtocols Protocol => TransportProtocols.Http;

        /// <inheritdoc/>
        public override bool IsConnected => _baseAddress != null && _baseAddress.Host.IsValidIpAddress();

        /// <inheritdoc/>
        protected override Task Connect(IPEndPoint connection, NetworkCredential credentials, int connectionTimeout = 2000, int operationTimeout = 2000, Dictionary<string, string> connectionProperties = null, CancellationToken token = default)
        {
            var uriBuilder = new UriBuilder(Uri.UriSchemeHttp, connection.Address.ToString(), connection.Port);

            if (!Uri.TryCreate(uriBuilder.Uri.ToString(), UriKind.Absolute, out Uri baseAddress) || !Uri.IsWellFormedUriString(baseAddress.ToString(), UriKind.Absolute))
            {
                throw new UriFormatException($"Invalid Uri: {uriBuilder.Uri}");
            }

            _baseAddress = baseAddress;
            _operationTimeout = TimeSpan.FromMilliseconds(operationTimeout);
            _requestHeaders = connectionProperties != null && connectionProperties.Count > 0
                ? new Dictionary<string, string>(connectionProperties)
                : null;

            if (!string.IsNullOrEmpty(credentials.UserName) || !string.IsNullOrEmpty(credentials.Password))
            {
                var tokenBytes = Encoding.UTF8.GetBytes($"{credentials.UserName}:{credentials.Password}");
                _authHeader = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(tokenBytes));
            }
            else
            {
                _authHeader = null;
            }

            _disconnectCts?.Dispose();
            _disconnectCts = new CancellationTokenSource();

            if (_client == null && _httpClientFactory == null)
            {
                _client = new HttpClient();
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        protected override Task DeleteResource(Uri resource, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        protected override Task Disconnect(CancellationToken token = default)
        {
            _disconnectCts?.Cancel();
            _baseAddress = null;

            if (_ownsClient && _client != null)
            {
                _client.CancelPendingRequests();
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        protected override async Task<FileInfo> DownloadResource(FileInfo file, Uri remote, CancellationToken token = default)
        {
            var client = _client ?? _httpClientFactory.CreateClient(nameof(HttpDownloaderClient));

            using var timeoutCts = new CancellationTokenSource(_operationTimeout);
            using var linkedCts = _disconnectCts != null
                ? CancellationTokenSource.CreateLinkedTokenSource(token, timeoutCts.Token, _disconnectCts.Token)
                : CancellationTokenSource.CreateLinkedTokenSource(token, timeoutCts.Token);

            using var request = new HttpRequestMessage(HttpMethod.Get, remote);

            if (_authHeader != null)
            {
                request.Headers.Authorization = _authHeader;
            }

            if (_requestHeaders != null)
            {
                foreach (var prop in _requestHeaders)
                {
                    request.Headers.TryAddWithoutValidation(prop.Key, prop.Value);
                }
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token).ConfigureAwait(false);

            if (response.IsSuccessStatusCode && response.Content != null)
            {
                await using var contentStream = await response.Content.ReadAsStreamAsync(linkedCts.Token).ConfigureAwait(false);
                await using var fileStream = new FileStream(file.FullName, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await contentStream.CopyToAsync(fileStream, linkedCts.Token).ConfigureAwait(false);

                return file;
            }

            throw new HttpRequestException(response.StatusCode.ToString());
        }

        /// <inheritdoc/>
        protected override Task<IEnumerable<Uri>> ListResources(string path, CancellationToken token = default, params string[] query)
        {
            List<Uri> results = [];

            if (Uri.TryCreate(_baseAddress, path, out Uri baseAddress) && Uri.IsWellFormedUriString(baseAddress.ToString(), UriKind.Absolute))
            {
                if (query == null || query.Length <= 0)
                {
                    results.Add(baseAddress);
                }
                else
                {
                    foreach (var f in query)
                    {
                        var escapedTerm = f?.Replace(" ", "%20");

                        if (!string.IsNullOrEmpty(escapedTerm)
                            && Uri.IsWellFormedUriString(Uri.EscapeDataString(f), UriKind.Relative)
                            && Uri.TryCreate(baseAddress.AbsoluteUri + escapedTerm, UriKind.Absolute, out Uri result))
                        {
                            results.Add(result);
                        }
                        else
                        {
                            throw new UriFormatException($"Invalid search term: {f}");
                        }
                    }
                }
            }
            else
            {
                throw new UriFormatException($"Invalid path: {path}");
            }

            return Task.FromResult<IEnumerable<Uri>>(results);
        }

        #endregion

        /// <inheritdoc/>
        protected override void DisposeManagedCode()
        {
            if (_disconnectCts != null)
            {
                _disconnectCts.Cancel();
                _disconnectCts.Dispose();
                _disconnectCts = null;
            }

            _baseAddress = null;

            if (_ownsClient && _client != null)
            {
                _client.CancelPendingRequests();
                _client.Dispose();
                _client = null;
            }
        }
    }
}
