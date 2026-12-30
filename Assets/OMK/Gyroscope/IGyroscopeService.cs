using OMK.Core;
using UnityEngine;

namespace OMK.Gyroscope
{
    /// <summary>
    /// Device gyroscope service. Attitude is the device orientation in
    /// Unity's gyro convention (Input.gyro.attitude); RotationRate is in
    /// rad/s. When the hardware is absent the service reports
    /// <see cref="IsAvailable"/> == false and neutral values — callers must
    /// not treat that as an error.
    /// </summary>
    public interface IGyroscopeService : IOMKService
    {
        /// <summary>True when the hardware exists and the sensor is enabled.</summary>
        bool IsAvailable { get; }

        /// <summary>Device attitude quaternion, or identity when unavailable.</summary>
        Quaternion Attitude { get; }

        /// <summary>Rotation rate in rad/s, or zero when unavailable.</summary>
        Vector3 RotationRate { get; }
    }
}
