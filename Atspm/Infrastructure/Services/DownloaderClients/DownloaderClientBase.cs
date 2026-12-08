#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients/DownloaderClientBase.cs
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
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Infrastructure.Services.DownloaderClients
{
    ///<inheritdoc/>
    public abstract class DownloaderClientBase : ServiceObjectBase, IDownloaderClient
    {
        ///<inheritdoc/>
        public DownloaderClientBase() : base(true) { }

        #region IDownloaderClient

        ///<inheritdoc/>
        public abstract TransportProtocols Protocol { get; }

        ///<inheritdoc/>
        public abstract bool IsConnected { get; }

        /// <inheritdoc/>
        public async Task ConnectAsync(IPEndPoint connection, NetworkCredential credentials, int connectionTimeout = 2000, int operationTimeout = 2000, Dictionary<string, string> connectionProperties = null, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();

            try
            {
                ArgumentNullException.ThrowIfNull(connection);

                ArgumentNullException.ThrowIfNull(credentials);

                await Connect(connection, credentials, connectionTimeout, operationTimeout, connectionProperties, token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new DownloaderClientConnectionException(credentials?.Domain, this, e.Message, e);
            }
        }

        /// <inheritdoc/>
        public async Task DeleteResourceAsync(Uri resource, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();

            if (!IsConnected)
                throw new DownloaderClientConnectionException(null, this, "Client not connected");

            try
            {
                ArgumentNullException.ThrowIfNull(resource);

                await DeleteResource(resource, token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new DownloaderClientDeleteResourceException(resource, this, e.Message, e);
            }
        }

        /// <inheritdoc/>
        public async Task DisconnectAsync(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();

            try
            {
                await Disconnect(token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new DownloaderClientConnectionException(null, this, e.Message, e);
            }
        }

        /// <inheritdoc/>
        public async Task<FileInfo> DownloadResourceAsync(Uri local, Uri remote, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();

            if (!IsConnected)
                throw new DownloaderClientConnectionException(null, this, "Client not connected");

            try
            {
                ArgumentNullException.ThrowIfNull(local);

                ArgumentNullException.ThrowIfNull(remote);

                if (!local.IsFile || !local.IsAbsoluteUri)
                    throw new UriFormatException($"Invalid Uri {nameof(local)} needs to be of scheme type {Uri.UriSchemeFile}");

                if (TryCreateFileInfo(local, out FileInfo file))
                {
                    file.Directory?.Create();

                    return await DownloadResource(file, remote, token);
                }

                throw new UriFormatException($"Invalid local file path: {local.LocalPath}");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new DownloaderClientDownloadResourceException(remote, this, e.Message, e);
            }
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<Uri>> ListResourcesAsync(string path, CancellationToken token = default, params string[] query)
        {
            token.ThrowIfCancellationRequested();

            if (!IsConnected)
                throw new DownloaderClientConnectionException(null, this, "Client not connected");

            try
            {
                return await ListResources(path, token, query);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new DownloaderClientListResourcesException(path, this, e.Message, e);
            }
        }

        #endregion

        /// <summary>
        /// Tries to create a <see cref="FileInfo"/> instance from a valid <see cref="Uri"/> with a <see cref="Uri.UriSchemeFile"/> scheme.
        /// </summary>
        /// <param name="uri">The local file URI.</param>
        /// <param name="file">The resulting <see cref="FileInfo"/> if valid; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if a valid <see cref="FileInfo"/> was created; otherwise <see langword="false"/>.</returns>
        protected bool TryCreateFileInfo(Uri uri, out FileInfo file)
        {
            if (uri != null && uri.IsFile)
            {
                string path = null;

                if (uri.IsUnc && string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
                {
                    path = uri.LocalPath.Replace("\\\\localhost\\", string.Empty, StringComparison.OrdinalIgnoreCase);
                }
                else if (!uri.IsUnc)
                {
                    path = uri.LocalPath;
                }

                if (!string.IsNullOrWhiteSpace(path) && !path.Any(char.IsControl))
                {
                    var invalidPathChars = Path.GetInvalidPathChars();
                    var invalidFileNameChars = Path.GetInvalidFileNameChars();
                    var fileName = Path.GetFileName(path);

                    var pathCheck = !path.Any(c => invalidPathChars.Contains(c));
                    var fileCheck = !string.IsNullOrWhiteSpace(fileName) && !fileName.Any(c => invalidFileNameChars.Contains(c));
                    var extCheck = Path.HasExtension(path);

                    if (pathCheck && fileCheck && extCheck)
                    {
                        file = new FileInfo(path);
                        return true;
                    }
                }
            }

            file = null;
            return false;
        }

        /// <inheritdoc cref="IDownloaderClient.ConnectAsync(IPEndPoint, NetworkCredential, int, int, Dictionary{string, string}, CancellationToken)"/>
        protected abstract Task Connect(IPEndPoint connection, NetworkCredential credentials, int connectionTimeout = 2000, int operationTimeout = 2000, Dictionary<string, string> connectionProperties = null, CancellationToken token = default);

        /// <inheritdoc cref="IDownloaderClient.DeleteResourceAsync(Uri, CancellationToken)"></inheritdoc>
        protected abstract Task DeleteResource(Uri resource, CancellationToken token = default);

        /// <inheritdoc cref="IDownloaderClient.DisconnectAsync(CancellationToken)"></inheritdoc>
        protected abstract Task Disconnect(CancellationToken token = default);

        /// <inheritdoc cref="IDownloaderClient.DownloadResourceAsync(Uri, Uri, CancellationToken)"></inheritdoc>
        protected abstract Task<FileInfo> DownloadResource(FileInfo file, Uri remote, CancellationToken token = default);

        /// <inheritdoc cref="IDownloaderClient.ListResourcesAsync(string, CancellationToken, string[])"></inheritdoc>
        protected abstract Task<IEnumerable<Uri>> ListResources(string path, CancellationToken token = default, params string[] query);
    }
}
