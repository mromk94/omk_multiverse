using OMK.Spatial;

namespace OMK.Hunt
{
    /// <summary>
    /// The player-side input the hunt engine consumes each update. Decoupled
    /// from any sensor API — the service layer maps a
    /// <see cref="SpatialSnapshot"/> onto this struct, and tests construct it
    /// directly.
    /// </summary>
    public readonly struct HuntPlayerState
    {
        public HuntPlayerState(
            GeoCoordinate position,
            bool hasFix,
            float accuracyMeters,
            float headingDegrees,
            bool headingValid)
        {
            Position = position;
            HasFix = hasFix;
            AccuracyMeters = accuracyMeters;
            HeadingDegrees = headingDegrees;
            HeadingValid = headingValid;
        }

        /// <summary>Latest player position. Only meaningful when HasFix.</summary>
        public GeoCoordinate Position { get; }

        /// <summary>True when a usable position fix exists.</summary>
        public bool HasFix { get; }

        /// <summary>Reported horizontal accuracy of the fix in meters.</summary>
        public float AccuracyMeters { get; }

        /// <summary>Device heading in degrees clockwise from true north. Only meaningful when HeadingValid.</summary>
        public float HeadingDegrees { get; }

        public bool HeadingValid { get; }
    }
}
