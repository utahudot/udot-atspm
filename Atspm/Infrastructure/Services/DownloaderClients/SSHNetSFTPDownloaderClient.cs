#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients/SSHNetSFTPDownloaderClient.cs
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

using Renci.SshNet;
using Renci.SshNet.Sftp;
using System.Net;
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients
{
    /// <summary>
    /// Connect to services and interact with their file directories using <see cref="ISftpClientWrapper"/>
    /// </summary>
    public class SSHNetSFTPDownloaderClient : DownloaderClientBase
    {
        private readonly bool _ownsClient;
        private ISftpClientWrapper _client;

        /// <inheritdoc/>
        public SSHNetSFTPDownloaderClient()
        {
            _ownsClient = true;
        }

        /// <summary>
        /// Initializes a new instance of <see cref="SSHNetSFTPDownloaderClient"/> with an external client wrapper.
        /// </summary>
        /// <param name="client">External client used for special settings and mocking</param>
        public SSHNetSFTPDownloaderClient(ISftpClientWrapper client)
        {
            _client = client;
            _ownsClient = false;
        }

        #region IDownloaderClient

        /// <inheritdoc/>
        public override TransportProtocols Protocol => TransportProtocols.Sftp;

        /// <inheritdoc/>
        public override bool IsConnected => _client != null && _client.IsConnected;

        /// <inheritdoc/>
        protected override async Task Connect(IPEndPoint connection, NetworkCredential credentials, int connectionTimeout = 2000, int operationTimeout = 2000, Dictionary<string, string> connectionProperties = null, CancellationToken token = default)
        {
            var connectionInfo = new ConnectionInfo(
                connection.Address.ToString(),
                connection.Port,
                credentials.UserName,
                new PasswordAuthenticationMethod(credentials.UserName, credentials.Password))
            {
                Timeout = TimeSpan.FromMilliseconds(connectionTimeout)
            };

            if (_ownsClient)
            {
                if (_client != null)
                {
                    if (_client.IsConnected)
                    {
                        _client.Disconnect();
                    }

                    _client.Dispose();
                }

                _client = new SftpClientWrapper(connectionInfo);
            }

            _client.OperationTimeout = TimeSpan.FromMilliseconds(operationTimeout);

            await _client.ConnectAsync(token);
        }

        /// <inheritdoc/>
        protected override async Task DeleteResource(Uri resource, CancellationToken token = default)
        {
            await _client.DeleteAsync(resource.LocalPath, token);
        }

        /// <inheritdoc/>
        protected override Task Disconnect(CancellationToken token = default)
        {
            if (_client != null && _client.IsConnected)
            {
                _client.Disconnect();
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        protected override async Task<FileInfo> DownloadResource(FileInfo file, Uri remote, CancellationToken token = default)
        {
            return await _client.DownloadFileAsync(file.FullName, remote.LocalPath, token);
        }

        /// <inheritdoc/>
        protected override async Task<IEnumerable<Uri>> ListResources(string path, CancellationToken token = default, params string[] query)
        {
            var result = (await _client.ListDirectoryAsync(path, token, query)).ToList();

            if (result.Count == 0)
            {
                return [];
            }

            var maxLastWriteTime = result.Max(m => m.LastWriteTime);

            return result
                .Where(w => w.LastWriteTime != maxLastWriteTime)
                .Select(s => new UriBuilder(Uri.UriSchemeSftp, _client.ConnectionInfo.Host, _client.ConnectionInfo.Port, s.FullName).Uri)
                .ToList();
        }

        #endregion

        /// <inheritdoc/>
        protected override void DisposeManagedCode()
        {
            if (_client != null)
            {
                if (_client.IsConnected)
                {
                    try
                    {
                        _client.Disconnect();
                    }
                    catch
                    {
                    }
                }

                if (_ownsClient)
                {
                    _client.Dispose();
                }

                _client = null;
            }
        }
    }

    /// <summary>
    /// Interface wrapper for Renci.SshNet so it can be mocked, tested and injected
    /// </summary>
    public interface ISftpClientWrapper : ISftpClient
    {
        /// <summary>
        /// Downloads a remote file to the specified local path asynchronously.
        /// </summary>
        /// <param name="localPath">The local destination file path.</param>
        /// <param name="remotePath">The remote SFTP file path.</param>
        /// <returns>The downloaded <see cref="FileInfo"/>.</returns>
        Task<FileInfo> DownloadFileAsync(string localPath, string remotePath);

        /// <summary>
        /// Downloads a remote file to the specified local path asynchronously.
        /// </summary>
        /// <param name="localPath">The local destination file path.</param>
        /// <param name="remotePath">The remote SFTP file path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The downloaded <see cref="FileInfo"/>.</returns>
        Task<FileInfo> DownloadFileAsync(string localPath, string remotePath, CancellationToken token);

        /// <summary>
        /// Lists regular files in the specified remote directory matching optional substring filters.
        /// </summary>
        /// <param name="directory">The remote SFTP directory path.</param>
        /// <param name="filters">Optional filename substring filters.</param>
        /// <returns>Matching remote files.</returns>
        Task<IEnumerable<ISftpFile>> ListDirectoryAsync(string directory, params string[] filters);

        /// <summary>
        /// Lists regular files in the specified remote directory matching optional substring filters.
        /// </summary>
        /// <param name="directory">The remote SFTP directory path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="filters">Optional filename substring filters.</param>
        /// <returns>Matching remote files.</returns>
        Task<IEnumerable<ISftpFile>> ListDirectoryAsync(string directory, CancellationToken token, params string[] filters);
    }

    /// <summary>
    /// Implementation wrapper for Renci.SshNet so it can be mocked, tested and injected
    /// </summary>
    public class SftpClientWrapper : SftpClient, ISftpClientWrapper
    {
        /// <inheritdoc/>
        public SftpClientWrapper(ConnectionInfo connectionInfo) : base(connectionInfo) { }

        /// <inheritdoc/>
        public SftpClientWrapper(string host, string username, string password) : base(host, username, password) { }

        /// <inheritdoc/>
        public SftpClientWrapper(string host, string username, params PrivateKeyFile[] keyFiles) : base(host, username, keyFiles) { }

        /// <inheritdoc/>
        public SftpClientWrapper(string host, int port, string username, string password) : base(host, port, username, password) { }

        /// <inheritdoc/>
        public SftpClientWrapper(string host, int port, string username, params PrivateKeyFile[] keyFiles) : base(host, port, username, keyFiles) { }

        /// <inheritdoc/>
        public Task<FileInfo> DownloadFileAsync(string localPath, string remotePath)
        {
            return DownloadFileAsync(localPath, remotePath, CancellationToken.None);
        }

        /// <inheritdoc/>
        public async Task<FileInfo> DownloadFileAsync(string localPath, string remotePath, CancellationToken token)
        {
            var fileInfo = new FileInfo(localPath);
            fileInfo.Directory?.Create();

            await using (var fileStream = fileInfo.Create())
            {
                await base.DownloadFileAsync(remotePath, fileStream, token);
            }

            return fileInfo;
        }

        /// <inheritdoc/>
        public Task<IEnumerable<ISftpFile>> ListDirectoryAsync(string directory, params string[] filters)
        {
            return ListDirectoryAsync(directory, CancellationToken.None, filters);
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<ISftpFile>> ListDirectoryAsync(string directory, CancellationToken token, params string[] filters)
        {
            var results = new List<ISftpFile>();

            await foreach (var file in base.ListDirectoryAsync(directory, token).WithCancellation(token))
            {
                if (file.IsRegularFile && (filters == null || filters.Length == 0 || filters.Any(a => file.FullName.Contains(a))))
                {
                    results.Add(file);
                }
            }

            return results;
        }
    }
}
