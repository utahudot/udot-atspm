#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Services/IReportService.cs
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

namespace Utah.Udot.Atspm.Services
{
    using Utah.Udot.Atspm.Toolkit.Common;
    using Utah.Udot.Atspm.Toolkit.Interfaces;

    /// <summary>
    /// Report service contract backed by <see cref="IExecutableService{TIn, TOut, TProgress}"/>.
    /// </summary>
    /// <typeparam name="Tin">The report input options type.</typeparam>
    /// <typeparam name="Tout">The report output result type.</typeparam>
    public interface IReportService<Tin, Tout> : IExecutableService<Tin, Tout, ServiceProgress> { }
}
