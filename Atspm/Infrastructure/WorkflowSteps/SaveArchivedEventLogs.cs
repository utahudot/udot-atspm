#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.ATSPM.Infrastructure.WorkflowSteps/SaveArchivedEventLogs.cs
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
    /// Persists <see cref="CompressedEventLogBase"/> entries.
    /// </summary>
    public class SaveArchivedEventLogs : TransformManyProcessStepBaseAsync<CompressedEventLogBase, CompressedEventLogBase>
    {
        private readonly IServiceScopeFactory _services;

        /// <summary>
        /// Initializes a new instance of the <see cref="SaveArchivedEventLogs"/> class.
        /// </summary>
        /// <param name="services">The service scope factory used to resolve <see cref="IEventLogRepository"/>.</param>
        /// <param name="dataflowBlockOptions">Optional execution options for the underlying dataflow block.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
        public SaveArchivedEventLogs(
            IServiceScopeFactory services,
            ExecutionDataflowBlockOptions dataflowBlockOptions = default,
            bool enablePerItemTracing = false)
            : base(dataflowBlockOptions, enablePerItemTracing)
        {
            _services = services;
        }

        /// <inheritdoc/>
        protected override async IAsyncEnumerable<CompressedEventLogBase> ProcessAsync(CompressedEventLogBase input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var scope = _services.CreateAsyncScope();
            var repo = scope.ServiceProvider.GetRequiredService<IEventLogRepository>();

            yield return await repo.Upsert(input);
        }
    }
}
