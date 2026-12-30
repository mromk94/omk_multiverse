using System;
using OMK.Core;
using UnityEngine;

namespace OMK.Camera
{
    /// <summary>Lifecycle state of the device camera (WebCamTexture) feed.</summary>
    public enum DeviceCameraState
    {
        /// <summary>Feed not requested or fully stopped.</summary>
        Off = 0,
        /// <summary>Runtime permission request in flight.</summary>
        RequestingPermission = 1,
        /// <summary>User denied camera permission.</summary>
        PermissionDenied = 2,
        /// <summary>No camera device present.</summary>
        NoDevice = 3,
        /// <summary>WebCamTexture.Play issued, waiting for first frames.</summary>
        Starting = 4,
        /// <summary>Feed live and being rendered.</summary>
        Running = 5,
        /// <summary>Paused by an application interruption; resumes on return.</summary>
        Interrupted = 6,
        /// <summary>Startup timeout or unexpected stop.</summary>
        Error = 7
    }

    /// <summary>
    /// Owns the single gameplay camera and the device camera (WebCamTexture)
    /// perception feed. Guarantees a configured main camera exists for the
    /// lifetime of the session and manages the full feed pipeline: runtime
    /// permission → rear-device selection → async startup → orientation and
    /// mirroring correction → interruption handling → resource release.
    /// Gameplay code never touches Camera.main or WebCamTexture directly.
    /// </summary>
    public interface ICameraService : IOMKService, IOMKTickable
    {
        // --- Unity scene camera ---
        UnityEngine.Camera Main { get; }
        Vector3 Position { get; }
        void SetPosition(Vector3 position);
        void LookAt(Vector3 worldTarget);

        // --- Device camera feed ---
        DeviceCameraState FeedState { get; }
        bool IsFeedRunning { get; }

        /// <summary>Live feed texture, or null unless Running. Do not hold past Stop.</summary>
        Texture FeedTexture { get; }

        /// <summary>0..1 — auto exposure boost currently applied to the feed (low-light rescue).</summary>
        float EnhancementBoost { get; }

        /// <summary>User dimmer on feed enhancement: 0 = raw feed, 1 = full auto-boost.</summary>
        float EnhancementIntensity { get; set; }

        /// <summary>Name of the WebCamDevice in use, or null.</summary>
        string ActiveDeviceName { get; }

        /// <summary>Raised whenever FeedState changes.</summary>
        event Action<DeviceCameraState> FeedStateChanged;

        /// <summary>Enter camera mode: request permission if needed, then start the feed.</summary>
        void StartCameraFeed();

        /// <summary>Exit camera mode: stop the feed and release all resources.</summary>
        void StopCameraFeed();

        /// <summary>Forwarded by the bootstrap; suspends the feed while paused.</summary>
        void OnApplicationPause(bool paused);
    }
}
