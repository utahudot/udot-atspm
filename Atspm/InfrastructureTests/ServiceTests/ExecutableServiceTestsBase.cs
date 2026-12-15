#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests/ExecutableServiceTestsBase.cs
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

using System;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.NetStandardToolkit.BaseClasses;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests
{
    /// <summary>
    /// Base contract test suite for services inheriting <see cref="ExecutableServiceWithProgressAsyncBase{TIn, TOut, TProgress}"/>
    /// (such as <see cref="Utah.Udot.Atspm.Services.IDeviceDownloader"/> and <see cref="Utah.Udot.Atspm.Services.IEventLogImporter"/>).
    /// </summary>
    /// <typeparam name="TService">Concrete executable service type under test.</typeparam>
    /// <typeparam name="TIn">Service input type.</typeparam>
    /// <typeparam name="TOut">Service output item type.</typeparam>
    /// <typeparam name="TProgress">Service progress report type.</typeparam>
    public abstract class ExecutableServiceTestsBase<TService, TIn, TOut, TProgress>
        where TService : ExecutableServiceWithProgressAsyncBase<TIn, TOut, TProgress>
        where TIn : class
    {
        /// <summary>
        /// Creates a configured instance of the service under test.
        /// </summary>
        protected abstract TService CreateService();

        /// <summary>
        /// Creates an input for which <see cref="IExecuteWithProgressAsync{TIn, TOut, TProgress}.CanExecute(TIn)"/> returns <see langword="true"/>.
        /// </summary>
        protected abstract TIn CreateValidInput();

        /// <summary>
        /// Creates a non-null input for which <see cref="IExecuteWithProgressAsync{TIn, TOut, TProgress}.CanExecute(TIn)"/> returns <see langword="false"/>.
        /// </summary>
        protected abstract TIn CreateInvalidInput();

        [Fact]
        public void CanExecute_ValidInput_ReturnsTrue()
        {
            using var sut = CreateService();

            Assert.True(sut.CanExecute(CreateValidInput()));
        }

        [Fact]
        public void CanExecute_InvalidOrNullInput_ReturnsFalse()
        {
            using var sut = CreateService();

            Assert.False(sut.CanExecute(null));
            Assert.False(sut.CanExecute(CreateInvalidInput()));
        }

        [Fact]
        public async Task Execute_NullInput_ThrowsArgumentNullException()
        {
            using var sut = CreateService();

            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            {
                await foreach (var _ in sut.Execute(null)) { }
            });
        }

        [Fact]
        public async Task Execute_PreCancelledToken_ThrowsOperationCanceledException()
        {
            using var sut = CreateService();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                await foreach (var _ in sut.Execute(CreateValidInput(), cancelToken: cts.Token)) { }
            });
        }

        [Fact]
        public void Dispose_DoesNotThrow()
        {
            var sut = CreateService();
            sut.Dispose();
        }
    }
}
