using System;
using System.Collections.Generic;
using OMK.Compass;
using OMK.Core;
using UnityEngine;

namespace OMK.Orientation
{
    /// <summary>
    /// Authoritative device-orientation engine — THE single pipeline.
    /// Consumers (CameraGpsProvider → SpatialSnapshot, HUD, projection)
    /// read <see cref="Orientation"/>; nothing else derives orientation
    /// from raw sensors.
    ///
    /// Source priority (best FRESH source wins each tick):
    ///   1. TYPE_ROTATION_VECTOR      — accel+mag+gyro fused, north-true
    ///   2. TYPE_GEOMAGNETIC_ROTATION_VECTOR — accel+mag fused, north-true;
    ///      the fused source on gyro-less devices
    ///   3. TYPE_GAME_ROTATION_VECTOR — gyro-fused; yaw is relative, so it
    ///      is re-anchored to the compass whenever a north reference is
    ///      confident enough (pitch/roll stay absolute)
    ///   4. TYPE_ACCELEROMETER + TYPE_MAGNETIC_FIELD fusion (AOSP matrix)
    ///   5. Unity Input.compass azimuth + accelerometer gravity
    ///   6. Editor-simulated stream
    ///
    /// No fake gyroscope: missing sensors degrade to the next source;
    /// nothing is fabricated. Angular rate is never integrated without a
    /// gyro — every fallback rebuilds absolute attitude per sample, so
    /// nothing can drift.
    ///
    /// All axis conversion lives in <see cref="OrientationFusion"/>. This
    /// file owns source arbitration, quaternion smoothing and confidence.
    /// </summary>
    public sealed class DeviceOrientationProvider : IOrientationService
    {
        const float StaleSeconds = 0.7f;    // sensor sample freshness window
        const float DeadSeconds = 2.5f;     // after this the reading is "lost"
        const float SmoothTau = 0.22f;      // quaternion smoothing timebase (s)
        const float YawWindowSec = 0.45f;   // yaw-rate measurement window (s)
        const float AnchorMinConf = 0.35f;  // compass conf needed to re-anchor game-RV
        const float CompassFrozenSec = 3f;  // unchanged heading → frozen-sensor suspicion

        readonly AndroidSensorBridge _bridge = new AndroidSensorBridge();
        readonly float[] _r = new float[9];

        ICompassService _compass;
        float _smoothTau = SmoothTau;
        Quaternion _sm = Quaternion.identity;   // smoothed unity-space attitude
        bool _hasSmoothed;
        float _yawRate;
        float _yawMark;
        float _yawMarkT = -10f;
        float _gameAnchor;                      // north offset for game-RV yaw
        bool _hasGameAnchor;
        long _lastValidTicks;
        float _lastCompassAz = -1f;
        float _compassStillFor;
        float[] _simOverride;
        OrientationSource _lastSrc;
        float _lastConf;

        public string ServiceName => "DeviceOrientation";
        public int InitPriority => 70;   // after sensors (45/46), before SpatialProvider (80)

        public OrientationReading Orientation { get; private set; } = OrientationReading.None;
        public bool IsAvailable { get; private set; }
        public IReadOnlyList<int> ReportedSensorTypes => _bridge.ReportedSensorTypes;
        public string SensorReport => _bridge.ReportedSensorNames;

        public void Initialize(OMKServiceContext context)
        {
            context.Services.TryGet(out _compass);
            // Reuse the existing tuning knob: the old compass smoother's
            // timebase becomes the quaternion smoothing timebase.
            if (context.Config != null && context.Config.headingSmoothingSeconds > 0f)
                _smoothTau = context.Config.headingSmoothingSeconds;
            // Bridge start is best-effort and non-blocking: on Android the
            // JNI/binder work runs on a background thread so a wedged
            // sensor HAL can never freeze boot; failures degrade to the
            // Unity-compass source rather than aborting startup.
            try { _bridge.Start(); }
            catch (Exception e) { OMKLog.Warning(ServiceName, "Bridge start failed: " + e.Message); }
            OMKLog.Info(ServiceName, "Orientation engine up — sensor bridge starting; compass fallback ready");
        }

        public void Shutdown() => _bridge.Stop();

        /// <summary>Test hook — injects a rotation-vector payload
        /// (x,y,z,w) as if the sensor had just fired. Disables the
        /// auto-rotating editor stream so injected poses dominate.</summary>
        public void InjectSimReading(float[] rv4)
        {
            _bridge.SimStreamEnabled = false;
            _simOverride = rv4;
        }

        public void Tick(float dt)
        {
            _bridge.TickSimulation();

            float conf = 0f, magErr = -1f;
            OrientationSource src = OrientationSource.None;

            if (TryRotationVector(ref conf, ref magErr))
                src = _bridge.IsSimulating ? OrientationSource.Simulated : OrientationSource.RotationVector;
            else if (TryGeoRotationVector(ref conf, ref magErr)) src = OrientationSource.GeoRotationVector;
            else if (TryGameRotationVector(ref conf, ref magErr)) src = OrientationSource.GameRotationVector;
            else if (TryAccelMagFusion(ref conf, ref magErr)) src = OrientationSource.AccelMagFusion;
            else if (TryUnityCompass(ref conf, ref magErr)) src = OrientationSource.UnityCompass;

            if (_simOverride != null)
            {
                OrientationFusion.RotationVectorToMatrix(_simOverride, _r);
                _simOverride = null;
                OrientationFusion.DisplayRemapAxes(_bridge.DisplayRotation, out int xa, out int ya);
                OrientationFusion.RemapAxes(_r, xa, ya, _r);
                src = OrientationSource.RotationVector;
                conf = 1f;
                magErr = 2f;
            }

            bool fresh = src != OrientationSource.None;
            if (fresh)
            {
                _lastValidTicks = System.DateTime.UtcNow.Ticks;
                _lastSrc = src;
                _lastConf = conf;
                IsAvailable = true;
            }
            else
            {
                double deadFor = (System.DateTime.UtcNow.Ticks - _lastValidTicks)
                    / (double)System.TimeSpan.TicksPerSecond;
                IsAvailable = _hasSmoothed && deadFor < DeadSeconds;
                if (!_hasSmoothed || deadFor >= DeadSeconds)
                {
                    Orientation = OrientationReading.None;
                    return;
                }
                // Stale but not dead: hold the last smoothed attitude and
                // last source, decaying confidence toward the dead window.
                src = _lastSrc;
                conf = _lastConf * Mathf.Clamp01(1f - (float)(deadFor / DeadSeconds));
            }

            // ---- quaternion smoothing — no Euler lerp, no wrap jumps ----
            Quaternion qT = OrientationFusion.Attitude(_r);
            if (!_hasSmoothed)
            {
                _sm = qT;
                _hasSmoothed = true;
                _yawMark = ExtractCamAz(_sm);
                _yawMarkT = Time.time;
            }
            else if (fresh)
            {
                // Dynamic tau: track fast while turning, denoise when still.
                float ang = Quaternion.Angle(_sm, qT);
                float tau = _smoothTau / (1f + ang * 0.12f);
                float k = dt > 0f ? 1f - Mathf.Exp(-dt / tau) : 1f;
                _sm = Quaternion.SlerpUnclamped(_sm, qT, k);
            }

            // ---- extract every angle from the smoothed quaternion ----
            Vector3 fwd = _sm * Vector3.forward;   // camera axis (dev −z)
            Vector3 top = _sm * Vector3.up;        // device top edge (+y)
            Vector3 right = _sm * Vector3.right;   // device right edge (+x)

            float camAz = WrapYaw(Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
            float camPitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            float camRoll = RollAbout(fwd, _sm * Vector3.up);
            float devYaw = WrapYaw(Mathf.Atan2(top.x, top.z) * Mathf.Rad2Deg);
            float devPitch = Mathf.Asin(Mathf.Clamp(top.y, -1f, 1f)) * Mathf.Rad2Deg;
            float devRoll = Mathf.Asin(Mathf.Clamp(right.y, -1f, 1f)) * Mathf.Rad2Deg;

            // Windowed yaw rate — magnetometer yaw noise is zero-mean, so
            // over ~0.45s it cancels while a sustained turn persists. A
            // per-tick derivative read jitter as hundreds of deg/s and
            // permanently tripped the pedometer's turn gate.
            float span = Time.time - _yawMarkT;
            if (span >= YawWindowSec)
            {
                float rate = Mathf.DeltaAngle(_yawMark, camAz) / span;
                _yawRate = Mathf.Lerp(_yawRate, rate, 0.6f);
                _yawMark = camAz;
                _yawMarkT = Time.time;
            }

            Orientation = new OrientationReading(
                attitude: _sm,
                cameraAzimuthDeg: camAz,
                cameraPitchDeg: camPitch,
                cameraRollDeg: camRoll,
                deviceYawDeg: devYaw,
                devicePitchDeg: devPitch,
                deviceRollDeg: devRoll,
                headingConfidence01: Mathf.Clamp01(conf),
                orientationConfidence01: Mathf.Clamp01(conf + 0.05f),
                source: src,
                timestamp: Time.time,
                magAccuracyDeg: magErr,
                displayRotation: _bridge.DisplayRotation,
                yawRateDegPerSec: _yawRate,
                orientationValid: fresh);
        }

        // ----------------- source arbiters -----------------
        // Each fills _r (device→world, display-remapped) and returns true
        // when the source is present AND fresh.

        bool TryRotationVector(ref float conf, ref float magErr)
        {
            var rd = _bridge.Rv;
            if (!rd.Present || rd.Values == null || rd.Values.Length < 3 || IsStale(rd.UtcTicks))
                return false;
            OrientationFusion.RotationVectorToMatrix(rd.Values, _r);
            OrientationFusion.DisplayRemapAxes(_bridge.DisplayRotation, out int xa, out int ya);
            OrientationFusion.RemapAxes(_r, xa, ya, _r);
            conf = AccuracyScale(rd.Accuracy, 0.9f);
            if (rd.Values.Length >= 5)           // values[4] = heading error, rad
            {
                magErr = rd.Values[4] * Mathf.Rad2Deg;
                conf *= 1f / (1f + magErr / 25f);
            }
            return true;
        }

        /// <summary>TYPE_GEOMAGNETIC_ROTATION_VECTOR — same payload shape
        /// as RV (xyzw + optional heading error) but fused from accel+mag
        /// alone. North-true like RV, available where gyro sources are not.</summary>
        bool TryGeoRotationVector(ref float conf, ref float magErr)
        {
            var rd = _bridge.GeoRv;
            if (!rd.Present || rd.Values == null || rd.Values.Length < 3 || IsStale(rd.UtcTicks))
                return false;
            OrientationFusion.RotationVectorToMatrix(rd.Values, _r);
            OrientationFusion.DisplayRemapAxes(_bridge.DisplayRotation, out int xa, out int ya);
            OrientationFusion.RemapAxes(_r, xa, ya, _r);
            conf = AccuracyScale(rd.Accuracy, 0.8f);
            if (rd.Values.Length >= 5)
            {
                magErr = rd.Values[4] * Mathf.Rad2Deg;
                conf *= 1f / (1f + magErr / 25f);
            }
            return true;
        }

        bool TryGameRotationVector(ref float conf, ref float magErr)
        {
            var rd = _bridge.GameRv;
            if (!rd.Present || rd.Values == null || rd.Values.Length < 3 || IsStale(rd.UtcTicks))
                return false;
            OrientationFusion.RotationVectorToMatrix(rd.Values, _r);
            OrientationFusion.DisplayRemapAxes(_bridge.DisplayRotation, out int xa, out int ya);
            OrientationFusion.RemapAxes(_r, xa, ya, _r);

            float gameYaw = WrapYaw(Mathf.Atan2(-_r[2], -_r[5]) * Mathf.Rad2Deg);
            if (TryCompassAzimuth(out float compassAz, out float cConf) && cConf > AnchorMinConf)
            {
                // Borrow absolute north from the compass; game-RV keeps
                // its (better) relative rotation and pitch/roll.
                _gameAnchor = OrientationFusion.Wrap360(compassAz - gameYaw);
                _hasGameAnchor = true;
            }
            conf = _hasGameAnchor ? Mathf.Min(0.8f, cConf + 0.25f) : 0.25f;
            if (_hasGameAnchor)
                PreRotateWorldZ(_r, _gameAnchor);
            return true;
        }

        bool TryAccelMagFusion(ref float conf, ref float magErr)
        {
            var a = _bridge.Accel; var m = _bridge.Mag;
            if (!a.Present || !m.Present || a.Values == null || m.Values == null
                || a.Values.Length < 3 || m.Values.Length < 3
                || IsStale(a.UtcTicks) || IsStale(m.UtcTicks))
                return false;
            Vector3 accel = new Vector3(a.Values[0], a.Values[1], a.Values[2]);
            Vector3 mag = new Vector3(m.Values[0], m.Values[1], m.Values[2]);
            if (!OrientationFusion.FusionRotationMatrix(accel, mag, _r))
                return false;
            OrientationFusion.DisplayRemapAxes(_bridge.DisplayRotation, out int xa, out int ya);
            OrientationFusion.RemapAxes(_r, xa, ya, _r);
            conf = AccuracyScale(m.Accuracy, 0.7f);
            magErr = StatusToDeg(m.Accuracy);
            return true;
        }

        bool TryUnityCompass(ref float conf, ref float magErr)
        {
            if (!TryCompassAzimuth(out float azimuth, out conf))
                return false;
            magErr = _compass != null ? _compass.AccuracyDegrees : -1f;

            // Tilt from the accelerometer: proper accel → negate for DOWN.
            var a = _bridge.Accel;
            Vector3 down = a.Present && a.Values != null && a.Values.Length >= 3 && !IsStale(a.UtcTicks)
                ? new Vector3(-a.Values[0], -a.Values[1], -a.Values[2])
                : -Input.acceleration;   // Unity accel shares Android's proper-accel convention
            OrientationFusion.AttitudeFromAzimuthGravity(azimuth, down, _r);
            return true;
        }

        bool TryCompassAzimuth(out float azimuth, out float conf)
        {
            azimuth = 0f; conf = 0f;
            if (_compass == null || !_compass.IsAvailable) return false;

            float raw = _compass.TrueHeading;
            if (float.IsNaN(raw) || raw < 0f) return false;
            azimuth = OrientationFusion.Wrap360(raw);

            float acc = _compass.AccuracyDegrees;
            conf = acc < 0f ? 0.35f : Mathf.Clamp01(1f - acc / 60f);

            // Frozen-sensor guard: a compass that never moves loses trust —
            // a steady hand still jitters ±1°, a dead sensor doesn't.
            if (azimuth == _lastCompassAz) _compassStillFor += Time.deltaTime;
            else { _compassStillFor = 0f; _lastCompassAz = azimuth; }
            if (_compassStillFor > CompassFrozenSec) conf *= 0.3f;
            return true;
        }

        // ----------------- helpers -----------------

        static float WrapYaw(float deg) => OrientationFusion.Wrap360(deg);

        static float ExtractCamAz(Quaternion q)
        {
            Vector3 f = q * Vector3.forward;
            return WrapYaw(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
        }

        /// <summary>Signed roll of <paramref name="up"/> about
        /// <paramref name="fwd"/> — the horizon tilt of the camera
        /// reference frame. Degenerate when looking straight up/down.</summary>
        static float RollAbout(Vector3 fwd, Vector3 up)
        {
            Vector3 uRef = Vector3.up - Vector3.Dot(Vector3.up, fwd) * fwd;
            if (uRef.sqrMagnitude < 1e-4f) return 0f;
            uRef.Normalize();
            float s = Vector3.Dot(Vector3.Cross(uRef, up), fwd);
            float c = Vector3.Dot(uRef, up);
            return Mathf.Atan2(s, c) * Mathf.Rad2Deg;
        }

        bool IsStale(long utcTicks)
            => utcTicks == 0 || (System.DateTime.UtcNow.Ticks - utcTicks)
                / (double)System.TimeSpan.TicksPerSecond > StaleSeconds;

        static float AccuracyScale(int status, float fallback)
        {
            switch (status)
            {
                case AndroidSensorBridge.ACC_HIGH: return 1f;
                case AndroidSensorBridge.ACC_MEDIUM: return 0.8f;
                case AndroidSensorBridge.ACC_LOW: return 0.45f;
                case AndroidSensorBridge.ACC_UNRELIABLE: return 0.1f;
                default: return fallback;
            }
        }

        static float StatusToDeg(int status)
        {
            switch (status)
            {
                case AndroidSensorBridge.ACC_HIGH: return 5f;
                case AndroidSensorBridge.ACC_MEDIUM: return 15f;
                case AndroidSensorBridge.ACC_LOW: return 45f;
                case AndroidSensorBridge.ACC_UNRELIABLE: return 90f;
                default: return -1f;
            }
        }

        /// <summary>Pre-multiplies a device→world matrix by a rotation
        /// about world-up — re-anchors relative yaw to true north.</summary>
        static void PreRotateWorldZ(float[] r, float deg)
        {
            if (deg == 0f) return;
            float rad = deg * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            for (int j = 0; j < 9; j += 3)
            {
                float x = r[j], y = r[j + 1];
                r[j] = x * c - y * s;
                r[j + 1] = x * s + y * c;
            }
        }
    }
}
