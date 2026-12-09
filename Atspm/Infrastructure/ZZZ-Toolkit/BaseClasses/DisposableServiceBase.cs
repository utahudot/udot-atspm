#nullable enable

using System.Collections.ObjectModel;

namespace Utah.Udot.Atspm.Infrastructure.Toolkit.BaseClasses
{
    using Utah.Udot.Atspm.Infrastructure.Toolkit.Interfaces;
    /// <summary>
    /// Provides a thread-safe base implementation for disposable services with identity and metadata.
    /// </summary>
    public abstract class DisposableServiceBase : IService
    {
        private readonly string _name;
        private readonly Dictionary<string, object> _metadata = [];
        private readonly ReadOnlyDictionary<string, object> _readOnlyMetadata;
        private readonly object _disposeLock = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="DisposableServiceBase"/> class.
        /// </summary>
        /// <param name="name">Optional logical name for the service; defaults to the concrete type name.</param>
        protected DisposableServiceBase(string name = "")
        {
            _name = name;
            _readOnlyMetadata = new ReadOnlyDictionary<string, object>(_metadata);
        }

        /// <inheritdoc/>
        public string Name => string.IsNullOrEmpty(_name) ? GetType().Name : _name;

        /// <inheritdoc/>
        public IReadOnlyDictionary<string, object> Metadata => _readOnlyMetadata;

        /// <inheritdoc/>
        public bool IsDisposed { get; protected set; }

        /// <summary>
        /// Adds or updates a metadata entry for this service.
        /// </summary>
        /// <param name="key">The metadata key.</param>
        /// <param name="value">The metadata value.</param>
        protected void SetMetadata(string key, object value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(value);

            lock (_disposeLock)
            {
                ThrowIfDisposed();
                _metadata[key] = value;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Releases unmanaged resources and optionally releases managed resources.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> to release both managed and unmanaged resources; <see langword="false"/> to release only unmanaged resources.</param>
        protected virtual void Dispose(bool disposing)
        {
            lock (_disposeLock)
            {
                if (IsDisposed)
                {
                    return;
                }

                IsDisposed = true;

                if (disposing)
                {
                    DisposeManaged();
                }

                DisposeUnmanaged();
            }
        }

        /// <summary>
        /// When overridden in a derived class, releases managed resources.
        /// </summary>
        protected virtual void DisposeManaged()
        {
        }

        /// <summary>
        /// When overridden in a derived class, releases unmanaged resources.
        /// </summary>
        protected virtual void DisposeUnmanaged()
        {
        }

        /// <summary>
        /// Throws an <see cref="ObjectDisposedException"/> if this instance has already been disposed.
        /// </summary>
        protected void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
        }
    }
}
