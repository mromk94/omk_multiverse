namespace OMK.Core
{
    /// <summary>
    /// Passed to every service during <see cref="IOMKService.Initialize"/>.
    /// Exposes the shared service registry and the centralized configuration.
    /// </summary>
    public sealed class OMKServiceContext
    {
        public OMKServiceContext(OMKServiceRegistry services, OMKConfiguration config)
        {
            Services = services;
            Config = config;
        }

        public OMKServiceRegistry Services { get; }
        public OMKConfiguration Config { get; }
    }
}
