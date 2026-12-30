namespace OMK.Hunt
{
    /// <summary>
    /// Per-update read model of a hunt object: what UI and gameplay logic
    /// need without touching engine internals. Distances and bearings are
    /// NaN until a position fix exists.
    /// </summary>
    public readonly struct HuntObjectView
    {
        public HuntObjectView(
            HuntObject obj,
            DiscoveryState state,
            double distanceMeters,
            double bearingDegrees,
            float relativeHeadingDegrees,
            bool headingKnown,
            float claimProgress01)
        {
            Object = obj;
            State = state;
            DistanceMeters = distanceMeters;
            BearingDegrees = bearingDegrees;
            RelativeHeadingDegrees = relativeHeadingDegrees;
            HeadingKnown = headingKnown;
            ClaimProgress01 = claimProgress01;
        }

        public HuntObject Object { get; }
        public DiscoveryState State { get; }

        /// <summary>Player-to-object distance in meters, NaN when no fix.</summary>
        public double DistanceMeters { get; }

        /// <summary>Bearing from player to object, 0–360°, NaN when no fix.</summary>
        public double BearingDegrees { get; }

        /// <summary>Signed turn from device heading to the object bearing, −180…+180°. Meaningful only when HeadingKnown.</summary>
        public float RelativeHeadingDegrees { get; }

        public bool HeadingKnown { get; }

        /// <summary>Claim completion fraction while CLAIM_PENDING, else 0.</summary>
        public float ClaimProgress01 { get; }
    }
}
