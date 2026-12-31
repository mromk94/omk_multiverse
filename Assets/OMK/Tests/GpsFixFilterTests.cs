using NUnit.Framework;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>
    /// GPS fix-acceptance: ordinary on-foot movement is admitted, indoor
    /// multipath jumps are held, low-confidence fixes can't displace a
    /// better position, delayed updates and real relocations get through.
    /// Distances built as latitude deltas (~111.2 m per 0.001°).
    /// </summary>
    public class GpsFixFilterTests
    {
        static readonly GeoCoordinate Home = new GeoCoordinate(6.5244, 3.3792);
        const double Tol = 0.001;

        static GpsFixFilter.Settings S => new GpsFixFilter.Settings
        {
            AbsoluteMeters = 15f,
            MaxSpeedMps = 5f,
            RefixGapSeconds = 4f,
            RefixAccuracyRatio = 0.6f,
            RefixMaxMeters = 60f
        };

        static GeoCoordinate North(double meters)
        {
            return new GeoCoordinate(Home.Latitude + meters / 111195.0, Home.Longitude);
        }

        static GpsFixFilter.Verdict Eval(double jumpMeters, float prevAcc, float nextAcc,
            double dt, out double jump, out double speed)
        {
            return GpsFixFilter.Evaluate(Home, true, prevAcc,
                North(jumpMeters), nextAcc, dt, S, out jump, out speed);
        }

        // ── Anchoring ────────────────────────────────────────────

        [Test]
        public void FirstFix_AlwaysAccepted()
        {
            var v = GpsFixFilter.Evaluate(Home, false, 0f,
                North(500), 30f, 1.0, S, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptFirst, v);
        }

        // ── Ordinary movement ────────────────────────────────────

        [Test]
        public void Move2M_Accepted()
        {
            var v = Eval(2.0, 8f, 8f, 1.0, out double jump, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptMove, v);
            Assert.AreEqual(2.0, jump, 0.2);
        }

        [Test]
        public void Move5M_Accepted()
        {
            var v = Eval(5.0, 8f, 8f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptMove, v);
        }

        // ── Glitches ─────────────────────────────────────────────

        [Test]
        public void Jump30M_Rejected()
        {
            var v = Eval(30.0, 20f, 20f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.RejectJump, v);
        }

        [Test]
        public void Jump60M_Rejected()
        {
            var v = Eval(60.0, 20f, 20f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.RejectJump, v);
        }

        [Test]
        public void PoorAccuracy_CannotDisplaceGoodFix()
        {
            // 12m inside the absolute cap, but ±30m vs held ±8m — held.
            var v = Eval(12.0, 8f, 30f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.RejectLowConfidence, v);
        }

        [Test]
        public void WithinCap_EqualConfidence_Accepted()
        {
            var v = Eval(12.0, 8f, 8f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptWithinCap, v);
        }

        // ── Time-aware paths ─────────────────────────────────────

        [Test]
        public void DelayedUpdate_WidensBudget()
        {
            // 20s of walking ≈ 28m at 1.4m/s — legitimate, must pass.
            var v = Eval(28.0, 10f, 10f, 20.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptMove, v);
        }

        [Test]
        public void Reacquisition_ImprovedAccuracy_AcceptsRefix()
        {
            // 5s gap, then a 40m jump back to truth with much better
            // accuracy — beyond the cap, legitimate only as a re-fix.
            var v = Eval(40.0, 30f, 8f, 5.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptRefix, v);
        }

        [Test]
        public void Reacquisition_WorseAccuracy_StillRejected()
        {
            var v = Eval(40.0, 8f, 30f, 5.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.RejectJump, v);
        }

        [Test]
        public void RestartedService_Accepts()
        {
            var v = Eval(80.0, 10f, 10f, -5.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.AcceptRestart, v);
        }

        // ── Cap invariants ───────────────────────────────────────

        [Test]
        public void Accuracy_NeverInflatesCap()
        {
            // ±40m self-report must NOT legitimise a 30m teleport.
            var v = Eval(30.0, 10f, 40f, 1.0, out _, out _);
            Assert.AreEqual(GpsFixFilter.Verdict.RejectJump, v);
        }

        [Test]
        public void ImpliedSpeed_Reported()
        {
            Eval(30.0, 20f, 20f, 2.0, out _, out double speed);
            Assert.AreEqual(15.0, speed, 0.5);
        }
    }
}
