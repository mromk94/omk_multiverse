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
        WebCamTexture _texture;
        OMKConfiguration _config;
        float _startElapsed;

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
            if (_texture != null && _texture.isPlaying)
                _texture.Stop();
            Phase = CameraFeedPhase.Idle;
        }

        /// <summary>Stops the feed and destroys the texture.</summary>
        public void Stop()
        {
            Release();
            Phase = CameraFeedPhase.Idle;
        }

        void Release()
        {
            if (_texture != null)
            {
                if (_texture.isPlaying)
                    _texture.Stop();
                Object.Destroy(_texture);
                _texture = null;
            }
            DeviceName = null;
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
