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
