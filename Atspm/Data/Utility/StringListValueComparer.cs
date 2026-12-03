#region license
// Copyright 2026 Utah Departement of Transportation
// for Data - Utah.Udot.Atspm.Data.Utility/StringListValueComparer.cs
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

using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Utah.Udot.Atspm.Data.Utility
{
    /// <summary>
    /// Value comparer for change tracking <see cref="List{T}"/> of <see cref="string"/> properties.
    /// </summary>
    public class StringListValueComparer : ValueComparer<List<string>>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="StringListValueComparer"/>.
        /// </summary>
        public StringListValueComparer() : base(
            (a, b) => Compare(a, b),
            o => ComputeHashCode(o),
            o => CreateSnapshot(o))
        { }

        private static bool Compare(List<string>? a, List<string>? b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a == null || b == null)
            {
                return false;
            }

            return a.SequenceEqual(b, StringComparer.Ordinal);
        }

        private static int ComputeHashCode(List<string>? obj)
        {
            if (obj == null)
            {
                return 0;
            }

            var hash = new HashCode();

            foreach (var item in obj)
            {
                hash.Add(item, StringComparer.Ordinal);
            }

            return hash.ToHashCode();
        }

        private static List<string> CreateSnapshot(List<string>? obj)
        {
            return obj == null ? [] : [.. obj];
        }
    }
}
