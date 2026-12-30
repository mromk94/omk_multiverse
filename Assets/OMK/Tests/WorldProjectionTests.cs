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

        static WorldProjection.Result Proj(GeoCoordinate target,
            float heading = 0f, float pitch = 0f) =>
            WorldProjection.Project(Player, target, heading, pitch, Cfg, Screen);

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
            var r = WorldProjection.Project(Player, bad, 0f, 0f, Cfg, Screen);

            Assert.IsFalse(r.Valid);
            Assert.IsFalse(r.OnScreen);
        }

        [Test]
        public void MissingGps_PlayerInvalid_ProducesInvalidResult()
        {
            var noFix = new GeoCoordinate(double.NaN, double.NaN, 0);
            var r = WorldProjection.Project(noFix, At(0, 40), 0f, 0f, Cfg, Screen);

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
        public void NaNHeading_ProducesInvalidResult()
        {
            var r = Proj(At(0, 40), heading: float.NaN);

            Assert.IsFalse(r.Valid);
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
