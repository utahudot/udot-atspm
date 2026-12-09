#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients/FluentFTPDownloaderClient.cs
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
using FluentFTP.Exceptions;
using System.Net;
using System.Text.RegularExpressions;
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients
{
    /// <summary>
    /// Connect to services and interact with their file directories using <see cref="IAsyncFtpClient"/>
    /// </summary>
    public partial class FluentFTPDownloaderClient : DownloaderClientBase
    {
        private readonly bool _ownsClient;
        private IAsyncFtpClient _client;

        /// <inheritdoc/>
        public FluentFTPDownloaderClient()
        {
            _ownsClient = true;
        }

        /// <summary>
        /// Initializes a new instance of <see cref="FluentFTPDownloaderClient"/> with an external client.
        /// </summary>
        /// <param name="client">External client used for special settings and mocking</param>
        public FluentFTPDownloaderClient(IAsyncFtpClient client)
        {
            _client = client;
            _ownsClient = false;
        }

        #region IDownloaderClient

        /// <inheritdoc/>
        public override TransportProtocols Protocol => TransportProtocols.Ftp;

        /// <inheritdoc/>
        public override bool IsConnected => _client != null && _client.IsConnected;

        /// <inheritdoc/>
        protected override async Task Connect(IPEndPoint connection, NetworkCredential credentials, int connectionTimeout = 2000, int operationTimeout = 2000, Dictionary<string, string> connectionProperties = null, CancellationToken token = default)
        {
            if (_ownsClient)
            {
                _client?.Dispose();
                _client = new AsyncFtpClient();
            }

            _client.Host = connection.Address.ToString();
            _client.Port = connection.Port;
            _client.Credentials = credentials;
            _client.Config.ConnectTimeout = connectionTimeout;
            _client.Config.ReadTimeout = operationTimeout;
            _client.Config.WriteTimeout = operationTimeout;
            _client.Config.DataConnectionConnectTimeout = connectionTimeout;
            _client.Config.DataConnectionReadTimeout = operationTimeout;

            if (connectionProperties != null)
            {
                if (connectionProperties.TryGetValue("DataConnectionConnectTimeout", out string v1) && int.TryParse(v1, out int r1))
                {
                    _client.Config.DataConnectionConnectTimeout = r1;
                }

                if (connectionProperties.TryGetValue("DataConnectionReadTimeout", out string v2) && int.TryParse(v2, out int r2))
                {
                    _client.Config.DataConnectionReadTimeout = r2;
                }

                if (connectionProperties.TryGetValue("WriteTimeout", out string vWrite) && int.TryParse(vWrite, out int rWrite))
                {
                    _client.Config.WriteTimeout = rWrite;
                }

                if (connectionProperties.TryGetValue("DataConnectionType", out string v3) && Enum.TryParse(typeof(FtpDataConnectionType), v3, true, out object r3))
                {
                    _client.Config.DataConnectionType = (FtpDataConnectionType)r3;
                }

                if (connectionProperties.TryGetValue("Encoding", out string v5))
                {
                    _client.Encoding = v5 switch
                    {
                        "ASCII" => System.Text.Encoding.ASCII,
                        "UTF8" => System.Text.Encoding.UTF8,
                        "Unicode" => System.Text.Encoding.Unicode,
                        _ => System.Text.Encoding.Default
                    };
                }

                if (connectionProperties.TryGetValue("InternetProtocolVersions", out string v6) && Enum.TryParse(typeof(FtpIpVersion), v6, true, out object r6))
                {
                    _client.Config.InternetProtocolVersions = (FtpIpVersion)r6;
                }

                if (connectionProperties.TryGetValue("RetryAttempts", out string v7) && int.TryParse(v7, out int r7))
                {
                    _client.Config.RetryAttempts = r7;
                }

                if (connectionProperties.TryGetValue("NoopInterval", out string v8) && int.TryParse(v8, out int r8))
                {
                    _client.Config.NoopInterval = r8;
                }

                if (connectionProperties.TryGetValue("ListingParser", out string vParser) && Enum.TryParse(typeof(FtpParser), vParser, true, out object rParser))
                {
                    _client.Config.ListingParser = (FtpParser)rParser;
                }

                if (connectionProperties.TryGetValue("AutoConnect", out string v4) && bool.TryParse(v4, out bool r4) && r4)
                {
                    var profile = await _client.AutoConnect(token);
                    if (profile == null)
                    {
                        throw new FtpException($"FluentFTP AutoConnect failed to determine a valid connection profile for {_client.Host}:{_client.Port}.");
                    }

                    return;
                }
            }

            await _client.Connect(token);
        }

        /// <inheritdoc/>
        protected override async Task DeleteResource(Uri resource, CancellationToken token = default)
        {
            await _client.DeleteFile(NormalizeRemotePath(resource.LocalPath), token);
        }

        /// <inheritdoc/>
        protected override async Task Disconnect(CancellationToken token = default)
        {
            if (_client != null && _client.IsConnected)
            {
                await _client.Disconnect(token);
            }
        }

        /// <inheritdoc/>
        protected override async Task<FileInfo> DownloadResource(FileInfo file, Uri remote, CancellationToken token = default)
        {
            FtpStatus result = await _client.DownloadFile(file.FullName, NormalizeRemotePath(remote.LocalPath), FtpLocalExists.Overwrite, FtpVerify.None, null, token);

            if (result == FtpStatus.Success)
                return file;

            throw new FtpException($"FluentFTP failed to download resource. Status: {result}");
        }

        /// <inheritdoc/>
        protected override async Task<IEnumerable<Uri>> ListResources(string path, CancellationToken token = default, params string[] query)
        {
            var normalizedPath = NormalizeRemotePath(path);
            var result = await _client.GetListing(normalizedPath, FtpListOption.Auto, token);

            var matchedFiles = result
                .Where(w => w.Type == FtpObjectType.File)
                .Where(w => query == null || query.Length == 0 || query.Any(a => w.Name.Contains(a)))
                .ToList();

            if (matchedFiles.Count == 0)
            {
                return [];
            }

            var maxModified = matchedFiles.Max(m => m.RawModified);

            return matchedFiles
                .Where(w => w.RawModified != maxModified)
                .Select(s => new UriBuilder(Uri.UriSchemeFtp, _client.Host, _client.Port, CleanListedFullName(s.FullName)).Uri)
                .ToList();
        }

        #endregion

        /// <inheritdoc/>
        protected override void DisposeManagedCode()
        {
            if (_client != null)
            {
                if (_ownsClient)
                {
                    _client.Dispose();
                }

                _client = null;
            }
        }

        private static string NormalizeRemotePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return path;
            }

            return DuplicateSlashRegex().Replace(path, "/");
        }

        private static string CleanListedFullName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return fullName;
            }

            var normalized = NormalizeRemotePath(fullName);
            var lastSlash = normalized.LastIndexOf('/');

            if (lastSlash >= 0 && lastSlash < normalized.Length - 1)
            {
                var directory = normalized[..(lastSlash + 1)];
                var fileName = LeadingTimePrefixRegex().Replace(normalized[(lastSlash + 1)..], string.Empty);
                return directory + fileName;
            }

            return LeadingTimePrefixRegex().Replace(normalized, string.Empty);
        }

        [GeneratedRegex("/{2,}")]
        private static partial Regex DuplicateSlashRegex();

        [GeneratedRegex(@"^\d{2}:\d{2}\s+")]
        private static partial Regex LeadingTimePrefixRegex();
    }
}