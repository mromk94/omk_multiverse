using System;
using OMK.Core;
using OMK.Spatial;
using UnityEngine;

namespace OMK.GPS
{
    /// <summary>
    /// GPS lifecycle owner. Starts UnityEngine.LocationService with the
    /// accuracy/distance thresholds from OMKConfiguration, translates
    /// LocationServiceStatus into <see cref="GpsStatus"/>, detects startup
    /// timeouts and stale fixes, and stops hardware access on Shutdown.
    /// On Android this causes Unity to emit the ACCESS_FINE_LOCATION
    /// permission; the OS prompt is driven by the engine.
    /// </summary>
    public sealed class GpsService : IGpsService
    {
        OMKConfiguration _config;
        float _startupElapsed;
        float _secondsSinceFix;
        double _lastFixTimestamp;
        GeoCoordinate _current = new GeoCoordinate(0, 0);
        float _accuracy;
        GpsStatus _status = GpsStatus.Initializing;
        bool _simulating;
        bool _invalidFixWarned;
        float _simFixTimer;
        bool _simOverride;
        bool _awaitingPermission;
        GeoCoordinate _simPosition;
        float _simAccuracy;
        float _retryElapsed;

        public string ServiceName => "GPS";
        public int InitPriority => 40;

        public GpsStatus Status => _status;
        public GeoCoordinate Current => _current;
        public float AccuracyMeters => _accuracy;
        public float SecondsSinceLastFix => _secondsSinceFix;
        public event Action<GpsStatus> StatusChanged;

        /// <summary>True while emitting simulated fixes (Unity Editor only).</summary>
        public bool IsSimulating => _simulating;

        /// <summary>True while a developer-supplied simulated fix overrides the wander anchor.</summary>
        public bool SimulatedOverrideActive => _simulating && _simOverride;

        /// <summary>
        /// Publishes a fixed simulated position (editor tooling, e.g. the Hunt
        /// Simulator window). Only meaningful while <see cref="IsSimulating"/>;
        /// the fix takes effect immediately and is re-emitted on the normal
        /// simulated cadence until <see cref="ClearSimulatedFix"/>.
        /// </summary>
        public void SetSimulatedFix(GeoCoordinate position, float accuracyMeters)
        {
            _simOverride = true;
            _simPosition = position;
            _simAccuracy = Mathf.Max(0f, accuracyMeters);
            _current = position;
            _accuracy = _simAccuracy;
            _secondsSinceFix = 0f;
            _simFixTimer = 0f;
        }

        /// <summary>Returns editor simulation to the default home-sector wander.</summary>
        public void ClearSimulatedFix()
        {
            _simOverride = false;
        }

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            _startupElapsed = 0f;
            _secondsSinceFix = 0f;

            if (Application.isEditor)
            {
                _simulating = true;
                SetStatus(GpsStatus.Running);
                OMKLog.Info(ServiceName, "Editor mode — emitting simulated fixes (Lagos anchor, ~4–8m accuracy)");
                return;
            }

#if UNITY_ANDROID
            // ACCESS_FINE_LOCATION is a runtime permission — DevicePermissions
            // requests it at boot; hold until the grant lands (or settles denied).
            if (!DevicePermissions.LocationGranted)
            {
                _awaitingPermission = true;
                SetStatus(GpsStatus.Initializing);
                OMKLog.Info(ServiceName, "Waiting for location permission");
                return;
            }
#endif
            StartLocation();
        }

        void StartLocation()
        {
            if (!Input.location.isEnabledByUser)
            {
                SetStatus(GpsStatus.Disabled);
                OMKLog.Warning(ServiceName, "Location disabled by user — GPS features will not run");
                return;
            }

            Input.location.Start(_config.gpsDesiredAccuracyMeters, _config.gpsUpdateDistanceMeters);
            SetStatus(GpsStatus.Initializing);
            OMKLog.Info(ServiceName, "Location service starting (desired accuracy " +
                _config.gpsDesiredAccuracyMeters + "m, update distance " + _config.gpsUpdateDistanceMeters + "m)");
        }

        public void Tick(float deltaTime)
        {
            if (_awaitingPermission)
            {
                if (DevicePermissions.LocationGranted)
                {
                    _awaitingPermission = false;
                    StartLocation();
                }
                else if (DevicePermissions.LocationSettled)
                {
                    _awaitingPermission = false;
                    SetStatus(GpsStatus.Disabled);
                    OMKLog.Warning(ServiceName, "Location permission denied — GPS features will not run");
                }
                return;
            }

            if (_status == GpsStatus.Disabled || _status == GpsStatus.Failed)
            {
                // Don't stay dead: permission granted later in Settings, the
                // location toggle flipped on, or a transient engine failure
                // should all recover without an app restart.
                _retryElapsed += deltaTime;
                if (_retryElapsed >= 4f)
                {
                    _retryElapsed = 0f;
#if UNITY_ANDROID && !UNITY_EDITOR
                    if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                        UnityEngine.Android.Permission.FineLocation))
                        return; // denied — keeps polling in case the user grants in Settings
#endif
                    StartLocation();
                }
                return;
            }

            if (_simulating)
            {
                TickSimulation(deltaTime);
                return;
            }

            LocationServiceStatus engine = Input.location.status;

            switch (_status)
            {
                case GpsStatus.Initializing:
                    _startupElapsed += deltaTime;
                    if (engine == LocationServiceStatus.Running)
                    {
                        SetStatus(GpsStatus.Running);
                    }
                    else if (engine == LocationServiceStatus.Failed)
                    {
                        SetStatus(GpsStatus.Failed);
                        OMKLog.Error(ServiceName, "Location service failed to start");
                    }
                    else if (_startupElapsed >= _config.gpsStartupTimeoutSeconds)
                    {
                        SetStatus(GpsStatus.TimedOut);
                        OMKLog.Warning(ServiceName, "Location startup timed out after " +
                            _config.gpsStartupTimeoutSeconds + "s — will keep polling");
                    }
                    break;

                case GpsStatus.TimedOut:
                    // Keep polling: a fix may still arrive after the timeout.
                    if (engine == LocationServiceStatus.Running)
                        SetStatus(GpsStatus.Running);
                    else if (engine == LocationServiceStatus.Failed)
                        SetStatus(GpsStatus.Failed);
                    else if (engine == LocationServiceStatus.Stopped)
                    {
                        // Engine gave up — kick it periodically.
                        _retryElapsed += deltaTime;
                        if (_retryElapsed >= 20f)
                        {
                            _retryElapsed = 0f;
                            StartLocation();
                        }
                    }
                    break;

                case GpsStatus.Running:
                    if (engine == LocationServiceStatus.Failed)
                    {
                        SetStatus(GpsStatus.Failed);
                        break;
                    }
                    if (engine != LocationServiceStatus.Running)
                        break;

                    LocationInfo fix = Input.location.lastData;
                    if (fix.timestamp != _lastFixTimestamp)
                    {
                        var candidate = new GeoCoordinate(fix.latitude, fix.longitude, fix.altitude);
                        if (candidate.IsValid && !float.IsNaN(fix.horizontalAccuracy) && fix.horizontalAccuracy >= 0f)
                        {
                            _lastFixTimestamp = fix.timestamp;
                            _current = candidate;
                            _accuracy = fix.horizontalAccuracy;
                            _secondsSinceFix = 0f;
                            _invalidFixWarned = false;
                        }
                        else if (!_invalidFixWarned)
                        {
                            _invalidFixWarned = true;
                            OMKLog.Warning(ServiceName, "Rejecting invalid fix (" + fix.latitude + ", " +
                                fix.longitude + ", acc " + fix.horizontalAccuracy + "m) — holding last good position");
                        }
                    }
                    else
                    {
                        _secondsSinceFix += deltaTime;
                    }
                    break;
            }
        }

        public void Shutdown()
        {
            if (Input.location.status == LocationServiceStatus.Running ||
                Input.location.status == LocationServiceStatus.Initializing)
            {
                Input.location.Stop();
            }
            OMKLog.Debug(ServiceName, "Location service stopped");
        }

        void TickSimulation(float deltaTime)
        {
            _secondsSinceFix += deltaTime;
            _simFixTimer += deltaTime;
            if (_simFixTimer < 1f)
                return;
            _simFixTimer = 0f;
            _secondsSinceFix = 0f;

            if (_simOverride)
            {
                _current = _simPosition;
                _accuracy = _simAccuracy;
                return;
            }

            // Slow ~20m wander around the home anchor so consumers see a
            // moving fix at realistic accuracy values.
            var home = OMK.Spatial.SpatialAnchors.Home;
            double lat = home.Latitude + System.Math.Sin(Time.time * 0.10) * 0.0002;
            double lon = home.Longitude + System.Math.Cos(Time.time * 0.13) * 0.0002;
            _current = new GeoCoordinate(lat, lon, home.Altitude);
            _accuracy = 4f + Mathf.PingPong(Time.time * 0.5f, 4f);
        }

        void SetStatus(GpsStatus next)
        {
            if (_status == next)
                return;
            _status = next;
            OMKLog.Debug(ServiceName, "Status -> " + next);
            StatusChanged?.Invoke(next);
        }
    }
}
