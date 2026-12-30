using UnityEngine;

namespace OMK.Spatial
{
    /// <summary>
    /// Observed sensor/feature availability for this device. All values are
    /// best-effort detections, never fabrications: fields that cannot be
    /// queried statically (e.g. compass presence on Android) are only
    /// asserted after the owning service has enabled the sensor.
    /// </summary>
    public readonly struct SensorCapabilities
    {
        public SensorCapabilities(
            bool gyroscopePresent,
            bool compassEnabled,
            bool locationEnabledByUser,
            int cameraDeviceCount,
            bool hasRearCamera)
        {
            GyroscopePresent = gyroscopePresent;
            CompassEnabled = compassEnabled;
            LocationEnabledByUser = locationEnabledByUser;
            CameraDeviceCount = cameraDeviceCount;
            HasRearCamera = hasRearCamera;
        }

        /// <summary>Hardware reports a gyroscope (SystemInfo.supportsGyroscope).</summary>
        public bool GyroscopePresent { get; }

        /// <summary>Compass sensor was successfully enabled by CompassService.</summary>
        public bool CompassEnabled { get; }

        /// <summary>User has location services enabled on the device.</summary>
        public bool LocationEnabledByUser { get; }

        /// <summary>Number of camera devices reported by WebCamTexture.</summary>
        public int CameraDeviceCount { get; }

        /// <summary>At least one device reports isFrontFacing == false.</summary>
        public bool HasRearCamera { get; }
    }

    /// <summary>
    /// Stateless detector: samples engine-level capability flags into a
    /// <see cref="SensorCapabilities"/>. Cheap enough to re-run for the
    /// diagnostics screen; run after sensor services have initialized for
    /// accurate compass results.
    /// </summary>
    public static class SensorCapabilityDetector
    {
        public static SensorCapabilities Detect()
        {
            int cameraCount = 0;
            bool rear = false;

            WebCamDevice[] devices = WebCamTexture.devices;
            if (devices != null)
            {
                cameraCount = devices.Length;
                for (int i = 0; i < devices.Length; i++)
                {
                    if (!devices[i].isFrontFacing)
                        rear = true;
                }
            }

            return new SensorCapabilities(
                gyroscopePresent: SystemInfo.supportsGyroscope,
                compassEnabled: Input.compass.enabled,
                locationEnabledByUser: Input.location.isEnabledByUser,
                cameraDeviceCount: cameraCount,
                hasRearCamera: rear);
        }
    }
}
