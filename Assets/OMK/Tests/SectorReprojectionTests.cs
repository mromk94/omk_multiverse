using System.Collections.Generic;
using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>
    /// Virtual→real frame transition: when the first GPS fix lands after a
    /// dead-reckoned session, every live object is re-projected around the
    /// player preserving its offset — so markers stay lockable and claims
    /// can't hit "empty space" thousands of km from the objects.
    /// </summary>
    public class SectorReprojectionTests
    {
        static readonly GeoCoordinate Virtual = SpatialAnchors.Nairobi;
        // Player's first real fix, ~5 km from the virtual anchor.
        static readonly GeoCoordinate Real = GeoMath.DestinationPoint(SpatialAnchors.Nairobi, 0, 5000);

        [Test]
        public void Reproject_PreservesDistanceAndBearing_FromPlayer()
        {
            var objects = SimulatedHuntWorld.Create(Virtual);
            var snapshot = new Dictionary<string, GeoCoordinate>();
            foreach (var o in objects) snapshot[o.Id] = o.Position;

            HuntService.ReprojectObjects(objects, Virtual, Real);

            foreach (var o in objects)
            {
                double oldDist = ProximityCalculator.HaversineDistanceMeters(Virtual, snapshot[o.Id]);
                double newDist = ProximityCalculator.HaversineDistanceMeters(Real, o.Position);
                Assert.AreEqual(oldDist, newDist, 0.5, o.Id + " distance changed");

                double oldBrg = ProximityCalculator.BearingDegrees(Virtual, snapshot[o.Id]);
                double newBrg = ProximityCalculator.BearingDegrees(Real, o.Position);
                Assert.AreEqual(oldBrg, newBrg, 0.5, o.Id + " bearing changed");
            }
        }

        [Test]
        public void Reproject_MovesObjectsNearThePlayer()
        {
            var objects = SimulatedHuntWorld.Create(Virtual);
            HuntService.ReprojectObjects(objects, Virtual, Real);
            foreach (var o in objects)
            {
                double d = ProximityCalculator.HaversineDistanceMeters(Real, o.Position);
                Assert.Less(d, 500, o.Id + " left stranded far from player");
            }
        }

        [Test]
        public void Reproject_NullAndInvalid_NoThrow()
        {
            Assert.DoesNotThrow(() => HuntService.ReprojectObjects(null, Virtual, Real));
            Assert.DoesNotThrow(() => HuntService.ReprojectObjects(
                new List<HuntObject> { new HuntObject { Id = "x", Position = Virtual } },
                default, Real));
        }
    }
}
