using System.Collections.Generic;
using OMK.Spatial;

namespace OMK.Hunt
{
    /// <summary>
    /// Deterministic local treasure catalog for the Alpha 0.1 playable
    /// prototype. Positions are projected with <see cref="GeoMath.DestinationPoint"/>
    /// from the Nairobi anchor the editor GPS simulation wanders around, so
    /// the world always surrounds the simulated player. A future server-fed
    /// catalog replaces this through the same <see cref="IHuntService.BeginHunt"/>
    /// entry point.
    /// </summary>
    public static class SimulatedHuntWorld
    {
        /// <summary>Matches the GPS editor-simulation anchor in GpsService.</summary>
        public static readonly GeoCoordinate NairobiAnchor = OMK.Spatial.SpatialAnchors.Nairobi;

        /// <summary>Five treasures at fixed bearings/distances around the Nairobi anchor — deterministic across runs.</summary>
        public static List<HuntObject> CreateNairobi() => Create(NairobiAnchor);

        /// <summary>
        /// The same five treasures projected around an arbitrary anchor —
        /// on device this is the player's first good GPS fix, so the sector
        /// always surrounds the hunter instead of a fixed city.
        /// </summary>
        public static List<HuntObject> Create(GeoCoordinate anchor)
        {
            return new List<HuntObject>
            {
                Make(anchor, "treasure-acacia",   "Acacia Cache",     20,  45,  10, "CLASS I RELIC",
                    "A surveyor's chest, sealed where the acacia broke through the old rail depot."),
                Make(anchor, "treasure-baobab",   "Baobab Relic",     110, 80,  15, "CLASS I RELIC",
                    "The baobabs were already old when the city was young. This one kept something."),
                Make(anchor, "treasure-savanna",  "Savanna Shard",    200, 95,  20, "CLASS II RELIC",
                    "A fragment of trace-metal that fell with the last meteor shower over the plains."),
                Make(anchor, "treasure-uhuru",    "Uhuru Fragment",   285, 140, 25, "CLASS II RELIC",
                    "Carried across the square on independence night — it still hums when held."),
                Make(anchor, "treasure-keystone", "Nairobi Keystone", 330, 60,  30, "CLASS III RELIC",
                    "The anchor stone every other trace bends toward. The city was mapped around it.")
            };
        }

        static HuntObject Make(GeoCoordinate anchor, string id, string name, double bearingDeg, double distanceMeters,
            int reward, string tier, string lore)
        {
            return new HuntObject
            {
                Id = id,
                DisplayName = name,
                Position = GeoMath.DestinationPoint(anchor, bearingDeg, distanceMeters),
                DiscoveryRadiusMeters = 0f, // inherit HuntSettings.discoveryRadiusMeters
                RewardPoints = reward,
                Tier = tier,
                Lore = lore
            };
        }
    }
}
