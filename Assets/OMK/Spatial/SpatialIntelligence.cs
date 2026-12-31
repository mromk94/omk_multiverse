using System;

namespace OMK.Spatial
{
    /// <summary>
    /// Device spatial-awareness tier, detected at runtime.
    ///   Basic    — GPS + compass (+ optional gyro). No environmental
    ///              understanding; placement is camera-relative and
    ///              clearly estimated, never "anchored".
    ///   Enhanced — real plane detection / surface raycasts (ARCore-class
    ///              hardware + packages; not assumed present).
    ///   Advanced — depth sensing, environmental meshing, occlusion.
    /// </summary>
    public enum SpatialCapability
    {
        Basic = 0,
        Enhanced = 1,
        Advanced = 2
    }

    /// <summary>
    /// Reusable placement behaviour for a world object, independent of
    /// how the environment is (or isn't) understood.
    /// </summary>
    public enum PlacementProfile
    {
        /// <summary>Rests on the estimated floor below the horizon.</summary>
        Grounded = 0,
        /// <summary>Hovers near the horizon with a gentle bob.</summary>
        Floating = 1,
        /// <summary>Sits flat on a vertical surface at eye level.</summary>
        WallMounted = 2,
        /// <summary>Rides a fixed elevation above the horizon.</summary>
        Airborne = 3,
        /// <summary>Pinned to a screen point — pure UI fallback.</summary>
        ScreenGuided = 4
    }

    /// <summary>
    /// Pure placement math + capability detection for the 3D layer.
    /// No Unity objects, no allocations — unit-testable like GeoMath.
    /// On Basic hardware every placement is an ESTIMATE: a virtual floor
    /// plane at <c>groundDropMeters</c> below the camera, not a detected
    /// surface. Callers must never present this as real anchoring.
    /// </summary>
    public static class SpatialIntelligence
    {
        /// <summary>Deterministic detection core — injected flags, testable.</summary>
        public static SpatialCapability Detect(bool xrPlanes, bool xrDepthMesh)
        {
            if (xrDepthMesh) return SpatialCapability.Advanced;
            if (xrPlanes) return SpatialCapability.Enhanced;
            return SpatialCapability.Basic;
        }

        /// <summary>
        /// Runtime detection. No ARCore/AR Foundation dependency is
        /// assumed — today that means Basic everywhere; when AR packages
        /// are added this is the single place to wire their availability
        /// checks (e.g. ARSession.state, depth subsystem descriptors).
        /// </summary>
        public static SpatialCapability Detect()
        {
            return Detect(xrPlanes: false, xrDepthMesh: false);
        }

        /// <summary>
        /// Elevation above the horizon (degrees) at which a profile
        /// places an object <paramref name="distMeters"/> away.
        /// Grounded/WallMounted sit on the virtual floor — their
        /// elevation naturally drops toward the horizon with distance
        /// (atan(-drop/dist)), which is what sells "on the ground".
        /// </summary>
        public static double ProfileElevationDeg(
            PlacementProfile profile, double distMeters,
            double groundDropMeters, double airborneElevDeg)
        {
            switch (profile)
            {
                case PlacementProfile.Grounded:
                case PlacementProfile.WallMounted:
                    return Math.Atan2(-groundDropMeters, Math.Max(distMeters, 0.5))
                        * (180.0 / Math.PI);
                case PlacementProfile.Airborne:
                    return airborneElevDeg;
                default: // Floating, ScreenGuided
                    return 0.0;
            }
        }

        /// <summary>
        /// Real distances compress into a comfortable render distance so
        /// objects stay inside the near/far frustum: near objects keep
        /// separation, far ones stop at a readable maximum.
        /// </summary>
        public static double DisplayDistanceMeters(double distMeters, double minM, double maxM)
        {
            if (double.IsNaN(distMeters) || distMeters < minM) return minM;
            return Math.Min(distMeters, maxM);
        }

        /// <summary>
        /// 0..1 blend that slides the 2D targeting marker onto the 3D
        /// creature's elevation as the player closes in. Far targets keep
        /// the marker at the geographic bearing point (horizon level);
        /// near targets place it on the creature so the indicator and the
        /// visible body share one spot. Smoothstep — no abrupt jumps.
        /// <paramref name="startMeters"/> is where the blend begins.
        /// </summary>
        public static double MarkerAlignBlend(double distMeters, double startMeters)
        {
            if (double.IsNaN(distMeters)) return 0.0;
            double span = Math.Max(startMeters - 1.5, 0.5);
            double t = Math.Max(0.0, Math.Min(1.0, (distMeters - 1.5) / span));
            return 1.0 - t * t * (3.0 - 2.0 * t);
        }

        /// <summary>Tunable creature-scaling model — one row of config.</summary>
        public struct CreatureScaleParams
        {
            /// <summary>Hard bounds on world scale — never gigantic or invisible.</summary>
            public float Min;
            public float Max;
            /// <summary>Distance (m) at which world scale = 1.</summary>
            public float ReferenceMeters;
            /// <summary>Scale exponent inside the reference distance — &lt;1
            /// means the creature looms as the player approaches.</summary>
            public float NearExponent;
            /// <summary>Scale exponent beyond the reference distance — far
            /// creatures stay small but don't vanish entirely.</summary>
            public float FarExponent;
            /// <summary>Distance band (m) over which a gentle presence boost
            /// eases in while entering claim range — no abrupt pops.</summary>
            public float BoostStartMeters;
            public float BoostEndMeters;
            /// <summary>Peak multiplier of the presence boost (1 = none).</summary>
            public float BoostGain;
        }

        /// <summary>
        /// Distance-aware world scale: apparent (angular) size GROWS as the
        /// player approaches — the looming cue the old constant-size model
        /// lacked — while clamps + a smooth near-range presence boost keep
        /// it believable and pop-free. Visual only: the geographic anchor
        /// is never touched.
        /// </summary>
        public static double CreatureScale(double displayDist, in CreatureScaleParams p)
        {
            double r = Math.Max(p.ReferenceMeters, 0.1);
            double d = Math.Max(displayDist, 0.1);
            double e = d <= r ? p.NearExponent : p.FarExponent;
            double ws = Math.Pow(d / r, e);
            double t = (d - p.BoostEndMeters) / Math.Max(p.BoostStartMeters - p.BoostEndMeters, 0.5);
            t = Math.Max(0.0, Math.Min(1.0, t));
            double boost = 1.0 + (p.BoostGain - 1.0) * (1.0 - t * t * (3.0 - 2.0 * t));
            return Math.Max(p.Min, Math.Min(p.Max, ws * boost));
        }

        /// <summary>
        /// Uniform world scale that keeps the apparent (angular) size of
        /// an object roughly constant while preserving a mild distance
        /// cue — an object at display distance <paramref name="displayDist"/>
        /// is scaled to <c>displayDist / referenceDist</c>.
        /// </summary>
        public static double WorldScale(double displayDist, double referenceDist)
        {
            return displayDist / Math.Max(referenceDist, 0.1);
        }

        /// <summary>
        /// Whether a profile claims environmental anchoring. On Basic
        /// hardware this is always false — used by the UI to badge
        /// estimated placement honestly.
        /// </summary>
        public static bool IsEnvironmentAnchored(PlacementProfile profile, SpatialCapability cap)
        {
            if (cap == SpatialCapability.Basic) return false;
            return profile == PlacementProfile.Grounded || profile == PlacementProfile.WallMounted;
        }
    }
}
