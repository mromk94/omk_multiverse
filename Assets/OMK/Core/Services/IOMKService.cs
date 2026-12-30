namespace OMK.Core
{
    /// <summary>
    /// Base contract for every OMK service. A service has a deterministic
    /// lifecycle: <see cref="Initialize"/> runs once at application boot in
    /// <see cref="InitPriority"/> order (lower first), <see cref="Shutdown"/>
    /// runs once at application exit in reverse order.
    /// Services that need per-frame work additionally implement
    /// <see cref="IOMKTickable"/>.
    /// </summary>
    public interface IOMKService
    {
        /// <summary>Stable name used in logs and diagnostics.</summary>
        string ServiceName { get; }

        /// <summary>Initialization order. Lower values initialize first.</summary>
        int InitPriority { get; }

        /// <summary>
        /// Called once during application bootstrap. Use
        /// <paramref name="context"/> to resolve other services and read
        /// centralized configuration.
        /// </summary>
        void Initialize(OMKServiceContext context);

        /// <summary>Called once during application shutdown, in reverse init order.</summary>
        void Shutdown();
    }

    /// <summary>
    /// Implement on a service that needs a per-frame update driven by the
    /// bootstrap MonoBehaviour's Update loop.
    /// </summary>
    public interface IOMKTickable
    {
        void Tick(float deltaTime);
    }
}
