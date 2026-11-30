#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/IDataExportService.cs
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

namespace Utah.Udot.Atspm.Services.DataFormatting
{
    /// <summary>
    /// Resolves registered <see cref="IDataFormatter"/> implementations and streams formatted data to an output stream.
    /// </summary>
    public interface IDataExportService
    {
        /// <summary>
        /// All registered <see cref="IDataFormatter"/> instances.
        /// </summary>
        IReadOnlyList<IDataFormatter> Formatters { get; }

        /// <summary>
        /// Resolves the best matching <see cref="IDataFormatter"/> for the requested format or HTTP <c>Accept</c> media types.
        /// </summary>
        /// <param name="requestedFormat">Optional explicit format name (e.g., <c>csv</c>, <c>json</c>).</param>
        /// <param name="acceptedMediaTypes">Optional ordered list of client-accepted media types from the HTTP <c>Accept</c> header.</param>
        /// <param name="isHeterogeneous">True when the data stream may contain multiple record schemas.</param>
        /// <returns>The matching <see cref="IDataFormatter"/>, or <c>null</c> if no registered formatter can satisfy the request.</returns>
        IDataFormatter? ResolveFormatter(
            string? requestedFormat,
            IReadOnlyList<string>? acceptedMediaTypes,
            bool isHeterogeneous);

        /// <summary>
        /// Exports an asynchronous data stream to <paramref name="output"/> using the selected <paramref name="formatter"/>.
        /// </summary>
        /// <typeparam name="T">The repository item type.</typeparam>
        /// <param name="data">The asynchronous stream of records or compressed batches.</param>
        /// <param name="recordType">The concrete CLR type representing the row schema.</param>
        /// <param name="formatter">The resolved formatter.</param>
        /// <param name="output">The destination stream.</param>
        /// <param name="options">Optional formatting options.</param>
        /// <param name="cancellationToken">Token used to cancel export.</param>
        /// <returns>A task representing the asynchronous export operation.</returns>
        Task ExportAsync<T>(
            IAsyncEnumerable<T> data,
            Type recordType,
            IDataFormatter formatter,
            Stream output,
            DataFormatOptions? options = null,
            CancellationToken cancellationToken = default);
    }
}
