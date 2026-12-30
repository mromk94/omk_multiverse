using NUnit.Framework;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>
    /// Spatial intelligence layer: capability-tier detection, placement-
    /// profile elevations (virtual floor vs airborne vs floating),
    /// display-distance clamping and world scale. These are the math the
    /// World3DLayer relies on for honest, estimated placement on Basic
    /// hardware — no fake anchoring.
    /// </summary>
    public class SpatialIntelligenceTests
    {
        const double GroundDrop = 1.5;
        const double AirborneElev = 14.0;
        const double Tol = 0.001;

        // ── Capability tiers ─────────────────────────────────────

        [Test]
        public void Detect_NoXr_IsBasic()
        {
            Assert.AreEqual(SpatialCapability.Basic,
                SpatialIntelligence.Detect(xrPlanes: false, xrDepthMesh: false));
        }

        [Test]
        public void Detect_Planes_IsEnhanced()
        {
            Assert.AreEqual(SpatialCapability.Enhanced,
                SpatialIntelligence.Detect(xrPlanes: true, xrDepthMesh: false));
        }

        [Test]
        public void Detect_DepthMesh_IsAdvanced()
        {
            Assert.AreEqual(SpatialCapability.Advanced,
                SpatialIntelligence.Detect(xrPlanes: true, xrDepthMesh: true));
        }

        // ── Grounded profile (virtual floor) ─────────────────────

        [Test]
        public void Grounded_Near_SitsBelowHorizon()
        {
            // 5 m away, 1.5 m floor drop → atan2(-1.5, 5) ≈ -16.7°.
            double e = SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Grounded, 5.0, GroundDrop, AirborneElev);
            Assert.AreEqual(-16.699, e, 0.01);
        }

        [Test]
        public void Grounded_Far_ApproachesHorizon()
        {
            double e = SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Grounded, 100.0, GroundDrop, AirborneElev);
            Assert.Less(e, 0.0);
            Assert.Greater(e, -2.0); // nearly level, still below
        }

        [Test]
        public void Grounded_DistanceOrdering_DeepensNearer()
        {
            double near = SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Grounded, 5.0, GroundDrop, AirborneElev);
            double far = SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Grounded, 50.0, GroundDrop, AirborneElev);
            Assert.Less(near, far); // nearer = lower under horizon
        }

        [Test]
        public void Grounded_ZeroDistance_UsesClamp_NotInfinity()
        {
            double e = SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Grounded, 0.0, GroundDrop, AirborneElev);
            Assert.IsFalse(double.IsNaN(e));
            Assert.IsFalse(double.IsInfinity(e));
            Assert.Greater(e, -90.0);
        }

        // ── Other profiles ───────────────────────────────────────

        [Test]
        public void Floating_StaysOnHorizon()
        {
            Assert.AreEqual(0.0, SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Floating, 20.0, GroundDrop, AirborneElev), Tol);
        }

        [Test]
        public void Airborne_UsesConfiguredElevation()
        {
            Assert.AreEqual(AirborneElev, SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.Airborne, 20.0, GroundDrop, AirborneElev), Tol);
        }

        [Test]
        public void ScreenGuided_StaysOnHorizon()
        {
            Assert.AreEqual(0.0, SpatialIntelligence.ProfileElevationDeg(
                PlacementProfile.ScreenGuided, 20.0, GroundDrop, AirborneElev), Tol);
        }

        // ── Display distance / world scale ───────────────────────

        [Test]
        public void DisplayDistance_ClampsToRange()
        {
            Assert.AreEqual(3.0, SpatialIntelligence.DisplayDistanceMeters(0.5, 3.0, 60.0), Tol);
            Assert.AreEqual(20.0, SpatialIntelligence.DisplayDistanceMeters(20.0, 3.0, 60.0), Tol);
            Assert.AreEqual(60.0, SpatialIntelligence.DisplayDistanceMeters(200.0, 3.0, 60.0), Tol);
        }

        [Test]
        public void DisplayDistance_NaN_ClampsToMin()
        {
            Assert.AreEqual(3.0, SpatialIntelligence.DisplayDistanceMeters(
                double.NaN, 3.0, 60.0), Tol);
        }

        [Test]
        public void WorldScale_KeepsMildDistanceCue()
        {
            double near = SpatialIntelligence.WorldScale(5.0, 10.0);
            double far = SpatialIntelligence.WorldScale(50.0, 10.0);
            Assert.AreEqual(0.5, near, Tol);
            Assert.AreEqual(5.0, far, Tol);
            Assert.Less(near, far);
        }

        // ── Anchoring honesty ────────────────────────────────────

        [Test]
        public void IsEnvironmentAnchored_Basic_AlwaysFalse()
        {
            foreach (PlacementProfile p in System.Enum.GetValues(typeof(PlacementProfile)))
                Assert.IsFalse(SpatialIntelligence.IsEnvironmentAnchored(p, SpatialCapability.Basic));
        }

        [Test]
        public void IsEnvironmentAnchored_Enhanced_GroundedTrue()
        {
            Assert.IsTrue(SpatialIntelligence.IsEnvironmentAnchored(
                PlacementProfile.Grounded, SpatialCapability.Enhanced));
            Assert.IsFalse(SpatialIntelligence.IsEnvironmentAnchored(
                PlacementProfile.Airborne, SpatialCapability.Enhanced));
        }
    }
}
