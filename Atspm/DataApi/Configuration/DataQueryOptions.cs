#region license
// Copyright 2026 Utah Departement of Transportation
// for DataApi - Utah.Udot.Atspm.DataApi.Configuration/DataQueryOptions.cs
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

namespace Utah.Udot.Atspm.DataApi.Configuration
{
    /// <summary>
    /// Configuration options governing data query validation limits in DataApi.
    /// </summary>
    public class DataQueryOptions
    {
        /// <summary>
        /// Optional maximum allowed date range span in days for data queries. When <c>null</c> or less than or equal to zero, no maximum span is enforced.
        /// </summary>
        public int? MaxDateRangeDays { get; set; }
    }
}
