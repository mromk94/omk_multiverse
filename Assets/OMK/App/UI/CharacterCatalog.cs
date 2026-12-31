using System.Collections.Generic;
using OMK.Hunt;
using OMK.Spatial;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Reusable character profile for a treasure creature — the
    /// presentation-layer contract between a HuntObject and its 3D
    /// body. The HuntObject (id, rewards, rules) is untouched; this is
    /// purely "what it looks like in the world".
    /// </summary>
    public struct CharacterProfile
    {
        /// <summary>Stable character id ("shiba", "dragon", …).</summary>
        public string CharacterId;
        /// <summary>Resources path of the model prefab (GLB import).</summary>
        public string ResourcePath;
        /// <summary>Target standing height in meters — the model's real
        /// renderer bounds are measured at bind and scaled to this, so
        /// GLB sources in arbitrary units never produce giants or mice.</summary>
        public float HeightMeters;
        /// <summary>Foot-level correction on the virtual floor (m).</summary>
        public float GroundOffset;
        /// <summary>Where it lives: floor, hover, air.</summary>
        public PlacementProfile Placement;
        /// <summary>Yaw-billboard toward the camera (AR pet look).</summary>
        public bool FacePlayer;
        /// <summary>Exact imported clip names (case-insensitive); the
        /// "Armature|" prefix may be omitted — an unmatched name logs a
        /// warning and falls back instead of silently picking the first
        /// substring hit.</summary>
        public string IdleClip, RevealClip, InteractClip, CollectClip;
        /// <summary>Tint applied to the procedural crystal fallback.</summary>
        public Color CrystalTint;
    }

    /// <summary>
    /// Character registry + hunt-object → profile resolution. New
    /// creatures register one row here; <see cref="For"/> picks the body
    /// deterministically from the object's tier/reward so the same
    /// treasure always hatches into the same creature.
    /// </summary>
    public static class CharacterCatalog
    {
        public static readonly CharacterProfile Shiba = new CharacterProfile
        {
            CharacterId = "shiba",
            ResourcePath = "Characters/ShibaInu_Quaternius",
            HeightMeters = 1.1f,
            GroundOffset = 0f,
            Placement = PlacementProfile.Grounded,
            FacePlayer = true,
            IdleClip = "AnimalArmature|Idle",
            RevealClip = "AnimalArmature|Jump_ToIdle",
            InteractClip = "AnimalArmature|Eating",
            CollectClip = "AnimalArmature|Death",
            CrystalTint = new Color(0.35f, 0.72f, 1f)
        };

        public static readonly CharacterProfile Dragon = new CharacterProfile
        {
            CharacterId = "dragon",
            ResourcePath = "Characters/Dragon_Quaternius",
            HeightMeters = 2.2f,
            GroundOffset = 0f,
            Placement = PlacementProfile.Floating,
            FacePlayer = true,
            IdleClip = "CharacterArmature|Flying_Idle",
            RevealClip = "CharacterArmature|Yes",
            InteractClip = "CharacterArmature|Fast_Flying",
            CollectClip = "CharacterArmature|Death",
            CrystalTint = new Color(0.62f, 0.35f, 1f)
        };

        static readonly CharacterProfile[] Roster = { Shiba, Dragon };

        /// <summary>All registered profiles (for prefetching).</summary>
        public static IReadOnlyList<CharacterProfile> All => Roster;

        /// <summary>
        /// Deterministic hunt-object → character. High-value/tiered
        /// treasures hatch the dragon; everything else the shiba. Extend
        /// the roster by adding profiles + mapping rules — the object
        /// itself never changes.
        /// </summary>
        public static CharacterProfile For(HuntObject o)
        {
            if (o != null)
            {
                string tier = o.Tier != null ? o.Tier.ToLowerInvariant() : "";
                if (o.RewardPoints >= 300 || tier.Contains("epic")
                    || tier.Contains("legend") || tier.Contains("myth"))
                    return Dragon;
            }
            return Shiba;
        }
    }
}
