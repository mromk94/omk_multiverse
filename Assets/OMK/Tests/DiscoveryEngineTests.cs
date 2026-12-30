using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>Proximity evaluation: distances → discovery states, radius overrides, demotion, no-fix behavior.</summary>
    public class DiscoveryEngineTests
    {
        static readonly GeoCoordinate Player = new GeoCoordinate(-1.2921, 36.8219, 1660);

        TreasureStateManager _states;
        DiscoveryEngine _engine;
        HuntSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _states = new TreasureStateManager();
            _engine = new DiscoveryEngine(_states);
            _settings = new HuntSettings
            {
                searchRadiusMeters = 100f,
                discoveryRadiusMeters = 15f,
                requiredAccuracyMeters = 20f,
                claimSeconds = 1.5f
            };
        }

        static HuntObject AtDistance(string id, double meters, float radiusOverride = 0f)
        {
            return new HuntObject
            {
                Id = id,
                DisplayName = id,
                Position = GeoMath.DestinationPoint(Player, 45, meters),
                DiscoveryRadiusMeters = radiusOverride
            };
        }

        static HuntPlayerState Fix(GeoCoordinate position, float accuracy = 5f) =>
            new HuntPlayerState(position, true, accuracy, 0f, true);

        [Test]
        public void ObjectInsideDiscoveryRadius_BecomesDiscoverable()
        {
            var obj = AtDistance("in", 10);
            _states.Track(obj);

            HuntObjectView view = _engine.Evaluate(obj, Fix(Player), _settings);

            Assert.AreEqual(DiscoveryState.Discoverable, view.State);
            Assert.AreEqual(10.0, view.DistanceMeters, 0.5);
        }

        [Test]
        public void ObjectInsideSearchRadius_BecomesNearby()
        {
            var obj = AtDistance("near", 50);
            _states.Track(obj);

            HuntObjectView view = _engine.Evaluate(obj, Fix(Player), _settings);

            Assert.AreEqual(DiscoveryState.Nearby, view.State);
            Assert.AreEqual(45.0, view.BearingDegrees, 1.0);
        }

        [Test]
        public void ObjectBeyondSearchRadius_StaysHidden()
        {
            var obj = AtDistance("far", 200);
            _states.Track(obj);

            HuntObjectView view = _engine.Evaluate(obj, Fix(Player), _settings);

            Assert.AreEqual(DiscoveryState.Hidden, view.State);
        }

        [Test]
        public void Boundaries_AreInclusive()
        {
            var atDiscovery = AtDistance("edge-in", _settings.discoveryRadiusMeters);
            var atSearch = AtDistance("edge-out", _settings.searchRadiusMeters);
            _states.Track(atDiscovery);
            _states.Track(atSearch);

            Assert.AreEqual(DiscoveryState.Discoverable, _engine.Evaluate(atDiscovery, Fix(Player), _settings).State);
            Assert.AreEqual(DiscoveryState.Nearby, _engine.Evaluate(atSearch, Fix(Player), _settings).State);
        }

        [Test]
        public void PerObjectRadiusOverride_IsHonored()
        {
            var obj = AtDistance("wide", 25, radiusOverride: 30f);
            _states.Track(obj);

            Assert.AreEqual(DiscoveryState.Discoverable, _engine.Evaluate(obj, Fix(Player), _settings).State);
        }

        [Test]
        public void MovingAway_DemotesDiscoverableToHidden()
        {
            var obj = AtDistance("retreat", 10);
            _states.Track(obj);
            _engine.Evaluate(obj, Fix(Player), _settings);
            Assert.AreEqual(DiscoveryState.Discoverable, _states.GetState(obj));

            GeoCoordinate far = GeoMath.DestinationPoint(Player, 0, 500);
            _engine.Evaluate(obj, Fix(far), _settings);

            Assert.AreEqual(DiscoveryState.Hidden, _states.GetState(obj));
        }

        [Test]
        public void NoFix_LeavesStateAndReportsNaN()
        {
            var obj = AtDistance("dark", 10);
            _states.Track(obj);

            var noFix = new HuntPlayerState(default, false, float.NaN, 0f, false);
            HuntObjectView view = _engine.Evaluate(obj, noFix, _settings);

            Assert.AreEqual(DiscoveryState.Hidden, view.State);
            Assert.IsTrue(double.IsNaN(view.DistanceMeters));
        }

        [Test]
        public void RelativeHeading_PopulatedWhenHeadingValid()
        {
            var obj = AtDistance("dir", 50);
            _states.Track(obj);

            var facingNorth = new HuntPlayerState(Player, true, 5f, 0f, true);
            HuntObjectView view = _engine.Evaluate(obj, facingNorth, _settings);

            Assert.IsTrue(view.HeadingKnown);
            Assert.AreEqual(45f, view.RelativeHeadingDegrees, 1.0f);
        }
    }
}
