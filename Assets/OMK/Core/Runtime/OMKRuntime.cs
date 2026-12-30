using System;
using System.Collections.Generic;

namespace OMK.Core
{
    /// <summary>
    /// Engine-agnostic application core. Owns the service registry, runs the
    /// deterministic service lifecycle (initialize in InitPriority order,
    /// shutdown in reverse), and pumps per-frame ticks to services that
    /// implement <see cref="IOMKTickable"/>.
    ///
    /// The Unity-side host (a single bootstrap MonoBehaviour in OMK.App)
    /// constructs this, calls <see cref="Initialize"/> once, calls
    /// <see cref="Tick"/> every frame, and calls <see cref="Shutdown"/> on
    /// teardown. No service may construct or own another service's lifecycle.
    /// </summary>
    public sealed class OMKRuntime : IDisposable
    {
        const string Tag = "Runtime";

        readonly OMKConfiguration _config;
        readonly OMKServiceRegistry _registry = new OMKServiceRegistry();
        readonly List<IOMKService> _initOrder = new List<IOMKService>();
        readonly List<IOMKTickable> _tickables = new List<IOMKTickable>();

        bool _initialized;
        bool _disposed;

        public OMKRuntime(OMKConfiguration config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public OMKServiceRegistry Services => _registry;
        public OMKConfiguration Config => _config;
        public bool IsInitialized => _initialized;

        /// <summary>
        /// Registers a service under type T before Initialize is called.
        /// Must be called during composition (bootstrap) only.
        /// </summary>
        public void RegisterService<T>(T service) where T : class, IOMKService
        {
            if (_initialized)
                throw new InvalidOperationException("Services must be registered before Initialize().");
            _registry.Register(service);
        }

        /// <summary>
        /// Initializes all registered services in InitPriority order.
        /// A failure in any service aborts the boot and shuts down services
        /// that were already started.
        /// </summary>
        public void Initialize()
        {
            if (_initialized)
                return;

            OMKLog.MinLevel = _config.minLogLevel;
            OMKLog.Info(Tag, "OMK Multiverse " + _config.applicationVersion + " booting (" + _config.productName + ")");

            _initOrder.AddRange(_registry.Ordered);
            _initOrder.Sort((a, b) => a.InitPriority.CompareTo(b.InitPriority));

            var context = new OMKServiceContext(_registry, _config);
            var started = new List<IOMKService>();

            foreach (IOMKService service in _initOrder)
            {
                try
                {
                    service.Initialize(context);
                    started.Add(service);
                    if (service is IOMKTickable tickable)
                        _tickables.Add(tickable);
                    OMKLog.Debug(Tag, service.ServiceName + " initialized (priority " + service.InitPriority + ")");
                }
                catch (Exception e)
                {
                    OMKLog.Error(Tag, "Service '" + service.ServiceName + "' failed to initialize", e);
                    ShutdownStarted(started);
                    throw;
                }
            }

            _initialized = true;
            OMKLog.Info(Tag, "Boot complete: " + started.Count + " services running");
        }

        /// <summary>Pumps one frame of work into all tickable services.</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized || _disposed)
                return;

            for (int i = 0; i < _tickables.Count; i++)
            {
                try
                {
                    _tickables[i].Tick(deltaTime);
                }
                catch (Exception e)
                {
                    OMKLog.Error(Tag, "Tick failed in " + ((IOMKService)_tickables[i]).ServiceName, e);
                }
            }
        }

        /// <summary>Shuts down all started services in reverse order.</summary>
        public void Shutdown()
        {
            if (_disposed)
                return;
            _disposed = true;

            ShutdownStarted(_initOrder);
            _tickables.Clear();
            _initialized = false;
            OMKLog.Info(Tag, "Shutdown complete");
        }

        public void Dispose() => Shutdown();

        static void ShutdownStarted(List<IOMKService> services)
        {
            for (int i = services.Count - 1; i >= 0; i--)
            {
                try
                {
                    services[i].Shutdown();
                }
                catch (Exception e)
                {
                    OMKLog.Error(Tag, "Shutdown failed in " + services[i].ServiceName, e);
                }
            }
        }
    }
}
