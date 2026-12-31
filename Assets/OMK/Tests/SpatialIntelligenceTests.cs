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

        // ── Marker↔creature alignment blend ──────────────────────

        const double AlignStart = 15.0;

        [Test]
        public void MarkerAlignBlend_Far_IsZero()
        {
            Assert.AreEqual(0.0,
                SpatialIntelligence.MarkerAlignBlend(40.0, AlignStart), Tol);
            Assert.AreEqual(0.0,
                SpatialIntelligence.MarkerAlignBlend(20.0, AlignStart), Tol);
        }

        [Test]
        public void MarkerAlignBlend_AtStart_IsZero()
        {
            Assert.AreEqual(0.0,
                SpatialIntelligence.MarkerAlignBlend(15.0, AlignStart), Tol);
        }

        [Test]
        public void MarkerAlignBlend_MidRange_IsPartial()
        {
            double b = SpatialIntelligence.MarkerAlignBlend(10.0, AlignStart);
            Assert.Greater(b, 0.2);
            Assert.Less(b, 0.5); // ~0.32 — easing in, not snapped
        }

        [Test]
        public void MarkerAlignBlend_Close_NearlyComplete()
        {
            double b = SpatialIntelligence.MarkerAlignBlend(5.0, AlignStart);
            Assert.Greater(b, 0.8);
            Assert.LessOrEqual(b, 1.0);
        }

        [Test]
        public void MarkerAlignBlend_AtFeet_IsOne()
        {
            Assert.AreEqual(1.0,
                SpatialIntelligence.MarkerAlignBlend(1.5, AlignStart), Tol);
            Assert.Greater(SpatialIntelligence.MarkerAlignBlend(2.0, AlignStart), 0.95);
        }

        [Test]
        public void MarkerAlignBlend_Monotonic_ApproachNeverDecreases()
        {
            double prev = -1.0;
            foreach (double d in new[] { 40.0, 20.0, 15.0, 10.0, 5.0, 2.0 })
            {
                double b = SpatialIntelligence.MarkerAlignBlend(d, AlignStart);
                Assert.GreaterOrEqual(b, prev);
                prev = b;
            }
        }

        [Test]
        public void MarkerAlignBlend_NaN_IsZero()
        {
            Assert.AreEqual(0.0,
                SpatialIntelligence.MarkerAlignBlend(double.NaN, AlignStart), Tol);
        }

        // ── Creature distance-aware scale ─────────────────────────

        static SpatialIntelligence.CreatureScaleParams ScaleP => new SpatialIntelligence.CreatureScaleParams
        {
            Min = 0.4f, Max = 3f, ReferenceMeters = 10f,
            NearExponent = 0.4f, FarExponent = 0.55f,
            BoostStartMeters = 12f, BoostEndMeters = 4f, BoostGain = 1.15f
        };

        static double ApparentSize(double dist)
        {
            return SpatialIntelligence.CreatureScale(dist, ScaleP) / dist;
        }

        [Test]
        public void CreatureScale_Approach_Looms()
        {
            // Apparent (angular) size grows monotonically as the player
            // closes in — the looming cue constant-size scaling lacked.
            double prev = -1.0;
            foreach (double d in new[] { 60.0, 40.0, 20.0, 10.0, 5.0, 3.0 })
            {
                double a = ApparentSize(d);
                Assert.Greater(a, prev);
                prev = a;
            }
        }

        [Test]
        public void CreatureScale_Reference_IsOne()
        {
            Assert.AreEqual(1.0,
                SpatialIntelligence.CreatureScale(10.0, ScaleP), 0.06);
        }

        [Test]
        public void CreatureScale_Clamps()
        {
            Assert.AreEqual(0.4, SpatialIntelligence.CreatureScale(0.01, ScaleP), Tol);
            Assert.AreEqual(3.0, SpatialIntelligence.CreatureScale(500.0, ScaleP), Tol);
        }

        [Test]
        public void CreatureScale_Continuous_AcrossReference()
        {
            // No pop where the near/far exponents meet.
            double near = SpatialIntelligence.CreatureScale(9.9, ScaleP);
            double far = SpatialIntelligence.CreatureScale(10.1, ScaleP);
            Assert.AreEqual(near, far, 0.05);
        }

        [Test]
        public void CreatureScale_NearBoost_SubtleAndSmooth()
        {
            // The boost is exactly its configured gain at the end point —
            // a gentle lift, never a jump.
            var noBoost = ScaleP;
            noBoost.BoostGain = 1f;
            double withBoost = SpatialIntelligence.CreatureScale(4.0, ScaleP);
            double without = SpatialIntelligence.CreatureScale(4.0, noBoost);
            Assert.AreEqual(1.15, withBoost / without, 0.02);
            // Outside the band the boost is gone.
            Assert.AreEqual(
                SpatialIntelligence.CreatureScale(40.0, noBoost),
                SpatialIntelligence.CreatureScale(40.0, ScaleP), Tol);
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
