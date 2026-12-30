using System;
using OMK.Core;
using OMK.Spatial;

namespace OMK.GPS
{
    public enum GpsStatus
    {
        Disabled = 0,
        Initializing = 1,
        Running = 2,
        TimedOut = 3,
        Failed = 4
    }

    /// <summary>
    /// Device location service. Wraps UnityEngine.LocationService and exposes
    /// the current fix as a <see cref="GeoCoordinate"/>. The service is
    /// tick-driven: status transitions and new fixes are observed in Tick.
    /// </summary>
    public interface IGpsService : IOMKService, IOMKTickable
    {
        GpsStatus Status { get; }

        /// <summary>Most recent fix. Only meaningful when Status == Running.</summary>
        GeoCoordinate Current { get; }

        /// <summary>Horizontal accuracy of the last fix in meters.</summary>
        float AccuracyMeters { get; }

        /// <summary>Seconds since the last fix was received.</summary>
        float SecondsSinceLastFix { get; }

        /// <summary>Raised whenever Status changes.</summary>
        event Action<GpsStatus> StatusChanged;
    }
}
