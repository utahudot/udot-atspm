#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Extensions/MoveToToolkit.cs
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
using System.ComponentModel;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.ATSPM.Infrastructure.Workflows;

namespace Utah.Udot.Atspm.Infrastructure.Extensions
{
    //HACK: move to toolkit
    public static class WorkflowExtensions
    {
        public static async Task BatchRunAsync<TInput, TOutput>(this Func<WorkflowBase<TInput, TOutput>> factory, IAsyncEnumerable<TInput> source, int batchSize, int parallelInstances, CancellationToken cancellationToken)
        {
            var batcher = new BatchBlock<TInput>(batchSize, new GroupingDataflowBlockOptions
            {
                BoundedCapacity = batchSize * (parallelInstances + 2),
                CancellationToken = cancellationToken
            });

            var manager = new ActionBlock<TInput[]>(async chunk =>
            {
                var workflow = factory();

                await workflow.Initialize();

                workflow.Output.LinkTo(DataflowBlock.NullTarget<TOutput>(), new DataflowLinkOptions { PropagateCompletion = true });

                foreach (var item in chunk)
                {
                    await workflow.Input.SendAsync(item, cancellationToken);
                }

                workflow.Input.Complete();

                await workflow.Output.Completion;
            },
            new ExecutionDataflowBlockOptions
            {
                MaxDegreeOfParallelism = parallelInstances,
                BoundedCapacity = parallelInstances + 1,
                CancellationToken = cancellationToken
            });

            batcher.LinkTo(manager, new DataflowLinkOptions { PropagateCompletion = true });

            await foreach (var item in source.WithCancellation(cancellationToken))
            {
                await batcher.SendAsync(item, cancellationToken);
            }
            batcher.Complete();

            await manager.Completion;
        }

        public static Task WhenInitialized(this ISupportInitializeNotification service)
        {
            if (service.IsInitialized)
                return Task.CompletedTask;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            void Handler(object s, EventArgs e)
            {
                service.Initialized -= Handler;
                tcs.TrySetResult(true);
            }

            service.Initialized += Handler;

            if (service.IsInitialized)
            {
                service.Initialized -= Handler;
                tcs.TrySetResult(true);
            }

            return tcs.Task;
        }
    }

    //HACK: move to udot-netstandard-toolkit (Utah.Udot.NetStandardToolkit.Extensions.DateTimeExtensions)
    /// <summary>
    /// Extension methods for <see cref="DateTime"/> precision handling.
    /// </summary>
    public static class DateTimeExtensions
    {
        /// <summary>
        /// Truncates a <see cref="DateTime"/> value down to the specified <paramref name="resolution"/>,
        /// preserving <see cref="DateTime.MinValue"/>, <see cref="DateTime.MaxValue"/>, and <see cref="DateTime.Kind"/>.
        /// </summary>
        /// <param name="dateTime">The timestamp to truncate.</param>
        /// <param name="resolution">The precision interval to truncate to.</param>
        /// <returns>The truncated <see cref="DateTime"/> value.</returns>
        public static DateTime Truncate(this DateTime dateTime, TimeSpan resolution)
        {
            if (resolution <= TimeSpan.Zero || dateTime == DateTime.MinValue || dateTime == DateTime.MaxValue)
            {
                return dateTime;
            }

            return new DateTime(dateTime.Ticks - (dateTime.Ticks % resolution.Ticks), dateTime.Kind);
        }
    }

    //HACK: move to udot-netstandard-toolkit (Utah.Udot.NetStandardToolkit.Extensions.ServiceCollectionExtensions)
    /// <summary>
    /// Extension methods for <see cref="IServiceCollection"/> interface discovery registration.
    /// </summary>
    public static class ServiceCollectionToolkitExtensions
    {
        /// <summary>
        /// Registers all concrete implementations of <typeparamref name="T"/> from non-dynamic loaded assemblies.
        /// </summary>
        /// <typeparam name="T">The service interface type to register implementations for.</typeparam>
        /// <param name="services">The service collection.</param>
        /// <param name="lifetime">The service lifetime (defaults to <see cref="ServiceLifetime.Transient"/>).</param>
        /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
        public static IServiceCollection RegisterServicesByInterface<T>(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Transient)
        {
            var serviceType = typeof(T);
            var implementationTypes = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic)
                .SelectMany(a => a.GetTypes())
                .Where(t => !t.IsAbstract && !t.IsInterface && serviceType.IsAssignableFrom(t));

            foreach (var implementationType in implementationTypes)
            {
                services.Add(new ServiceDescriptor(serviceType, implementationType, lifetime));
            }

            return services;
        }
    }
}
