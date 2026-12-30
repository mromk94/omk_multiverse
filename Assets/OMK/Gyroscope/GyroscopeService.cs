using OMK.Core;
using UnityEngine;

namespace OMK.Gyroscope
{
    /// <summary>
    /// Owns the Input.gyro sensor lifecycle. Enables the gyro only when the
    /// hardware reports support, exposes attitude/rotation rate on demand,
    /// and disables the sensor on shutdown. In the Unity Editor the service
    /// produces a slow simulated rotation so spatial fusion can be tested
    /// without a device.
    /// </summary>
    public sealed class GyroscopeService : IGyroscopeService
    {
        bool _simulating;

        public string ServiceName => "Gyroscope";
        public int InitPriority => 46;

        public bool IsAvailable => _simulating || Input.gyro.enabled;
        public Quaternion Attitude =>
            _simulating ? SimulatedAttitude() : (Input.gyro.enabled ? Input.gyro.attitude : Quaternion.identity);
        public Vector3 RotationRate =>
            _simulating ? new Vector3(0f, 0.15f, 0f) : (Input.gyro.enabled ? Input.gyro.rotationRateUnbiased : Vector3.zero);

        public void Initialize(OMKServiceContext context)
        {
            if (Application.isEditor)
            {
                _simulating = true;
                OMKLog.Info(ServiceName, "Editor mode — emitting simulated gyroscope data");
                return;
            }

            if (!SystemInfo.supportsGyroscope)
            {
                OMKLog.Warning(ServiceName, "Gyroscope not present on this device — heading features degrade to compass only");
                return;
            }

            Input.gyro.updateInterval = 1f / 30f;
            Input.gyro.enabled = true;
            OMKLog.Info(ServiceName, Input.gyro.enabled ? "Gyroscope enabled" : "Gyroscope failed to enable");
        }

        public void Shutdown()
        {
            _simulating = false;
            if (Input.gyro.enabled)
                Input.gyro.enabled = false;
        }

        static Quaternion SimulatedAttitude()
        {
            return Quaternion.Euler(0f, (Time.time * 12f) % 360f, 0f);
        }
    }
}
