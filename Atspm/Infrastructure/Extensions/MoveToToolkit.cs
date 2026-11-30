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

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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

    /// <summary>
    /// Service collection extensions for configuring environment-aware HTTP logging.
    /// </summary>
    /// <remarks>
    /// Move to <c>Microsoft.Extensions.DependencyInjection.ServiceCollectionExtensions</c> (<c>NetStandardToolkit/Extensions/ServiceCollectionExtensions.cs</c>).
    /// </remarks>
    public static class HttpLoggingServiceCollectionExtensions
    {
        /// <summary>
        /// Registers environment-aware HTTP logging that avoids logging request/response bodies and sensitive headers in staging and production.
        /// </summary>
        /// <param name="services">The service collection to configure.</param>
        /// <param name="host">The host builder context used to inspect the current environment.</param>
        /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
        public static IServiceCollection AddConfiguredHttpLogging(this IServiceCollection services, HostBuilderContext host)
        {
            services.AddHttpLogging(options =>
            {
                options.CombineLogs = true;

                if (host.HostingEnvironment.IsDevelopment())
                {
                    options.LoggingFields =
                        HttpLoggingFields.RequestMethod |
                        HttpLoggingFields.RequestPath |
                        HttpLoggingFields.RequestQuery |
                        HttpLoggingFields.RequestHeaders |
                        HttpLoggingFields.ResponseStatusCode |
                        HttpLoggingFields.ResponseHeaders |
                        HttpLoggingFields.Duration;
                }
                else
                {
                    options.LoggingFields =
                        HttpLoggingFields.RequestMethod |
                        HttpLoggingFields.RequestPath |
                        HttpLoggingFields.RequestQuery |
                        HttpLoggingFields.ResponseStatusCode |
                        HttpLoggingFields.Duration;
                }
            });

            return services;
        }
    }

    /// <summary>
    /// Application builder extensions for applying standard HTTP security response headers.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Extensions.ApplicationBuilderExtensions</c> (<c>NetStandardToolkit/Extensions/ApplicationBuilderExtensions.cs</c>).
    /// </remarks>
    public static class SecurityHeadersApplicationBuilderExtensions
    {
        /// <summary>
        /// Adds defensive HTTP security response headers (<c>X-Content-Type-Options</c>, <c>X-Frame-Options</c>,
        /// <c>Referrer-Policy</c>, and <c>Permissions-Policy</c>) to all responses.
        /// </summary>
        /// <param name="app">The application builder pipeline.</param>
        /// <returns>The updated <see cref="IApplicationBuilder"/>.</returns>
        public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        {
            return app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["X-Frame-Options"] = "DENY";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                context.Response.Headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";

                await next();
            });
        }
    }
}
