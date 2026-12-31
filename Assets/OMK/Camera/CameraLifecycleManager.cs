using OMK.Core;
using UnityEngine;

namespace OMK.Camera
{
    internal enum CameraFeedPhase
    {
        Idle = 0,
        Starting = 1,
        Running = 2,
        Failed = 3
    }

    internal enum CameraFeedFailure
    {
        None = 0,
        NoDevice = 1,
        Timeout = 2
    }

    /// <summary>
    /// Owns the WebCamTexture object. Selects the rear camera at a
    /// lightweight requested resolution, drives the asynchronous startup
    /// (Play returns immediately; real dimensions arrive a few frames
    /// later), enforces the startup timeout, suspends on app interruptions,
    /// and releases the texture on stop.
    /// </summary>
    internal sealed class CameraLifecycleManager
    {
        /// <summary>A texture whose native stop is running on a worker
        /// thread; the main thread destroys it once the stop lands.</summary>
        sealed class PendingStop
        {
            public WebCamTexture Tex;
            public volatile bool Stopped;
        }

        WebCamTexture _texture;
        OMKConfiguration _config;
        float _startElapsed;
        readonly System.Collections.Generic.List<PendingStop> _pending =
            new System.Collections.Generic.List<PendingStop>(4);

        public CameraFeedPhase Phase { get; private set; } = CameraFeedPhase.Idle;
        public CameraFeedFailure Failure { get; private set; } = CameraFeedFailure.None;
        public WebCamTexture Texture => _texture;
        public string DeviceName { get; private set; }

        /// <summary>Creates and starts a feed on the preferred rear device.</summary>
        public void Start(OMKConfiguration config)
        {
            Release();
            _config = config;

            string deviceName = PickDevice();
            if (deviceName == null)
            {
                Phase = CameraFeedPhase.Failed;
                Failure = CameraFeedFailure.NoDevice;
                OMKLog.Error("Camera", "No camera devices reported by WebCamTexture");
                return;
            }

            DeviceName = deviceName;
            _texture = new WebCamTexture(deviceName,
                config.cameraRequestedWidth, config.cameraRequestedHeight, config.cameraRequestedFps);
            _texture.Play();

            _startElapsed = 0f;
            Phase = CameraFeedPhase.Starting;
            Failure = CameraFeedFailure.None;
            OMKLog.Info("Camera", "Feed starting on '" + deviceName + "' (requested " +
                config.cameraRequestedWidth + "x" + config.cameraRequestedHeight + "@" + config.cameraRequestedFps + ")");
        }

        /// <summary>Polls async startup; transitions Starting → Running or Failed.</summary>
        public void Tick(float deltaTime)
        {
            // Retire textures whose worker-thread stop has landed.
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (!_pending[i].Stopped)
                    continue;
                Object.Destroy(_pending[i].Tex);
                _pending.RemoveAt(i);
            }

            if (Phase != CameraFeedPhase.Starting || _texture == null)
                return;

            _startElapsed += deltaTime;

            // isPlaying goes true first; width/height become real once the
            // driver delivers the negotiated format (starts as 16x16).
            if (_texture.isPlaying && _texture.width > 16)
            {
                Phase = CameraFeedPhase.Running;
                OMKLog.Info("Camera", "Feed running (" + _texture.width + "x" + _texture.height +
                    ", rotation " + _texture.videoRotationAngle + "°, mirrored " + _texture.videoVerticallyMirrored + ")");
                return;
            }

            if (_startElapsed >= _config.cameraStartupTimeoutSeconds)
            {
                Phase = CameraFeedPhase.Failed;
                Failure = CameraFeedFailure.Timeout;
                OMKLog.Error("Camera", "Feed startup timed out after " + _config.cameraStartupTimeoutSeconds + "s");
                Release();
            }
        }

        /// <summary>Stops the feed for an app interruption but keeps identity for resume.</summary>
        public void Suspend()
        {
            StopAsync();
        }

        /// <summary>Stops the feed and destroys the texture.</summary>
        public void Stop()
        {
            StopAsync();
        }

        /// <summary>
        /// Hands the texture to a pending-stop queue and returns instantly.
        /// WebCamTexture.Stop() joins the native capture thread — on slow or
        /// wedged camera HALs it stalls the caller indefinitely, which used
        /// to freeze the hunt-screen back navigation mid-OnHidden (camera
        /// dead, screen still shown, app trapped). The stop runs on a
        /// worker; the main thread destroys the texture in Tick once the
        /// worker reports back. The texture reference is dropped here so a
        /// following Start() can open a fresh feed immediately.
        /// </summary>
        void StopAsync()
        {
            Phase = CameraFeedPhase.Idle;
            WebCamTexture t = _texture;
            _texture = null;
            DeviceName = null;
            if (t == null)
                return;

            var p = new PendingStop { Tex = t };
            _pending.Add(p);
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { t.Stop(); }
                catch (System.Exception) { }
                p.Stopped = true;
            });
        }

        void Release()
        {
            StopAsync();
        }

        static string PickDevice()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            if (devices == null || devices.Length == 0)
                return null;

            // Prefer the rear camera; in the Editor (or devices that only
            // report one camera) fall back to the first device.
            for (int i = 0; i < devices.Length; i++)
            {
                if (!devices[i].isFrontFacing)
                    return devices[i].name;
            }
            return devices[0].name;
        }
    }
}
