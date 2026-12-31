using UnityEngine;

namespace OMK.Orientation
{
    /// <summary>
    /// Which sensor source produced the current orientation. Priority
    /// order is the enum order: the provider walks it top-down and uses
    /// the first source that is present AND producing fresh values.
    /// </summary>
    public enum OrientationSource
    {
        /// <summary>Nothing produced usable orientation this frame.</summary>
        None = 0,
        /// <summary>Android TYPE_ROTATION_VECTOR — accel+mag+gyro fused, north-referenced.</summary>
        RotationVector = 1,
        /// <summary>Android TYPE_GAME_ROTATION_VECTOR — gyro-fused, no north;
        /// yaw is re-anchored to the compass so relative motion is good
        /// and absolute north is borrowed.</summary>
        GameRotationVector = 2,
        /// <summary>Accelerometer + magnetometer fusion (gravity/field cross products).</summary>
        AccelMagFusion = 3,
        /// <summary>Unity Input.compass azimuth + gravity attitude.</summary>
        UnityCompass = 4,
        /// <summary>Editor simulation stream.</summary>
        Simulated = 5,
        /// <summary>Android TYPE_GEOMAGNETIC_ROTATION_VECTOR — accel+mag
        /// fused, north-referenced; the proper fused source on gyro-less
        /// devices.</summary>
        GeoRotationVector = 6
    }

    /// <summary>
    /// One authoritative device-orientation reading. All angles in
    /// degrees; azimuths clockwise from true north 0–360, pitches
    /// positive when the referenced axis rises above the horizon.
    ///
    /// COORDINATE CONVENTION (the one place it lives):
    ///   Device frame — x = right edge, y = top edge, z = out of screen
    ///   toward the viewer. Identical to Android's natural device frame;
    ///   Unity's frame differs only in z sign (Unity +z = INTO screen).
    ///   World frame — x = east, y = north, z = up (ENU, right-handed).
    ///   Rear camera forward = device −z in natural orientation.
    ///
    ///   CameraAzimuthDeg is the bearing the REAR CAMERA points at —
    ///   the angle navigation should use for "what am I looking at".
    ///   DeviceYawDeg is the bearing of the device TOP EDGE — what
    ///   Input.compass reports; equal to camera azimuth only in the
    ///   upright portrait pose, degenerate when the phone is flat.
    /// </summary>
    public readonly struct OrientationReading
    {
        public OrientationReading(
            Quaternion attitude,
            float cameraAzimuthDeg,
            float cameraPitchDeg,
            float cameraRollDeg,
            float deviceYawDeg,
            float devicePitchDeg,
            float deviceRollDeg,
            float headingConfidence01,
            float orientationConfidence01,
            OrientationSource source,
            float timestamp,
            float magAccuracyDeg,
            int displayRotation = 0,
            float yawRateDegPerSec = 0f,
            bool orientationValid = false)
        {
            Attitude = attitude;
            CameraAzimuthDeg = cameraAzimuthDeg;
            CameraPitchDeg = cameraPitchDeg;
            CameraRollDeg = cameraRollDeg;
            DeviceYawDeg = deviceYawDeg;
            DevicePitchDeg = devicePitchDeg;
            DeviceRollDeg = deviceRollDeg;
            HeadingConfidence01 = headingConfidence01;
            OrientationConfidence01 = orientationConfidence01;
            Source = source;
            Timestamp = timestamp;
            MagneticAccuracyDeg = magAccuracyDeg;
            DisplayRotation = displayRotation;
            YawRateDegPerSec = yawRateDegPerSec;
            OrientationValid = orientationValid;
        }

        /// <summary>Device attitude as a Unity quaternion: device +z
        /// (into screen = camera forward) → Unity forward, device +y
        /// (top edge) → Unity up, in the ENU world frame.</summary>
        public Quaternion Attitude { get; }

        /// <summary>Bearing of the rear camera's forward axis, 0–360.</summary>
        public float CameraAzimuthDeg { get; }

        /// <summary>Elevation of the camera axis above the horizon (+up).</summary>
        public float CameraPitchDeg { get; }

        /// <summary>Rotation about the camera axis (horizon tilt).</summary>
        public float CameraRollDeg { get; }

        /// <summary>Bearing of the device top edge (compass convention).</summary>
        public float DeviceYawDeg { get; }

        /// <summary>Elevation of the device top edge (+90 = upright).</summary>
        public float DevicePitchDeg { get; }

        /// <summary>Rotation about the device forward axis.</summary>
        public float DeviceRollDeg { get; }

        /// <summary>0–1 trust in CameraAzimuthDeg — magnetic accuracy,
        /// source quality and staleness folded in.</summary>
        public float HeadingConfidence01 { get; }

        /// <summary>0–1 trust in the full attitude.</summary>
        public float OrientationConfidence01 { get; }

        /// <summary>Which source produced this reading.</summary>
        public OrientationSource Source { get; }

        /// <summary>Time.time of the sensor sample this reading is based on.</summary>
        public float Timestamp { get; }

        /// <summary>Estimated magnetic heading error, degrees (−1 unknown).</summary>
        public float MagneticAccuracyDeg { get; }

        /// <summary>Android Display rotation 0–3 the reading was produced
        /// under (already compensated in the angles).</summary>
        public int DisplayRotation { get; }

        /// <summary>Smoothed camera-azimuth rate, deg/s — lets downstream
        /// gates distinguish "turning" from "walking" without deriving
        /// their own rotation deltas.</summary>
        public float YawRateDegPerSec { get; }

        /// <summary>True while the attitude came from a fresh sensor
        /// sample this tick (not a held-over last-known value).</summary>
        public bool OrientationValid { get; }

        /// <summary>True while the reading carries a real absolute azimuth.</summary>
        public bool HeadingValid =>
            Source != OrientationSource.None && HeadingConfidence01 > 0.05f;

        public static readonly OrientationReading None =
            new OrientationReading(Quaternion.identity, 0f, 0f, 0f, 0f, 0f, 0f,
                0f, 0f, OrientationSource.None, -1f, -1f);
    }
}
