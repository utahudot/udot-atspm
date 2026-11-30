#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/IDataFormatter.cs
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
    /// Defines a pluggable formatter that serializes location-scoped data streams into a specific output format.
    /// </summary>
    public interface IDataFormatter
    {
        /// <summary>
        /// Short identifier used in query parameters (e.g., <c>json</c>, <c>csv</c>).
        /// </summary>
        string FormatName { get; }

        /// <summary>
        /// Primary MIME media type produced by this formatter (e.g., <c>application/json</c>, <c>text/csv</c>).
        /// </summary>
        string ContentType { get; }

        /// <summary>
        /// File extension including the leading dot (e.g., <c>.json</c>, <c>.csv</c>).
        /// </summary>
        string FileExtension { get; }

        /// <summary>
        /// Indicates whether this formatter can serialize heterogeneous streams containing multiple record schemas.
        /// </summary>
        bool SupportsHeterogeneousTypes { get; }

        /// <summary>
        /// Indicates whether compressed batch wrappers (<see cref="CompressedDataBase"/>) should be flattened into individual rows.
        /// </summary>
        bool FlattensCompressedData { get; }

        /// <summary>
        /// Indicates whether HTTP responses should include a <c>Content-Disposition: attachment</c> filename header.
        /// </summary>
        bool IsFileDownload { get; }

        /// <summary>
        /// Default property or column casing used when <see cref="DataFormatOptions.Casing"/> is not specified.
        /// </summary>
        PropertyCasing DefaultCasing { get; }

        /// <summary>
        /// Writes the asynchronous sequence of records to <paramref name="output"/>.
        /// </summary>
        /// <param name="records">The asynchronous stream of records to format.</param>
        /// <param name="recordType">The concrete CLR type describing the record schema.</param>
        /// <param name="extraColumnNames">Ordered names of any parent-level extra columns included on each record.</param>
        /// <param name="output">The destination stream.</param>
        /// <param name="options">Formatting options.</param>
        /// <param name="cancellationToken">Token used to cancel writing.</param>
        /// <returns>A task representing the asynchronous write operation.</returns>
        Task WriteAsync(
            IAsyncEnumerable<DataExportRecord> records,
            Type recordType,
            IReadOnlyList<string> extraColumnNames,
            Stream output,
            DataFormatOptions options,
            CancellationToken cancellationToken = default);
    }
}
