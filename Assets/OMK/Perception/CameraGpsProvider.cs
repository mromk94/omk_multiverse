using System;
using OMK.Camera;
using OMK.Compass;
using OMK.Core;
using OMK.GPS;
using OMK.Gyroscope;
using OMK.Spatial;
using UnityEngine;

namespace OMK.Perception
{
    /// <summary>
    /// The Alpha 0.1 spatial provider: fuses GPS position, smoothed compass
    /// heading, gyroscope attitude and device-camera state into a unified
    /// <see cref="SpatialSnapshot"/>. No ARCore dependency — this is the
    /// fallback provider for devices without AR frameworks; a future AR
    /// provider can replace it behind the same interface.
    ///
    /// Snapshots refresh at OMKConfiguration.spatialSnapshotHz so raw
    /// sensors are never polled faster than needed. Every sensor is
    /// optional: missing services degrade fields instead of failing.
    /// </summary>
    public sealed class CameraGpsProvider : ISpatialProvider
    {
        const float VirtualAccuracyMeters = 12f;   // inside the claim gate
        const float StepLengthMeters = 0.72f;      // average walking pace
        const float StepRefractory = 0.30f;        // seconds between steps
        const float StepThreshold = 0.30f;         // dynamic accel m/s² per step

        IGpsService _gps;
        ICompassService _compass;
        IGyroscopeService _gyro;
        ICameraService _camera;
        OMKConfiguration _config;
        float _interval;
        float _accum;
        float _smoothedHeading;
        float _headingRateDeg;
        float _yawAccumDeg;
        bool _hasHeading;
        bool _liveFix;
        SpatialSnapshot _snapshot;

        // Indoor training mode: when the device has no real fix the
        // provider anchors a virtual position at the sector anchor and
        // dead-reckons it with pedometer-lite steps + compass heading, so
        // practice deploys stay playable (deploy → approach → claim).
        GeoCoordinate _virtualPos = SpatialAnchors.Home;
        // Real fixes feed a smoothed position — raw GPS teleports meters
        // between samples indoors, which jumped distances 4m→40m+ on screen.
        GeoCoordinate _smoothedPos;
        bool _hasSmoothPos;
        Vector3 _gravity = new Vector3(0f, -9.81f, 0f);
        bool _gravityPrimed;
        float _lastStepTime = -1f;
        float _pitch;

        public string ServiceName => "SpatialProvider";
        public int InitPriority => 80;

        public SpatialSnapshot Snapshot => _snapshot;
        public event Action<SpatialSnapshot> SnapshotUpdated;

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            _interval = 1f / Mathf.Max(1f, _config.spatialSnapshotHz);

            context.Services.TryGet(out _gps);
            context.Services.TryGet(out _compass);
            context.Services.TryGet(out _gyro);
            context.Services.TryGet(out _camera);

            if (_gps == null)
                OMKLog.Warning(ServiceName, "IGpsService missing — snapshots carry no position");
            if (_compass == null)
                OMKLog.Warning(ServiceName, "ICompassService missing — heading stays invalid");
            if (_gyro == null)
                OMKLog.Info(ServiceName, "IGyroscopeService missing — attitude stays identity");

            BuildSnapshot();
            OMKLog.Info(ServiceName, "Fused snapshots at " + _config.spatialSnapshotHz + " Hz");
        }

        public void Tick(float deltaTime)
        {
            UpdateMotion(deltaTime);

            _accum += deltaTime;
            if (_accum < _interval)
                return;
            float step = _accum;
            _accum = 0f;

            UpdateHeading(step);
            UpdatePitch(step);
            BuildSnapshot();
            SnapshotUpdated?.Invoke(_snapshot);
        }

        public void Shutdown() { }

        // Gyro-yaw sign auto-calibration: whichever axis convention a
        // device reports, the RELATIVE turn the gyro measures must agree
        // with the compass delta — if Σ(dCompass · dGyro) comes out
        // negative the gyro's yaw sign is mirrored and we flip it. Correct
        // relative motion is the invariant that makes markers convergent;
        // the compass anchor is left untouched so absolute azimuth stays
        // honest even when the gyro convention is the flipped one.
        float _lastRawHeading = -1f;
        float _calEvidence;   // Σ(dCompass · dGyroRaw) — same-sign products accumulate
        float _calMagnitude;  // Σ|dGyroRaw|
        float _gyroYawSign = 1f;
        bool _signDecided;

        void UpdateHeading(float dt)
        {
            if (_compass == null || !_compass.IsAvailable)
            {
                _hasHeading = false;
                _lastRawHeading = -1f;
                _yawAccumDeg = 0f;
                return;
            }

            float raw = _compass.TrueHeading;
            if (float.IsNaN(raw) || raw < 0f)
            {
                _hasHeading = false;
                _lastRawHeading = -1f;
                _yawAccumDeg = 0f;
                return;
            }

            // Device yaw this interval: gyro rotation about the gravity
            // axis, integrated per-tick in UpdateMotion — tilt-agnostic,
            // device-frame, no drift between fixes. Integrating every tick
            // (not sampling once per snapshot) is what keeps the heading
            // honest through fast spins: a single instantaneous rate
            // stretched over ~100ms misreads anything but constant motion.
            bool gyroUp = _gyro != null && _gyro.IsAvailable && _gravity.magnitude > 0.5f;
            float yawRawDeg = _yawAccumDeg;
            _yawAccumDeg = 0f;

            if (!_hasHeading)
            {
                _smoothedHeading = raw;
                _hasHeading = true;
                _lastRawHeading = raw;
                return;
            }

            if (!_signDecided && _lastRawHeading >= 0f)
            {
                float dC = Mathf.DeltaAngle(_lastRawHeading, raw);
                _calEvidence += dC * yawRawDeg;
                _calMagnitude += Mathf.Abs(yawRawDeg);
                if (_calMagnitude > 45f)
                {
                    _gyroYawSign = _calEvidence < -_calMagnitude * 0.15f ? -1f : 1f;
                    _signDecided = true;
                    if (_gyroYawSign < 0f)
                        OMKLog.Warning(ServiceName, "Gyro yaw sign mirrored — auto-correcting");
                }
            }
            _lastRawHeading = raw;

            // Complementary filter: the gyro carries the fast relative
            // motion (sign-calibrated); the compass anchors absolute north.
            float prev = _smoothedHeading;
            _smoothedHeading = Wrap360(_smoothedHeading + yawRawDeg * _gyroYawSign);
            float tau = Mathf.Max(0.05f, _config.headingSmoothingSeconds);
            if (!gyroUp)
            {
                // Compass-only device: adaptive smoothing — tight when
                // turning (kills the lag that made markers trail 40-60°
                // behind real rotation), full denoise when nearly still.
                float rate = Mathf.Abs(Mathf.DeltaAngle(_smoothedHeading, raw));
                tau = Mathf.Max(0.08f, tau / (1f + rate * 0.25f));
            }
            _smoothedHeading = Wrap360(
                Mathf.LerpAngle(_smoothedHeading, raw, 1f - Mathf.Exp(-dt / tau)));

            // Smoothed |turn rate| — the pedometer gate uses it to tell
            // "walking a corner" from "spinning in place".
            if (dt > 0f)
            {
                float turnRate = Mathf.Abs(Mathf.DeltaAngle(prev, _smoothedHeading)) / dt;
                _headingRateDeg = Mathf.Lerp(_headingRateDeg, turnRate,
                    1f - Mathf.Exp(-dt / 0.4f));
            }
        }

        static float Wrap360(float deg) => (deg % 360f + 360f) % 360f;

        /// <summary>
        /// Per-tick sensor bookkeeping: splits gravity from dynamic
        /// acceleration, integrates gyro yaw between snapshots, then runs
        /// the gated pedometer. Gyro integration must happen EVERY tick —
        /// the old code stretched one instantaneous rate sample across the
        /// whole ~100ms snapshot interval, so fast spins lost real rotation
        /// and the fused heading slewed away from the world mid-turn.
        /// </summary>
        void UpdateMotion(float dt)
        {
            Vector3 accel = Input.acceleration;
            if (!_gravityPrimed)
            {
                _gravity = accel;
                _gravityPrimed = true;
                return;
            }

            // Split gravity (slow) from motion (fast).
            _gravity = Vector3.Lerp(_gravity, accel, 1f - Mathf.Exp(-dt * 1.2f));

            float gmag = _gravity.magnitude;
            if (_gyro != null && _gyro.IsAvailable && gmag > 0.5f)
                _yawAccumDeg += Vector3.Dot(
                    _gyro.RotationRate, _gravity / gmag) * Mathf.Rad2Deg * dt;

            UpdateSmoothPosition(dt);
            UpdateDeadReckoning(accel);
        }

        /// <summary>
        /// Exponential smoothing over accepted GPS fixes. Raw indoor fixes
        /// jitter tens of meters between 1Hz samples — feeding them straight
        /// to distance/bearing makes every marker and readout teleport.
        /// A ~1.3s time constant keeps walking responsive (≈1.5m lag) while
        /// residual jitter blends out; jumps larger than 30m snap outright
        /// (real relocation or anchor re-fix — gliding would be worse).
        /// </summary>
        void UpdateSmoothPosition(float dt)
        {
            if (!_liveFix || _gps == null || !_gps.Current.IsValid)
                return;
            if (!_hasSmoothPos
                || GeoMath.DistanceMeters(_smoothedPos, _gps.Current) > 30.0)
            {
                _smoothedPos = _gps.Current;
                _hasSmoothPos = true;
                return;
            }
            double k = 1.0 - System.Math.Exp(-dt / 1.3);
            _smoothedPos = new GeoCoordinate(
                _smoothedPos.Latitude + (_gps.Current.Latitude - _smoothedPos.Latitude) * k,
                _smoothedPos.Longitude + (_gps.Current.Longitude - _smoothedPos.Longitude) * k,
                _smoothedPos.Altitude + (_gps.Current.Altitude - _smoothedPos.Altitude) * k);
        }

        /// <summary>
        /// Pedometer-lite: dynamic acceleration spikes above threshold count
        /// as steps; each step advances the virtual training position along
        /// the smoothed heading. Gated hard against non-walking motion —
        /// spinning the phone or shaking it used to log ~3 phantom steps a
        /// second and random-walk the position dozens of meters (targets
        /// "fled" from 4m to 65m while the user only rotated the device):
        ///   · real fix live → GPS owns the position; steps are discarded
        ///   · no heading    → no direction to walk (steps marched north)
        ///   · fast rotation → turning in place is not walking
        ///   · |accel| ≉ 1g  → spin/shake dynamics, not a gait
        /// </summary>
        void UpdateDeadReckoning(Vector3 accel)
        {
            if (_liveFix || !_hasHeading)
                return;

            float gmag = _gravity.magnitude;
            bool turning = Mathf.Abs(_headingRateDeg) > 90f;
            if (_gyro != null && _gyro.IsAvailable && gmag > 0.5f)
                turning |= Mathf.Abs(Vector3.Dot(
                    _gyro.RotationRate, _gravity / gmag)) > 1.6f;
            if (turning || Mathf.Abs(accel.magnitude - 9.81f) > 2.2f)
                return;

            float dyn = (accel - _gravity).magnitude;
            if (dyn > StepThreshold && Time.time - _lastStepTime > StepRefractory)
            {
                _lastStepTime = Time.time;
                _virtualPos = GeoMath.DestinationPoint(
                    _virtualPos, _smoothedHeading, StepLengthMeters);
            }
        }

        /// <summary>
        /// Camera elevation above the horizon (portrait phone ≈ rear-camera
        /// pitch), used by world-locked marker projection. Two sources:
        ///   gyro  — attitude * Vector3.back; responds instantly, but its
        ///           axis convention isn't guaranteed across devices.
        ///   accel — the low-passed gravity vector already kept for step
        ///           detection; g.z ≈ how much the phone is tilted. The
        ///           ground truth when the gyro reading disagrees.
        /// Gyro wins only when it roughly agrees with gravity (±45°).
        /// </summary>
        void UpdatePitch(float dt)
        {
            float raw = 0f;
            float mag = _gravity.magnitude;
            if (mag > 0.01f)
                raw = Mathf.Asin(Mathf.Clamp(_gravity.z / mag, -1f, 1f)) * Mathf.Rad2Deg;

            bool gyroUp = _gyro != null && _gyro.IsAvailable;
            if (gyroUp)
            {
                Vector3 fwd = _gyro.Attitude * Vector3.back;
                float gyroPitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (Mathf.Abs(gyroPitch - raw) <= 45f)
                    raw = gyroPitch;
            }

            _pitch = Mathf.Lerp(_pitch, raw, 1f - Mathf.Exp(-dt / 0.22f));
        }

        void BuildSnapshot()
        {
            bool fix = _gps != null
                && _gps.Status == GpsStatus.Running
                && _gps.Current.IsValid
                && _gps.SecondsSinceLastFix <= _config.gpsStaleFixSeconds;

            // Dead-reckoning continues from the last smoothed position —
            // without this a dropped fix teleports the player back to the
            // sector anchor.
            GeoCoordinate live = _hasSmoothPos ? _smoothedPos
                : (_gps != null ? _gps.Current : _virtualPos);
            if (fix)
                _virtualPos = live;
            _liveFix = fix;

            bool compassUp = _compass != null && _compass.IsAvailable;
            bool gyroUp = _gyro != null && _gyro.IsAvailable;

            _snapshot = new SpatialSnapshot(
                timestamp: Time.time,
                position: fix ? live : _virtualPos,
                hasPositionFix: true,
                horizontalAccuracyMeters: fix ? _gps.AccuracyMeters : VirtualAccuracyMeters,
                secondsSinceFix: fix ? _gps.SecondsSinceLastFix : 0f,
                headingTrueDegrees: _hasHeading && compassUp ? _smoothedHeading : 0f,
                headingValid: _hasHeading && compassUp,
                deviceAttitude: gyroUp ? _gyro.Attitude : Quaternion.identity,
                rotationRate: gyroUp ? _gyro.RotationRate : Vector3.zero,
                gyroscopeActive: gyroUp,
                cameraFeedActive: _camera != null && _camera.IsFeedRunning,
                isVirtualFix: !fix,
                cameraPitchDegrees: _pitch);
        }
    }
}
