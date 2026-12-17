#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services/ReportServiceBase.cs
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

#nullable enable

using System.ComponentModel.DataAnnotations;

namespace Utah.Udot.Atspm.Services
{
    using Utah.Udot.Atspm.Toolkit.BaseClasses;
    using Utah.Udot.Atspm.Toolkit.Common;

    /// <summary>
    /// Base class for report services backed by <see cref="ExecutableServiceBase{TIn, TOut}"/>,
    /// providing <see cref="System.ComponentModel.DataAnnotations.Validator"/> input validation,
    /// progress reporting, and built-in OpenTelemetry metrics and trace spans.
    /// </summary>
    /// <typeparam name="Tin">The report input options type.</typeparam>
    /// <typeparam name="Tout">The report output result type.</typeparam>
    public abstract class ReportServiceBase<Tin, Tout> : ExecutableServiceBase<Tin, Tout>, IReportService<Tin, Tout>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ReportServiceBase{Tin, Tout}"/> class.
        /// </summary>
        protected ReportServiceBase()
            : base(autoInitialize: true)
        {
        }

        /// <summary>
        /// Executes the report computation for the specified <paramref name="parameter"/>.
        /// </summary>
        /// <param name="parameter">The validated report options.</param>
        /// <param name="progress">Optional percentage progress reporter.</param>
        /// <param name="cancelToken">A token to observe for cancellation.</param>
        /// <returns>A task representing the report output.</returns>
        public abstract Task<Tout> ExecuteAsync(Tin parameter, IProgress<int>? progress = null, CancellationToken cancelToken = default);

        /// <inheritdoc/>
        public override bool CanExecute(Tin input)
        {
            if (!base.CanExecute(input) || input is null)
            {
                return false;
            }

            var context = new ValidationContext(input);
            var validationResults = new List<ValidationResult>();

            return Validator.TryValidateObject(input, context, validationResults, true);
        }

        /// <inheritdoc/>
        protected override Task<Tout> ProcessAsync(Tin input, IProgress<ServiceProgress>? progress, CancellationToken cancellationToken = default)
        {
            IProgress<int>? intProgress = progress is null
                ? null
                : new ProgressAdapter(percent => progress.Report(new ServiceProgress(Name, "Running", TimeSpan.Zero, percent)));

            return ExecuteAsync(input, intProgress, cancellationToken);
        }

        private sealed class ProgressAdapter(Action<int> handler) : IProgress<int>
        {
            public void Report(int value) => handler(value);
        }
    }
}
