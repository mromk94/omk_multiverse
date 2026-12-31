using System;
using OMK.Camera;
using OMK.Core;
using OMK.GPS;
using OMK.Gyroscope;
using OMK.Orientation;
using OMK.Spatial;
using UnityEngine;

namespace OMK.Perception
{
    /// <summary>
    /// The Alpha 0.1 spatial provider: fuses GPS position, the authoritative
    /// device orientation (IOrientationService — camera azimuth, pitch,
    /// roll, confidence) and device-camera state into a unified
    /// <see cref="SpatialSnapshot"/>. No ARCore dependency — this is the
    /// fallback provider for devices without AR frameworks; a future AR
    /// provider can replace it behind the same interface.
    ///
    /// Orientation math does NOT live here: smoothing, source selection
    /// and axis conversion all belong to DeviceOrientationProvider. This
    /// provider only maps the orientation result onto the snapshot and
    /// owns the position pipeline (GPS smoothing + dead reckoning).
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
        const float TurnSettleSeconds = 0.45f;     // heading must hold still before steps credit
        const float TurnSpinDegPerSec = 50f;       // windowed yaw rate = turning
        const float TurnBudgetDeg = 15f;           // heading excursion budget (deg)
        const float TurnBudgetLeakDegPerSec = 10f; // excursion decay for a steady gait
        // Live-fix accuracy hysteresis (meters): a ±60m indoor "fix"
        // wanders the player position sample to sample — swimming every
        // bearing, sliding every marker, re-arming sector reprojection
        // on each flap. Only a decent fix owns the position; entering
        // needs ≤25m, dropping out >45m so borderline fixes don't flap.
        const float LiveFixEnterAccuracyMeters = 25f;
        const float LiveFixExitAccuracyMeters = 45f;

        IGpsService _gps;
        IGyroscopeService _gyro;
        ICameraService _camera;
        IOrientationService _orient;
        OMKConfiguration _config;
        float _interval;
        float _accum;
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
        float _lastTurnTime = -1f;
        float _prevAzimuth = float.NaN;
        float _turnAccum;

        public string ServiceName => "SpatialProvider";
        public int InitPriority => 80;

        public SpatialSnapshot Snapshot => _snapshot;
        public event Action<SpatialSnapshot> SnapshotUpdated;

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            _interval = 1f / Mathf.Max(1f, _config.spatialSnapshotHz);

            context.Services.TryGet(out _gps);
            context.Services.TryGet(out _gyro);
            context.Services.TryGet(out _camera);
            context.Services.TryGet(out _orient);

            if (_gps == null)
                OMKLog.Warning(ServiceName, "IGpsService missing — snapshots carry no position");
            if (_orient == null)
                OMKLog.Warning(ServiceName, "IOrientationService missing — heading/attitude stay invalid");
            if (_gyro == null)
                OMKLog.Info(ServiceName, "IGyroscopeService missing — rotation rate stays zero");

            BuildSnapshot();
            OMKLog.Info(ServiceName, "Fused snapshots at " + _config.spatialSnapshotHz + " Hz");
        }

        public void Tick(float deltaTime)
        {
            UpdateMotion(deltaTime);

            _accum += deltaTime;
            if (_accum < _interval)
                return;
            _accum = 0f;

            BuildSnapshot();
            SnapshotUpdated?.Invoke(_snapshot);
        }

        public void Shutdown() { }

        /// <summary>
        /// Per-tick bookkeeping: splits gravity from dynamic acceleration
        /// (pedometer input), smooths the GPS fix and runs the gated
        /// pedometer. Heading/pitch are no longer derived here — the
        /// orientation provider owns them.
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

            UpdateSmoothPosition(dt);
            UpdateDeadReckoning(accel, dt);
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
            // Smooth on every FRESH fix (not only while live) so the
            // estimate stays warm through bad-accuracy stretches — a
            // recovering fix continues from current truth, not a stale
            // point that then snaps.
            if (_gps == null || _gps.Status != GpsStatus.Running
                || !_gps.Current.IsValid
                || _gps.SecondsSinceLastFix > _config.gpsStaleFixSeconds)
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
        void UpdateDeadReckoning(Vector3 accel, float dt)
        {
            var o = _orient != null ? _orient.Orientation : OrientationReading.None;
            if (_liveFix || !o.HeadingValid)
            {
                _prevAzimuth = float.NaN;
                return;
            }

            // Turning in place is not walking: steps are credited along
            // CAMERA azimuth, so ungated pan-noise marches the position in
            // whatever direction the player turns — the target then
            // literally "moves when the camera moves". Three layers gate
            // it: the windowed yaw rate (fast pans + gyro spin), a leaky
            // heading-excursion bucket (slow pans the rate window misses),
            // and a settle window — the accel spike from stopping a pan
            // must not become a step either.
            float gmag = _gravity.magnitude;
            bool spinning = Mathf.Abs(o.YawRateDegPerSec) > TurnSpinDegPerSec;
            if (_gyro != null && _gyro.IsAvailable && gmag > 0.5f)
                spinning |= Mathf.Abs(Vector3.Dot(
                    _gyro.RotationRate, _gravity / gmag)) > 1.6f;

            if (float.IsNaN(_prevAzimuth))
                _prevAzimuth = o.CameraAzimuthDeg;
            float dAz = Mathf.Abs(Mathf.DeltaAngle(_prevAzimuth, o.CameraAzimuthDeg));
            _prevAzimuth = o.CameraAzimuthDeg;
            _turnAccum = Mathf.Max(0f, _turnAccum + dAz - TurnBudgetLeakDegPerSec * dt);
            if (_turnAccum > TurnBudgetDeg)
                spinning = true;

            if (spinning)
                _lastTurnTime = Time.time;
            if (spinning || Time.time - _lastTurnTime < TurnSettleSeconds
                || Mathf.Abs(accel.magnitude - 9.81f) > 2.2f)
                return;

            float dyn = (accel - _gravity).magnitude;
            if (dyn > StepThreshold && Time.time - _lastStepTime > StepRefractory)
            {
                _lastStepTime = Time.time;
                _virtualPos = GeoMath.DestinationPoint(
                    _virtualPos, o.CameraAzimuthDeg, StepLengthMeters);
            }
        }

        void BuildSnapshot()
        {
            bool fresh = _gps != null
                && _gps.Status == GpsStatus.Running
                && _gps.Current.IsValid
                && _gps.SecondsSinceLastFix <= _config.gpsStaleFixSeconds;
            float acc = _gps != null ? _gps.AccuracyMeters : float.MaxValue;
            bool fix = fresh
                && acc <= (_liveFix ? LiveFixExitAccuracyMeters : LiveFixEnterAccuracyMeters);

            // Dead-reckoning continues from the last smoothed position —
            // without this a dropped fix teleports the player back to the
            // sector anchor. A stale/smoothed-less fix still seeds live.
            GeoCoordinate live = _hasSmoothPos ? _smoothedPos
                : (fresh ? _gps.Current : _virtualPos);
            if (fix)
                _virtualPos = live;
            _liveFix = fix;

            var o = _orient != null ? _orient.Orientation : OrientationReading.None;
            bool gyroUp = _gyro != null && _gyro.IsAvailable;

            // HeadingTrueDegrees = the REAR CAMERA azimuth — what markers
            // and the pedometer actually need; equal to the old top-edge
            // compass heading at the upright portrait pose, correct at
            // every other pose where the old convention degenerated.
            // Attitude/pitch gate on Source, not OrientationValid: the
            // provider holds the last smoothed attitude through sensor
            // stalls (batching is endemic on low-end HALs) — gating on
            // "fresh this tick" snapped markers to a north-facing pose
            // every time the sensor stream hiccuped.
            bool orientKnown = o.Source != OrientationSource.None;
            _snapshot = new SpatialSnapshot(
                timestamp: Time.time,
                position: fix ? live : _virtualPos,
                hasPositionFix: true,
                horizontalAccuracyMeters: fix ? _gps.AccuracyMeters : VirtualAccuracyMeters,
                secondsSinceFix: fix ? _gps.SecondsSinceLastFix : 0f,
                headingTrueDegrees: o.HeadingValid ? o.CameraAzimuthDeg : 0f,
                headingValid: o.HeadingValid,
                deviceAttitude: orientKnown ? o.Attitude : Quaternion.identity,
                rotationRate: gyroUp ? _gyro.RotationRate : Vector3.zero,
                gyroscopeActive: gyroUp,
                cameraFeedActive: _camera != null && _camera.IsFeedRunning,
                isVirtualFix: !fix,
                cameraPitchDegrees: orientKnown ? o.CameraPitchDeg : 0f,
                headingConfidence01: _orient != null ? o.HeadingConfidence01 : -1f,
                orientationSource: (int)o.Source,
                cameraRollDegrees: o.CameraRollDeg,
                deviceRollDegrees: o.DeviceRollDeg);
        }
    }
}
