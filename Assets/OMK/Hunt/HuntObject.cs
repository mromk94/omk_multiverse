using OMK.Spatial;

namespace OMK.Hunt
{
    /// <summary>
    /// One collectible hunt object anchored to a geographic coordinate.
    /// Pure data — discovery state, distances and claim progress live in the
    /// engine components (<see cref="TreasureStateManager"/>,
    /// <see cref="DiscoveryEngine"/>, <see cref="CollectionController"/>).
    /// </summary>
    public sealed class HuntObject
    {
        public string Id;
        public string DisplayName;
        public GeoCoordinate Position;

        /// <summary>Per-object discovery radius override in meters. Values &lt;= 0 fall back to <see cref="HuntSettings.discoveryRadiusMeters"/>.</summary>
        public float DiscoveryRadiusMeters;

        /// <summary>Local reward granted on collection.</summary>
        public int RewardPoints;

        /// <summary>Rarity/class label shown on reveal + inventory ("CLASS II RELIC"). Optional.</summary>
        public string Tier;

        /// <summary>One-line lore flavor shown on the reveal modal. Optional.</summary>
        public string Lore;
    }
}
