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

        /// <summary>Five treasures at fixed bearings/distances — deterministic across runs.</summary>
        public static List<HuntObject> CreateNairobi()
        {
            return new List<HuntObject>
            {
                Make("treasure-acacia",   "Acacia Cache",     20,  45,  10, "CLASS I RELIC",
                    "A surveyor's chest, sealed where the acacia broke through the old rail depot."),
                Make("treasure-baobab",   "Baobab Relic",     110, 80,  15, "CLASS I RELIC",
                    "The baobabs were already old when the city was young. This one kept something."),
                Make("treasure-savanna",  "Savanna Shard",    200, 95,  20, "CLASS II RELIC",
                    "A fragment of signal-metal that fell with the last meteor shower over the plains."),
                Make("treasure-uhuru",    "Uhuru Fragment",   285, 140, 25, "CLASS II RELIC",
                    "Carried across the square on independence night — it still hums when held."),
                Make("treasure-keystone", "Nairobi Keystone", 330, 60,  30, "CLASS III RELIC",
                    "The anchor stone every other signal bends toward. The city was mapped around it.")
            };
        }

        static HuntObject Make(string id, string name, double bearingDeg, double distanceMeters,
            int reward, string tier, string lore)
        {
            return new HuntObject
            {
                Id = id,
                DisplayName = name,
                Position = GeoMath.DestinationPoint(NairobiAnchor, bearingDeg, distanceMeters),
                DiscoveryRadiusMeters = 0f, // inherit HuntSettings.discoveryRadiusMeters
                RewardPoints = reward,
                Tier = tier,
                Lore = lore
            };
        }
    }
}
