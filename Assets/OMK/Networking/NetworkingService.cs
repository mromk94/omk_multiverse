using System;
using System.Collections.Generic;
using OMK.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace OMK.Networking
{
    /// <summary>
    /// Tick-driven networking service. Reachability derives from
    /// Application.internetReachability; in-flight UnityWebRequests are
    /// polled each tick, completed via callback, then disposed. This avoids
    /// coroutine runners in the service layer entirely.
    /// </summary>
    public sealed class NetworkingService : INetworkingService
    {
        sealed class PendingRequest
        {
            public UnityWebRequest Request;
            public UnityWebRequestAsyncOperation Operation;
            public Action<NetworkResponse> OnComplete;
        }

        readonly List<PendingRequest> _pending = new List<PendingRequest>();
        Connectivity _connectivity = Connectivity.Unknown;

        public string ServiceName => "Networking";
        public int InitPriority => 30;

        public Connectivity Connectivity => _connectivity;
        public bool IsReachable => _connectivity == Connectivity.Reachable;
        public event Action<Connectivity> ConnectivityChanged;

        public void Initialize(OMKServiceContext context)
        {
            UpdateConnectivity();
        }

        public void Tick(float deltaTime)
        {
            UpdateConnectivity();

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                PendingRequest p = _pending[i];
                if (!p.Operation.isDone)
                    continue;

                _pending.RemoveAt(i);
                NetworkResponse response = BuildResponse(p.Request);
                p.Request.Dispose();
                try
                {
                    p.OnComplete?.Invoke(response);
                }
                catch (Exception e)
                {
                    OMKLog.Error(ServiceName, "Request callback threw", e);
                }
            }
        }

        public void Get(string url, Action<NetworkResponse> onComplete, float timeoutSeconds = 10f)
        {
            if (string.IsNullOrEmpty(url))
            {
                onComplete?.Invoke(new NetworkResponse(false, 0, null, "empty url"));
                return;
            }

            var request = UnityWebRequest.Get(url);
            request.timeout = Mathf.CeilToInt(timeoutSeconds);
            _pending.Add(new PendingRequest
            {
                Request = request,
                Operation = request.SendWebRequest(),
                OnComplete = onComplete
            });
        }

        public void Shutdown()
        {
            for (int i = 0; i < _pending.Count; i++)
                _pending[i].Request.Dispose();
            _pending.Clear();
        }

        void UpdateConnectivity()
        {
            NetworkReachability r = Application.internetReachability;
            Connectivity next = r == NetworkReachability.NotReachable
                ? Connectivity.Offline
                : Connectivity.Reachable;

            if (next == _connectivity)
                return;
            _connectivity = next;
            OMKLog.Debug(ServiceName, "Connectivity -> " + next);
            ConnectivityChanged?.Invoke(next);
        }

        static NetworkResponse BuildResponse(UnityWebRequest request)
        {
            bool ok = request.result == UnityWebRequest.Result.Success;
            string body = ok && request.downloadHandler != null ? request.downloadHandler.text : null;
            return new NetworkResponse(ok, request.responseCode, body, ok ? null : request.error);
        }
    }
}
