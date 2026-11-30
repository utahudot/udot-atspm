#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services.DataFormatting/DataExportRecord.cs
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
    /// Wraps a data record with optional parent-level metadata columns (such as <c>DeviceId</c>) for tabular export.
    /// </summary>
    /// <param name="Record">The primary record instance being exported.</param>
    /// <param name="ExtraColumns">Optional wrapper-level column values prepended to tabular output.</param>
    public readonly record struct DataExportRecord(
        object Record,
        IReadOnlyList<KeyValuePair<string, object?>>? ExtraColumns = null);
}
