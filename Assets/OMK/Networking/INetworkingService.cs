using System;
using OMK.Core;

namespace OMK.Networking
{
    public enum Connectivity
    {
        Unknown = 0,
        Offline = 1,
        Reachable = 2
    }

    /// <summary>
    /// Connectivity and HTTP access. Reachability is polled per tick and
    /// surfaced via <see cref="ConnectivityChanged"/>. Requests are issued
    /// through UnityWebRequest and completed via callback; no coroutines.
    /// </summary>
    public interface INetworkingService : IOMKService, IOMKTickable
    {
        Connectivity Connectivity { get; }
        bool IsReachable { get; }

        event Action<Connectivity> ConnectivityChanged;

        /// <summary>
        /// Issues an HTTP GET. <paramref name="onComplete"/> is invoked on the
        /// main thread during a later tick — never on the calling frame.
        /// </summary>
        void Get(string url, Action<NetworkResponse> onComplete, float timeoutSeconds = 10f);
    }
}
