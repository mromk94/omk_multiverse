using System;
using OMK.Core;

namespace OMK.Spatial
{
    /// <summary>
    /// Fuses raw sensor services (GPS, compass, gyroscope, camera feed) into
    /// a single <see cref="SpatialSnapshot"/> refreshed at a throttled rate.
    /// Gameplay and UI consume the provider exclusively; they never read
    /// sensor services directly for fused data. Implementations must degrade
    /// gracefully when individual sensors are absent.
    /// </summary>
    public interface ISpatialProvider : IOMKService, IOMKTickable
    {
        /// <summary>Most recent fused snapshot. Always safe to read.</summary>
        SpatialSnapshot Snapshot { get; }

        /// <summary>Raised each time a new snapshot is produced.</summary>
        event Action<SpatialSnapshot> SnapshotUpdated;
    }
}
