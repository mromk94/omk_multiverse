using System.Collections.Generic;
using OMK.Core;

namespace OMK.Orientation
{
    /// <summary>
    /// THE orientation authority. Consumers (spatial provider, HUD,
    /// projection) read <see cref="Orientation"/> — they never touch
    /// compass/gyro/accelerometer services or compute their own angles.
    /// Source selection, frame conversion, smoothing and confidence all
    /// live behind this interface.
    /// </summary>
    public interface IOrientationService : IOMKService, IOMKTickable
    {
        /// <summary>Latest fused orientation — always safe to read;
        /// Source == None until the first valid sample.</summary>
        OrientationReading Orientation { get; }

        /// <summary>True while any source is producing fresh values.</summary>
        bool IsAvailable { get; }

        /// <summary>Sensor type ids the platform actually reports
        /// (SensorManager ground truth on Android) — for diagnostics.</summary>
        IReadOnlyList<int> ReportedSensorTypes { get; }

        /// <summary>Human-readable "type:name" sensor inventory.</summary>
        string SensorReport { get; }
    }
}
