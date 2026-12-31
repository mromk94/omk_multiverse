using UnityEngine;

namespace OMK.Spatial
{
    /// <summary>
    /// Point-in-time fused view of everything the device knows about where
    /// it is and which way it faces. Produced by an <see cref="ISpatialProvider"/>
    /// at a throttled rate; consumers read the cached snapshot rather than
    /// polling raw sensors themselves.
    /// </summary>
    public readonly struct SpatialSnapshot
    {
        public SpatialSnapshot(
            float timestamp,
            GeoCoordinate position,
            bool hasPositionFix,
            float horizontalAccuracyMeters,
            float secondsSinceFix,
            float headingTrueDegrees,
            bool headingValid,
            Quaternion deviceAttitude,
            Vector3 rotationRate,
            bool gyroscopeActive,
            bool cameraFeedActive,
            bool isVirtualFix = false,
            float cameraPitchDegrees = 0f,
            float headingConfidence01 = -1f,
            int orientationSource = 0,
            float cameraRollDegrees = 0f,
            float deviceRollDegrees = 0f)
        {
            Timestamp = timestamp;
            Position = position;
            HasPositionFix = hasPositionFix;
            HorizontalAccuracyMeters = horizontalAccuracyMeters;
            SecondsSinceFix = secondsSinceFix;
            HeadingTrueDegrees = headingTrueDegrees;
            HeadingValid = headingValid;
            DeviceAttitude = deviceAttitude;
            RotationRate = rotationRate;
            GyroscopeActive = gyroscopeActive;
            CameraFeedActive = cameraFeedActive;
            IsVirtualFix = isVirtualFix;
            CameraPitchDegrees = cameraPitchDegrees;
            HeadingConfidence01 = headingConfidence01;
            OrientationSource = orientationSource;
            CameraRollDegrees = cameraRollDegrees;
            DeviceRollDegrees = deviceRollDegrees;
        }

        /// <summary>Time.time when the snapshot was taken.</summary>
        public float Timestamp { get; }

        /// <summary>Latest accepted GPS fix. Only meaningful when HasPositionFix.</summary>
        public GeoCoordinate Position { get; }
        public bool HasPositionFix { get; }
        public float HorizontalAccuracyMeters { get; }
        public float SecondsSinceFix { get; }

        /// <summary>Smoothed heading in degrees clockwise from true north, 0–360.</summary>
        public float HeadingTrueDegrees { get; }
        public bool HeadingValid { get; }

        /// <summary>Device attitude from the gyroscope (identity when unavailable).</summary>
        public Quaternion DeviceAttitude { get; }

        /// <summary>Gyroscope rotation rate in rad/s.</summary>
        public Vector3 RotationRate { get; }
        public bool GyroscopeActive { get; }

        /// <summary>True while the device camera feed is running.</summary>
        public bool CameraFeedActive { get; }

        /// <summary>
        /// True when <see cref="Position"/> is the dead-reckoned training
        /// position (no real GPS fix — indoor practice mode), not a hardware
        /// fix. Distances/bearings are still consistent within the mode.
        /// </summary>
        public bool IsVirtualFix { get; }

        /// <summary>
        /// Camera elevation above the horizon in degrees (+ looking up),
        /// fused by the orientation provider. Used by world-locked marker
        /// projection; 0 when level/unknown.
        /// </summary>
        public float CameraPitchDegrees { get; }

        /// <summary>0–1 trust in <see cref="HeadingTrueDegrees"/> from the
        /// orientation provider (−1 = orientation pipeline absent).</summary>
        public float HeadingConfidence01 { get; }

        /// <summary>Which orientation source produced this snapshot —
        /// OMK.Orientation.OrientationSource as int (0 = none).</summary>
        public int OrientationSource { get; }

        /// <summary>Horizon tilt about the camera axis, degrees.</summary>
        public float CameraRollDegrees { get; }

        /// <summary>Rotation about the device top-edge axis, degrees.</summary>
        public float DeviceRollDegrees { get; }
    }
}
