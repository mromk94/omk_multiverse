using NUnit.Framework;
using OMK.App;
using OMK.Spatial;
using UnityEngine;

namespace OMK.Tests
{
    /// <summary>
    /// World-locked marker projection: bearing→screen-x, elevation→screen-y,
    /// front/behind hemisphere handling, distance scaling/fade, edge pinning,
    /// device-rotation response, gyro-missing fallback and invalid inputs.
    /// </summary>
    public class WorldProjectionTests
    {
        static readonly GeoCoordinate Player = new GeoCoordinate(-1.2921, 36.8219, 1660);
        static readonly Vector2 Screen = new Vector2(720f, 1576f);

        static readonly WorldProjection.Settings Cfg = new WorldProjection.Settings
        {
            FovH = 60f,
            FovV = 70f,
            MinScale = 0.5f,
            MaxScale = 1.2f,
            NearMeters = 10f,
            FadeStartMeters = 50f,
            FadeEndMeters = 100f,
            EdgeMargin = 40f
        };

        static GeoCoordinate At(double bearing, double meters, double altDelta = 0.0)
        {
            GeoCoordinate p = GeoMath.DestinationPoint(Player, bearing, meters);
            return new GeoCoordinate(p.Latitude, p.Longitude, p.Altitude + altDelta);
        }

        /// <summary>Camera attitude for a simulated device pose —
        /// zero-roll camera convention, same as the dev sim override.</summary>
        static Quaternion Att(float heading = 0f, float pitch = 0f) =>
            Quaternion.Euler(-pitch, heading, 0f);

        static WorldProjection.Result Proj(GeoCoordinate target,
            float heading = 0f, float pitch = 0f) =>
            WorldProjection.Project(Player, target, Att(heading, pitch), Cfg, Screen);

        // ── Front hemisphere ────────────────────────────────────────

        [Test]
        public void TargetAhead_ProjectsToScreenCenter()
        {
            var r = Proj(At(0, 40));

            Assert.IsTrue(r.Valid);
            Assert.IsTrue(r.OnScreen);
            Assert.IsFalse(r.Behind);
            Assert.AreEqual(0f, r.Screen.x, 0.5f);
            Assert.AreEqual(0f, r.Screen.y, 0.5f);
        }

        [Test]
        public void TargetRight_ProjectsRight()
        {
            // 20° right of heading, inside the ±30° h-FOV.
            var r = Proj(At(20, 40));

            Assert.IsTrue(r.OnScreen);
            Assert.Greater(r.Screen.x, 0f);
            Assert.Less(r.Screen.x, Screen.x * 0.5f);
        }

        [Test]
        public void TargetLeft_ProjectsLeft()
        {
            var r = Proj(At(-20, 40));

            Assert.IsTrue(r.OnScreen);
            Assert.Less(r.Screen.x, 0f);
            Assert.Greater(r.Screen.x, -Screen.x * 0.5f);
        }

        [Test]
        public void HorizontalSymmetry_MirrorsAcrossCenter()
        {
            var right = Proj(At(20, 40));
            var left = Proj(At(-20, 40));

            Assert.AreEqual(right.Screen.x, -left.Screen.x, 0.5f);
            Assert.AreEqual(right.Screen.y, left.Screen.y, 0.001f);
        }

        // ── Behind hemisphere ───────────────────────────────────────

        [Test]
        public void TargetBehind_IsMarkedBehind()
        {
            var r = Proj(At(180, 40));

            Assert.IsTrue(r.Valid);
            Assert.IsTrue(r.Behind);
            Assert.IsFalse(r.OnScreen);
        }

        [Test]
        public void TargetBehindRight_PinsToRightEdge()
        {
            var r = Proj(At(170, 40)); // relYaw +170 → shortest turn is right

            Assert.IsTrue(r.Behind);
            Assert.AreEqual(1, r.EdgeDirX);
            Assert.AreEqual(Screen.x * 0.5f - Cfg.EdgeMargin, r.Edge.x, 0.5f);
        }

        [Test]
        public void TargetBehindLeft_PinsToLeftEdge()
        {
            var r = Proj(At(-170, 40));

            Assert.IsTrue(r.Behind);
            Assert.AreEqual(-1, r.EdgeDirX);
            Assert.AreEqual(-(Screen.x * 0.5f - Cfg.EdgeMargin), r.Edge.x, 0.5f);
        }

        [Test]
        public void BehindTarget_NeverAppearsAhead()
        {
            // A 175°-offset target must not land near screen center.
            var r = Proj(At(175, 40));

            Assert.IsFalse(r.OnScreen);
            Assert.Greater(Mathf.Abs(r.Edge.x), Screen.x * 0.25f);
        }

        // ── Vertical axis ───────────────────────────────────────────

        [Test]
        public void CameraTiltedDown_TargetSitsHighOnScreen()
        {
            // Phone pitched down 20° → horizon-level target sits above center.
            var r = Proj(At(0, 40), pitch: -20f);

            Assert.IsTrue(r.OnScreen);
            Assert.Greater(r.Screen.y, 0f);
        }

        [Test]
        public void CameraTiltedUp_TargetSitsLowOnScreen()
        {
            var r = Proj(At(0, 40), pitch: 30f);

            Assert.Greater(r.RelPitchDeg, -35.01f);
            Assert.Less(r.Screen.y, 0f);
        }

        [Test]
        public void ElevatedTarget_ProjectsAboveHorizon()
        {
            // +20 m altitude at 40 m out ≈ +26.5° elevation.
            var r = Proj(At(0, 40, altDelta: 20.0));

            Assert.Greater(r.RelPitchDeg, 20f);
            Assert.Greater(r.Screen.y, 0f);
        }

        [Test]
        public void LevelCamera_GroundTargetOnHorizon()
        {
            // Missing-gyro fallback: pitch defaults to 0 → markers rest on
            // the horizon line, identical to a level camera.
            var r = Proj(At(15, 60), pitch: 0f);

            Assert.AreEqual(0f, r.Screen.y, 0.5f);
        }

        // ── Device rotation ─────────────────────────────────────────

        [Test]
        public void DeviceRotation_MovesMarkerOppositeDirection()
        {
            var before = Proj(At(0, 40), heading: 0f);
            var after = Proj(At(0, 40), heading: 15f); // phone yawed 15° right

            Assert.Greater(before.Screen.x, after.Screen.x); // marker slides left
            Assert.AreEqual(-15f, after.RelBearingDeg, 0.5f);
        }

        [Test]
        public void FullTurn_ReturnsToCenter()
        {
            var a = Proj(At(0, 40), heading: 0f);
            var b = Proj(At(0, 40), heading: 360f);

            Assert.AreEqual(a.RelBearingDeg, b.RelBearingDeg, 0.01f);
            Assert.AreEqual(a.Screen.x, b.Screen.x, 0.01f);
        }

        // ── Distance behaviour ──────────────────────────────────────

        [Test]
        public void NearTarget_ScalesUp()
        {
            var r = Proj(At(0, 8)); // inside NearMeters

            Assert.AreEqual(Cfg.MaxScale, r.Scale, 0.01f);
            Assert.AreEqual(1f, r.Alpha, 0.01f);
        }

        [Test]
        public void FarTarget_ShrinksAndFades()
        {
            var r = Proj(At(0, 95)); // past FadeStart, before FadeEnd

            Assert.Less(r.Scale, 0.8f); // ~0.73: between MinScale and MaxScale
            Assert.Greater(r.Scale, Cfg.MinScale);
            Assert.Less(r.Alpha, 0.6f);
            Assert.Greater(r.Alpha, 0.3f); // never below the floor
        }

        [Test]
        public void VeryFarTarget_HitsAlphaFloor()
        {
            var r = Proj(At(0, 200));

            Assert.AreEqual(0.35f, r.Alpha, 0.01f);
        }

        [Test]
        public void DistanceScalesMonotonically()
        {
            float prev = Proj(At(0, 5)).Scale;
            for (double d = 10; d <= 100; d += 15)
            {
                float s = Proj(At(0, d)).Scale;
                Assert.LessOrEqual(s, prev + 0.001f);
                prev = s;
            }
        }

        // ── Off-screen edge pinning ─────────────────────────────────

        [Test]
        public void OffAxisTarget_ClampedToEdge()
        {
            var r = Proj(At(60, 40)); // outside ±30° h-FOV but in front

            Assert.IsFalse(r.OnScreen);
            Assert.IsFalse(r.Behind);
            Assert.AreEqual(1, r.EdgeDirX);
            Assert.AreEqual(Screen.x * 0.5f - Cfg.EdgeMargin, r.Edge.x, 0.5f);
        }

        [Test]
        public void SteepPitchOffset_ClampedVertically()
        {
            var r = Proj(At(0, 40), pitch: -60f); // target 60° above view center

            Assert.IsFalse(r.OnScreen);
            Assert.AreEqual(0, r.EdgeDirX); // horizontal is fine — top clamp only
            Assert.AreEqual(Screen.y * 0.5f - Cfg.EdgeMargin, r.Edge.y, 0.5f);
        }

        // ── Stability & invalid input ───────────────────────────────

        [Test]
        public void InvalidCoordinates_ProduceInvalidResult()
        {
            var bad = new GeoCoordinate(95, 0, 0); // latitude out of range
            var r = WorldProjection.Project(Player, bad, Att(), Cfg, Screen);

            Assert.IsFalse(r.Valid);
            Assert.IsFalse(r.OnScreen);
        }

        [Test]
        public void MissingGps_PlayerInvalid_ProducesInvalidResult()
        {
            var noFix = new GeoCoordinate(double.NaN, double.NaN, 0);
            var r = WorldProjection.Project(noFix, At(0, 40), Att(), Cfg, Screen);

            Assert.IsFalse(r.Valid);
            Assert.IsFalse(r.OnScreen);
            Assert.IsFalse(r.Behind);
        }

        [Test]
        public void MissingGyro_PitchZero_MarkersRestOnHorizon()
        {
            // Gyro absent → pitch falls back to 0 → marker sits on the
            // horizon line; horizontal projection must be unaffected.
            var r = Proj(At(-15, 30), pitch: 0f);

            Assert.IsTrue(r.OnScreen);
            Assert.AreEqual(0f, r.Screen.y, 0.5f);
            Assert.Less(r.Screen.x, 0f);
        }

        [Test]
        public void NaNAttitude_ProducesInvalidResult()
        {
            var nan = new Quaternion(float.NaN, 0f, 0f, float.NaN);
            var r = WorldProjection.Project(Player, At(0, 40), nan, Cfg, Screen);

            Assert.IsFalse(r.Valid);
        }

        [Test]
        public void ZeroAttitude_ProducesInvalidResult()
        {
            var zero = new Quaternion(0f, 0f, 0f, 0f);
            var r = WorldProjection.Project(Player, At(0, 40), zero, Cfg, Screen);

            Assert.IsFalse(r.Valid);
        }

        // ── Spec §7: camera-relative cardinal sweep ─────────────────
        // A fixed target at geographic north while the device rotates
        // through the compass rose — the indicator must track the camera
        // view, left/right/behind all correct.

        [Test]
        public void NorthTarget_DeviceFacesNorth_Centered()
        {
            var r = Proj(At(0, 40), heading: 0f);

            Assert.IsTrue(r.OnScreen);
            Assert.IsFalse(r.Behind);
            Assert.AreEqual(0f, r.RelBearingDeg, 0.5f);
            Assert.AreEqual(0f, r.Screen.x, 0.5f);
        }

        [Test]
        public void NorthTarget_DeviceFacesEast_IndicatorLeft()
        {
            // Camera yawed 90° right → north falls 90° to camera's left.
            var r = Proj(At(0, 40), heading: 90f);

            Assert.AreEqual(-90f, r.RelBearingDeg, 0.5f);
            Assert.Less(r.CamDir.x, 0f);
            Assert.AreEqual(-1, r.EdgeDirX);
            Assert.Less(r.Edge.x, 0f);
        }

        [Test]
        public void NorthTarget_DeviceFacesSouth_IndicatorBehind()
        {
            var r = Proj(At(0, 40), heading: 180f);

            Assert.IsTrue(r.Behind);
            Assert.IsFalse(r.OnScreen);
            Assert.AreEqual(180f, Mathf.Abs(r.RelBearingDeg), 0.5f);
        }

        [Test]
        public void NorthTarget_DeviceFacesWest_IndicatorRight()
        {
            var r = Proj(At(0, 40), heading: 270f);

            Assert.AreEqual(90f, r.RelBearingDeg, 0.5f);
            Assert.Greater(r.CamDir.x, 0f);
            Assert.AreEqual(1, r.EdgeDirX);
            Assert.Greater(r.Edge.x, 0f);
        }

        [Test]
        public void DiagonalTargets_LandInCorrectQuadrants()
        {
            // Device faces north; targets at NE/NW/SE/SW.
            var ne = Proj(At(45, 40));
            Assert.IsTrue(ne.OnScreen == false); // 45° > 30° h-half-FOV
            Assert.AreEqual(1, ne.EdgeDirX);
            Assert.AreEqual(45f, ne.RelBearingDeg, 0.5f);

            var nw = Proj(At(315, 40));
            Assert.AreEqual(-1, nw.EdgeDirX);
            Assert.AreEqual(-45f, nw.RelBearingDeg, 0.5f);

            var se = Proj(At(135, 40));
            Assert.IsTrue(se.Behind);
            Assert.AreEqual(1, se.EdgeDirX);   // shortest turn is right
            Assert.AreEqual(135f, se.RelBearingDeg, 0.5f);

            var sw = Proj(At(225, 40));
            Assert.IsTrue(sw.Behind);
            Assert.AreEqual(-1, sw.EdgeDirX);
            Assert.AreEqual(-135f, sw.RelBearingDeg, 0.5f);
        }

        [Test]
        public void WrapSeam_NoReversalAt360()
        {
            // Device at 359.5° vs 0.5° — the target at north must sit on
            // nearly the same pixels either side of the seam.
            var a = Proj(At(0, 40), heading: 359.5f);
            var b = Proj(At(0, 40), heading: 0.5f);

            Assert.AreEqual(0.5f, a.RelBearingDeg, 0.1f);
            Assert.AreEqual(-0.5f, b.RelBearingDeg, 0.1f);
            Assert.AreEqual(a.Screen.x, -b.Screen.x, 1f); // mirrored, not jumped
            Assert.AreEqual(a.EdgeDirX, b.EdgeDirX);      // both on-screen → 0
        }

        [Test]
        public void BehindRight_SaysTurnRight_BehindLeft_SaysTurnLeft()
        {
            var br = Proj(At(150, 40));
            Assert.IsTrue(br.Behind);
            Assert.AreEqual(1, br.EdgeDirX);
            Assert.Greater(br.Edge.x, 0f);

            var bl = Proj(At(210, 40));
            Assert.IsTrue(bl.Behind);
            Assert.AreEqual(-1, bl.EdgeDirX);
            Assert.Less(bl.Edge.x, 0f);
        }

        [Test]
        public void Projection_IsDeterministic()
        {
            GeoCoordinate t = At(33, 77, 4.0);
            var a = Proj(t, heading: 42f, pitch: -8f);
            var b = Proj(t, heading: 42f, pitch: -8f);

            Assert.AreEqual(a.Screen, b.Screen);
            Assert.AreEqual(a.Edge, b.Edge);
            Assert.AreEqual(a.Scale, b.Scale);
            Assert.AreEqual(a.Alpha, b.Alpha);
            Assert.AreEqual(a.OnScreen, b.OnScreen);
            Assert.AreEqual(a.Behind, b.Behind);
        }

        [Test]
        public void CoincidentTarget_DoesNotThrowOrNaN()
        {
            var r = Proj(Player); // distance ≈ 0

            Assert.IsTrue(r.Valid);
            Assert.IsFalse(float.IsNaN(r.Screen.x));
            Assert.IsFalse(float.IsNaN(r.Scale));
        }
    }
}
