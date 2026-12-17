#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.ATSPM.Infrastructure.WorkflowSteps/DownloadDeviceData.cs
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
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.ATSPM.Infrastructure.WorkflowSteps
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// Connects to <see cref="Device"/> and downloads event logs using the applicable <see cref="IDeviceDownloader"/>.
    /// </summary>
    public class DownloadDeviceData : TransformManyProcessStepBaseAsync<Device, Tuple<Device, FileInfo>>
    {
        private readonly IServiceScopeFactory _services;

        /// <summary>
        /// Initializes a new instance of the <see cref="DownloadDeviceData"/> class.
        /// </summary>
        /// <param name="services">The service scope factory used to resolve <see cref="IDeviceDownloader"/> implementations.</param>
        /// <param name="dataflowBlockOptions">Optional execution options for the underlying dataflow block.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
        public DownloadDeviceData(
            IServiceScopeFactory services,
            ExecutionDataflowBlockOptions dataflowBlockOptions = default,
            bool enablePerItemTracing = false)
            : base(dataflowBlockOptions, enablePerItemTracing)
        {
            _services = services;
        }

        /// <inheritdoc/>
        protected override async IAsyncEnumerable<Tuple<Device, FileInfo>> ProcessAsync(
            Device input,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await using var scope = _services.CreateAsyncScope();

            var downloader = scope.ServiceProvider.GetServices<IDeviceDownloader>().FirstOrDefault(c => c.CanExecute(input));

            if (downloader == null)
            {
                yield break;
            }

            await using var enumerator = downloader.Execute(input, cancellationToken).GetAsyncEnumerator(cancellationToken);

            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    RecordHandledError(ex, $"Device {input.Id} ({input.Ipaddress})");
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                yield return enumerator.Current;
            }
        }
    }
}
