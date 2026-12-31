using NUnit.Framework;
using OMK.Core;
using OMK.Orientation;
using UnityEngine;

namespace OMK.Tests
{
    /// <summary>
    /// Device-orientation fusion: axis conventions, source matrices,
    /// display-rotation remapping, azimuth+gravity fallback and the
    /// provider's quaternion smoothing. These are MATH tests — the
    /// physical-device acceptance runs (N/E/S/W, tilt, screen rotation)
    /// are still owed on hardware; nothing here substitutes for them.
    /// </summary>
    public class OrientationFusionTests
    {
        readonly float[] _r = new float[9];

        // ---------- pose builders ----------

        // Quaternion multiply a⊗b (x,y,z,w).
        static float[] Mul(float[] a, float[] b)
        {
            return new[]
            {
                a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
                a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
                a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
                a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]
            };
        }

        /// <summary>Rotation-vector payload (x,y,z,w) for the phone held
        /// UPRIGHT in portrait with the camera facing <paramref name="azDeg"/>.
        /// Pose basis: device y→world up, device −z→north, yawed −az about
        /// world up (bearing increases clockwise).</summary>
        static float[] UprightRv(float azDeg)
        {
            float half = -azDeg * Mathf.Deg2Rad * 0.5f;
            var qz = new[] { 0f, 0f, Mathf.Sin(half), Mathf.Cos(half) };
            const float p = 0.7071068f;
            var qpose = new[] { p, 0f, 0f, p };  // Rx(+90): y→up, z→−north
            return Mul(qz, qpose);
        }

        /// <summary>Phone FLAT on the table, top edge toward <paramref name="azDeg"/>.</summary>
        static float[] FlatRv(float azDeg)
        {
            float half = -azDeg * Mathf.Deg2Rad * 0.5f;
            return new[] { 0f, 0f, Mathf.Sin(half), Mathf.Cos(half) };
        }

        void LoadRv(float[] rv)
        {
            OrientationFusion.RotationVectorToMatrix(rv, _r);
        }

        // ---------- convention basics ----------

        [Test]
        public void Wrap360_Normalizes()
        {
            Assert.AreEqual(0f, OrientationFusion.Wrap360(360f), 1e-4f);
            Assert.AreEqual(10f, OrientationFusion.Wrap360(-350f), 1e-4f);
            Assert.AreEqual(90f, OrientationFusion.Wrap360(450f), 1e-4f);
        }

        [Test]
        public void Upright_North_CameraAzimuth_Zero_LevelPitch()
        {
            LoadRv(UprightRv(0f));
            OrientationFusion.Extract(_r,
                out float camAz, out float camPitch, out float camRoll,
                out float devYaw, out float devPitch, out float devRoll);
            Assert.AreEqual(0f, camAz, 0.5f, "camera should face north");
            Assert.AreEqual(0f, camPitch, 0.5f, "camera level");
            Assert.AreEqual(0f, camRoll, 0.5f);
            Assert.AreEqual(90f, devPitch, 0.5f, "top edge up");
        }

        [Test]
        public void Upright_Cardinals_ReportCameraBearings()
        {
            LoadRv(UprightRv(90f));
            OrientationFusion.Extract(_r, out float e, out _, out _, out _, out _, out _);
            Assert.AreEqual(90f, e, 0.5f, "east");

            LoadRv(UprightRv(180f));
            OrientationFusion.Extract(_r, out float s, out _, out _, out _, out _, out _);
            Assert.AreEqual(180f, s, 0.5f, "south");

            LoadRv(UprightRv(270f));
            OrientationFusion.Extract(_r, out float w, out _, out _, out _, out _, out _);
            Assert.AreEqual(270f, w, 0.5f, "west");
        }

        [Test]
        public void Flat_Phone_TopEdge_Bearing_IsDeviceYaw()
        {
            LoadRv(FlatRv(90f));
            OrientationFusion.Extract(_r,
                out float camAz, out float camPitch, out _,
                out float devYaw, out _, out _);
            Assert.AreEqual(-90f, camPitch, 0.5f, "camera faces the ground");
            Assert.AreEqual(90f, devYaw, 0.5f, "top edge east");
        }

        // ---------- quaternion conversion + continuity ----------

        [Test]
        public void Attitude_Quaternion_NoWrapJump_359_To_1()
        {
            LoadRv(UprightRv(359f));
            Quaternion a = OrientationFusion.Attitude(_r);
            LoadRv(UprightRv(1f));
            Quaternion b = OrientationFusion.Attitude(_r);
            Assert.Less(Quaternion.Angle(a, b), 5f,
                "crossing 0/360 must be a tiny rotation, never a 180° flip");
        }

        [Test]
        public void Attitude_Upright_East_YawsToEast()
        {
            LoadRv(UprightRv(90f));
            Quaternion q = OrientationFusion.Attitude(_r);
            Vector3 fwd = q * Vector3.forward;
            float az = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            Assert.AreEqual(90f, az, 0.5f);
        }

        // ---------- display-rotation remap ----------

        [Test]
        public void DisplayRemap_PreservesCameraDirection()
        {
            // Physical pose fixed upright-north; spinning the DISPLAY must
            // not change where the camera points — only which edge is "up".
            LoadRv(UprightRv(0f));
            OrientationFusion.Extract(_r, out float baseAz, out float basePitch,
                out _, out float baseYaw, out _, out _);
            for (int rot = 1; rot <= 3; rot++)
            {
                OrientationFusion.DisplayRemapAxes(rot, out int xa, out int ya);
                var rm = new float[9];
                OrientationFusion.RemapAxes(_r, xa, ya, rm);
                OrientationFusion.Extract(rm, out float camAz, out float camPitch,
                    out _, out float devYaw, out _, out _);
                Assert.AreEqual(baseAz, camAz, 0.5f, $"rot {rot}: camera bearing moved");
                Assert.AreEqual(basePitch, camPitch, 0.5f, $"rot {rot}: camera pitch moved");
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(baseYaw, devYaw)), 45f,
                    $"rot {rot}: top-edge yaw should shift with the display");
            }
        }

        // ---------- accel+mag fusion ----------

        [Test]
        public void AccelMagFusion_Upright_North()
        {
            // Proper accel = up at rest; field = north (dip ignored).
            bool ok = OrientationFusion.FusionRotationMatrix(
                new Vector3(0f, 9.81f, 0f), new Vector3(0f, 0f, -45f), _r);
            Assert.IsTrue(ok);
            OrientationFusion.Extract(_r, out float camAz, out float camPitch,
                out _, out _, out float devPitch, out _);
            Assert.AreEqual(0f, camAz, 1f, "camera north");
            Assert.AreEqual(0f, camPitch, 1f);
            Assert.AreEqual(90f, devPitch, 1f);
        }

        [Test]
        public void AccelMagFusion_Flat_North()
        {
            bool ok = OrientationFusion.FusionRotationMatrix(
                new Vector3(0f, 0f, 9.81f), new Vector3(0f, 45f, 0f), _r);
            Assert.IsTrue(ok);
            OrientationFusion.Extract(_r, out _, out float camPitch, out _,
                out float devYaw, out _, out _);
            Assert.AreEqual(-90f, camPitch, 1f);
            Assert.AreEqual(0f, devYaw, 1f);
        }

        [Test]
        public void AccelMagFusion_Rejects_DegenerateVectors()
        {
            Assert.IsFalse(OrientationFusion.FusionRotationMatrix(
                Vector3.zero, Vector3.one, _r));
            Assert.IsFalse(OrientationFusion.FusionRotationMatrix(
                Vector3.up, Vector3.up, _r), "field ∥ gravity — no heading");
        }

        // ---------- compass+gravity fallback ----------

        [Test]
        public void AzimuthGravity_Upright_ProducesCameraAttitude()
        {
            // gravity DOWN in device coords; upright portrait = −y.
            OrientationFusion.AttitudeFromAzimuthGravity(90f,
                new Vector3(0f, -1f, 0f), _r);
            OrientationFusion.Extract(_r, out float camAz, out float camPitch,
                out _, out _, out float devPitch, out _);
            Assert.AreEqual(90f, camAz, 1f, "compass azimuth → camera east");
            Assert.AreEqual(0f, camPitch, 1f);
            Assert.AreEqual(90f, devPitch, 1f);
        }

        [Test]
        public void AzimuthGravity_Flat_RoutesBearingToTopEdge()
        {
            // Flat face-up: gravity down = −z. The camera axis is vertical
            // so the azimuth can't be a camera bearing — the construction
            // correctly degenerates to the top-edge carrying the bearing.
            OrientationFusion.AttitudeFromAzimuthGravity(180f,
                new Vector3(0f, 0f, -1f), _r);
            OrientationFusion.Extract(_r, out _, out float camPitch, out _,
                out float devYaw, out _, out _);
            Assert.AreEqual(-90f, camPitch, 1f);
            Assert.AreEqual(180f, devYaw, 1f, "top edge carries the bearing");
        }

        // ---------- provider: smoothing + source ----------

        static DeviceOrientationProvider MakeProvider()
        {
            var registry = new OMKServiceRegistry();
            var config = ScriptableObject.CreateInstance<OMKConfiguration>();
            var p = new DeviceOrientationProvider();
            p.Initialize(new OMKServiceContext(registry, config));
            return p;
        }

        [Test]
        public void Provider_InjectedRv_TracksBearing()
        {
            var p = MakeProvider();
            p.InjectSimReading(UprightRv(90f));
            for (int i = 0; i < 60; i++) p.Tick(1f / 60f);
            var o = p.Orientation;
            Assert.IsTrue(o.HeadingValid);
            Assert.AreEqual(OrientationSource.RotationVector, o.Source);
            Assert.AreEqual(90f, o.CameraAzimuthDeg, 3f, "converged east");
        }

        [Test]
        public void Provider_Smoothing_NeverJumps180()
        {
            var p = MakeProvider();
            // Seed near the wrap boundary, then step across it.
            p.InjectSimReading(UprightRv(355f));
            for (int i = 0; i < 60; i++) p.Tick(1f / 60f);
            float prev = p.Orientation.CameraAzimuthDeg;

            float maxJump = 0f;
            for (int i = 0; i < 90; i++)
            {
                p.InjectSimReading(UprightRv((355f + i) % 360f));
                p.Tick(1f / 60f);
                float cur = p.Orientation.CameraAzimuthDeg;
                maxJump = Mathf.Max(maxJump, Mathf.Abs(Mathf.DeltaAngle(prev, cur)));
                prev = cur;
            }
            Assert.Less(maxJump, 60f,
                "per-tick heading delta must stay small across the 0/360 seam");
        }

        [Test]
        public void Provider_SlowThenFast_RotationBothTracked()
        {
            var p = MakeProvider();
            p.InjectSimReading(UprightRv(0f));
            for (int i = 0; i < 90; i++) p.Tick(1f / 60f);

            // slow: 30°/s for 2s → 60°
            for (int i = 0; i < 120; i++)
            {
                p.InjectSimReading(UprightRv(i * 0.5f));
                p.Tick(1f / 60f);
            }
            Assert.AreEqual(60f, p.Orientation.CameraAzimuthDeg, 10f, "slow turn");

            // fast: 180°/s for 0.5s → +90° → ~150°
            for (int i = 0; i < 30; i++)
            {
                p.InjectSimReading(UprightRv(60f + i * 3f));
                p.Tick(1f / 60f);
            }
            for (int i = 0; i < 30; i++)
            {
                p.InjectSimReading(UprightRv(150f));
                p.Tick(1f / 60f);
            }
            Assert.AreEqual(150f, p.Orientation.CameraAzimuthDeg, 15f, "fast turn settles");
        }
    }
}
