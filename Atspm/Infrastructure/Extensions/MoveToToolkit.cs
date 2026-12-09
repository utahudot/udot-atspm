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
using System.Reflection;
using System.Text;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.ATSPM.Infrastructure.Workflows;

namespace Utah.Udot.Atspm.Infrastructure.Extensions
{
    //HACK: move to toolkit
    /// <summary>
    /// Extension methods for executing TPL Dataflow workflows and awaiting initialization notifications.
    /// </summary>
    public static class WorkflowExtensions
    {
        /// <summary>
        /// Batches items from <paramref name="source"/> and executes them across concurrent workflow instances created by <paramref name="factory"/>.
        /// </summary>
        /// <typeparam name="TInput">The workflow input item type.</typeparam>
        /// <typeparam name="TOutput">The workflow output item type.</typeparam>
        /// <param name="factory">Factory creating a new <see cref="WorkflowBase{TIn, TOut}"/> instance per batch.</param>
        /// <param name="source">The asynchronous stream of input items.</param>
        /// <param name="batchSize">The maximum number of items per workflow batch.</param>
        /// <param name="parallelInstances">The maximum number of workflow instances to execute concurrently.</param>
        /// <param name="cancellationToken">A token to observe for cancellation.</param>
        /// <returns>A <see cref="Task"/> that completes when all batches have finished processing.</returns>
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

        /// <summary>
        /// Returns a <see cref="Task"/> that completes when <paramref name="service"/> raises <see cref="ISupportInitializeNotification.Initialized"/> or immediately if already initialized.
        /// </summary>
        /// <param name="service">The service supporting initialization notifications.</param>
        /// <returns>A <see cref="Task"/> representing completion of initialization.</returns>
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
                .SelectMany(GetLoadableTypes)
                .Where(t => !t.IsAbstract && !t.IsInterface && !t.IsGenericTypeDefinition && serviceType.IsAssignableFrom(t));

            foreach (var implementationType in implementationTypes)
            {
                services.Add(new ServiceDescriptor(serviceType, implementationType, lifetime));
            }

            return services;
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
        }
    }

    /// <summary>
    /// Extension methods for sanitizing and validating file names and paths.
    /// </summary>
    public static class PathStringExtensions
    {
        private static readonly HashSet<char> InvalidFileNameChars = [.. Path.GetInvalidFileNameChars()];
        private static readonly HashSet<char> InvalidPathChars = [.. Path.GetInvalidPathChars()];

        /// <summary>
        /// Trims <paramref name="value"/> and removes control characters and invalid file name characters.
        /// </summary>
        /// <param name="value">The raw path segment or file name to sanitize.</param>
        /// <returns>The sanitized string, or <see cref="string.Empty"/> when <paramref name="value"/> is null or whitespace.</returns>
        public static string SanitizeFileName(this string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var trimmed = value.Trim();
            var sb = new StringBuilder(trimmed.Length);

            foreach (var c in trimmed)
            {
                if (!char.IsControl(c) && !InvalidFileNameChars.Contains(c))
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Determines whether <paramref name="value"/> contains any control or invalid file name characters.
        /// </summary>
        /// <param name="value">The file name to inspect.</param>
        /// <returns><see langword="true"/> if an invalid character is present; otherwise <see langword="false"/>.</returns>
        public static bool HasInvalidFileNameChars(this string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            foreach (var c in value)
            {
                if (char.IsControl(c) || InvalidFileNameChars.Contains(c))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether <paramref name="value"/> contains any control or invalid path characters.
        /// </summary>
        /// <param name="value">The path to inspect.</param>
        /// <returns><see langword="true"/> if an invalid character is present; otherwise <see langword="false"/>.</returns>
        public static bool HasInvalidPathChars(this string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            foreach (var c in value)
            {
                if (char.IsControl(c) || InvalidPathChars.Contains(c))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
