#nullable enable

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.Common
{
    /// <summary>
    /// Specifies how execution should behave in relation to the <c>CanExecute</c> predicate.
    /// </summary>
    public enum ExecutionType
    {
        /// <summary>
        /// Executes only if <c>CanExecute</c> returns <see langword="true"/>; otherwise returns the default value without throwing.
        /// </summary>
        Conditional,

        /// <summary>
        /// Executes regardless of the result of <c>CanExecute</c>.
        /// </summary>
        Force,

        /// <summary>
        /// Executes only if <c>CanExecute</c> returns <see langword="true"/>; otherwise throws an <see cref="InvalidOperationException"/>.
        /// </summary>
        Require,

        /// <summary>
        /// Executes only if <c>CanExecute</c> returns <see langword="true"/>; otherwise returns the fallback result.
        /// </summary>
        Fallback
    }
}
