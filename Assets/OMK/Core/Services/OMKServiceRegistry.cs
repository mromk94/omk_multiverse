using System;
using System.Collections.Generic;

namespace OMK.Core
{
    /// <summary>
    /// Type-keyed service registry. Services are registered under their
    /// interface type (e.g. Register&lt;IGpsService&gt;(service)) and resolved
    /// the same way. Registration order is preserved and used as a stable
    /// iteration order by <see cref="OMKRuntime"/>.
    /// </summary>
    public sealed class OMKServiceRegistry
    {
        readonly List<IOMKService> _ordered = new List<IOMKService>();
        readonly Dictionary<Type, IOMKService> _byType = new Dictionary<Type, IOMKService>();

        /// <summary>All registered services in registration order.</summary>
        public IReadOnlyList<IOMKService> Ordered => _ordered;

        /// <summary>
        /// Registers a service instance under type <typeparamref name="T"/>.
        /// Throws if a different service was already registered under T.
        /// </summary>
        public void Register<T>(T service) where T : class, IOMKService
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            Type key = typeof(T);
            if (_byType.TryGetValue(key, out IOMKService existing) && !ReferenceEquals(existing, service))
                throw new InvalidOperationException("A different service is already registered for " + key.FullName);

            _byType[key] = service;
            if (!_ordered.Contains(service))
                _ordered.Add(service);
        }

        public bool TryGet<T>(out T service) where T : class, IOMKService
        {
            if (_byType.TryGetValue(typeof(T), out IOMKService found))
            {
                service = found as T;
                return service != null;
            }

            // Fall back to a scan so services registered under a concrete
            // type can still be resolved through an interface they implement.
            for (int i = 0; i < _ordered.Count; i++)
            {
                if (_ordered[i] is T candidate)
                {
                    service = candidate;
                    return true;
                }
            }

            service = null;
            return false;
        }

        public T Get<T>() where T : class, IOMKService
        {
            if (TryGet(out T service))
                return service;
            throw new InvalidOperationException("Service not registered: " + typeof(T).FullName);
        }
    }
}
