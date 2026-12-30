using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>Deterministic checks of the geographic math — known coordinate pairs with analytic expectations.</summary>
    public class ProximityCalculatorTests
    {
        static readonly GeoCoordinate Origin = new GeoCoordinate(0, 0);

        [Test]
        public void HaversineDistance_IdenticalPoints_IsZero()
        {
            Assert.AreEqual(0.0, ProximityCalculator.HaversineDistanceMeters(Origin, Origin), 1e-6);
        }

        [Test]
        public void HaversineDistance_OneDegreeLatitude_IsAbout111km()
        {
            double d = ProximityCalculator.HaversineDistanceMeters(Origin, new GeoCoordinate(1, 0));
            Assert.AreEqual(111194.9, d, 1.0);
        }

        [Test]
        public void HaversineDistance_OneDegreeLongitudeAtEquator_IsAbout111km()
        {
            double d = ProximityCalculator.HaversineDistanceMeters(Origin, new GeoCoordinate(0, 1));
            Assert.AreEqual(111194.9, d, 1.0);
        }

        [Test]
        public void Bearing_DueNorth_IsZero()
        {
            Assert.AreEqual(0.0, ProximityCalculator.BearingDegrees(Origin, new GeoCoordinate(1, 0)), 0.5);
        }

        [Test]
        public void Bearing_DueEast_Is90()
        {
            Assert.AreEqual(90.0, ProximityCalculator.BearingDegrees(Origin, new GeoCoordinate(0, 1)), 0.5);
        }

        [Test]
        public void Bearing_DueSouth_Is180()
        {
            Assert.AreEqual(180.0, ProximityCalculator.BearingDegrees(Origin, new GeoCoordinate(-1, 0)), 0.5);
        }

        [Test]
        public void Bearing_DueWest_Is270()
        {
            Assert.AreEqual(270.0, ProximityCalculator.BearingDegrees(Origin, new GeoCoordinate(0, -1)), 0.5);
        }

        [Test]
        public void RelativeHeading_TargetRight_IsPositive()
        {
            Assert.AreEqual(90f, ProximityCalculator.RelativeHeadingDegrees(90f, 0f), 1e-4f);
        }

        [Test]
        public void RelativeHeading_WrapsAcrossNorth()
        {
            Assert.AreEqual(20f, ProximityCalculator.RelativeHeadingDegrees(10f, 350f), 1e-4f);
            Assert.AreEqual(-20f, ProximityCalculator.RelativeHeadingDegrees(350f, 10f), 1e-4f);
        }

        [Test]
        public void RelativeHeading_StraightAhead_IsZero()
        {
            Assert.AreEqual(0f, ProximityCalculator.RelativeHeadingDegrees(45f, 45f), 1e-4f);
        }

        [Test]
        public void RelativeHeading_DeadBehind_Is180()
        {
            Assert.AreEqual(180f, ProximityCalculator.RelativeHeadingDegrees(180f, 0f), 1e-4f);
        }

        [Test]
        public void IsWithinRadius_BoundaryIsInclusive()
        {
            Assert.IsTrue(ProximityCalculator.IsWithinRadius(15.0, 15.0));
            Assert.IsTrue(ProximityCalculator.IsWithinRadius(14.9, 15.0));
            Assert.IsFalse(ProximityCalculator.IsWithinRadius(15.01, 15.0));
        }

        [Test]
        public void IsAccuracyAcceptable_RespectsThreshold()
        {
            Assert.IsTrue(ProximityCalculator.IsAccuracyAcceptable(20f, 20f));
            Assert.IsTrue(ProximityCalculator.IsAccuracyAcceptable(5f, 20f));
            Assert.IsTrue(ProximityCalculator.IsAccuracyAcceptable(0f, 20f));
            Assert.IsFalse(ProximityCalculator.IsAccuracyAcceptable(20.1f, 20f));
        }

        [Test]
        public void IsAccuracyAcceptable_RejectsInvalidValues()
        {
            Assert.IsFalse(ProximityCalculator.IsAccuracyAcceptable(float.NaN, 20f));
            Assert.IsFalse(ProximityCalculator.IsAccuracyAcceptable(-1f, 20f));
            Assert.IsFalse(ProximityCalculator.IsAccuracyAcceptable(float.PositiveInfinity, 20f));
        }
    }
}
