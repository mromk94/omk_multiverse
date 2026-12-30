using System.Collections.Generic;
using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>
    /// End-to-end deterministic scenario over the simulated world: fixed
    /// coordinates, injected delta-times — no frames, sensors or Time.time.
    /// </summary>
    public class HuntEngineTests
    {
        static readonly GeoCoordinate Anchor = SimulatedHuntWorld.NairobiAnchor;

        HuntEngine _engine;
        HuntSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = new HuntSettings
            {
                searchRadiusMeters = 100f,
                discoveryRadiusMeters = 15f,
                requiredAccuracyMeters = 20f,
                claimSeconds = 1.5f
            };
            _engine = new HuntEngine(_settings);
        }

        static HuntPlayerState Fix(GeoCoordinate position, float accuracy = 5f, float heading = 0f) =>
            new HuntPlayerState(position, true, accuracy, heading, true);

        static readonly HuntPlayerState NoFix = new HuntPlayerState(default, false, float.NaN, 0f, false);

        HuntObjectView View(string id) => _engine.GetView(id).Value;

        static GeoCoordinate Near(HuntObject obj, double meters) =>
            GeoMath.DestinationPoint(obj.Position, 0, meters);

        [Test]
        public void SimulatedWorld_HasFiveTreasures()
        {
            var world = SimulatedHuntWorld.CreateNairobi();
            Assert.AreEqual(5, world.Count);
            foreach (HuntObject o in world)
                Assert.IsTrue(o.Position.IsValid, o.Id + " has a valid position");
        }

        [Test]
        public void Begin_StartsSession_AllObjectsHidden()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());

            Assert.AreEqual(HuntState.Active, _engine.State);
            Assert.AreEqual(5, _engine.Objects.Count);
            Assert.AreEqual(5, _engine.Session.CountInState(DiscoveryState.Hidden));
        }

        [Test]
        public void Update_WithoutFix_LeavesEverythingHidden()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, NoFix);

            Assert.AreEqual(5, _engine.Session.CountInState(DiscoveryState.Hidden));
            foreach (HuntObjectView v in _engine.Views)
                Assert.IsTrue(double.IsNaN(v.DistanceMeters));
        }

        [Test]
        public void Update_AtAnchor_ClassifiesByDistance()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));

            // Catalog: 45m, 60m, 80m, 95m inside 100m search → Nearby; 140m → Hidden.
            Assert.AreEqual(4, _engine.Session.CountInState(DiscoveryState.Nearby));
            Assert.AreEqual(1, _engine.Session.CountInState(DiscoveryState.Hidden));

            HuntObjectView nearest = View("treasure-acacia");
            Assert.AreEqual(45.0, nearest.DistanceMeters, 0.5);
        }

        [Test]
        public void Approaching_RevealsAndCollects_FullPlayerJourney()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));

            var revealed = new List<string>();
            var collected = new List<string>();
            int points = 0;
            _engine.ObjectRevealed += o => revealed.Add(o.Id);
            _engine.ObjectCollected += o => collected.Add(o.Id);
            _engine.RewardGranted += g => points += g.points;

            HuntObject acacia = _engine.FindObject("treasure-acacia");

            // Step inside the discovery radius → reveal.
            _engine.Update(0.1f, Fix(Near(acacia, 5)));
            Assert.AreEqual(DiscoveryState.Discoverable, View("treasure-acacia").State);
            Assert.Contains("treasure-acacia", revealed);

            // Interact → claim pending, then completes deterministically.
            Assert.IsTrue(_engine.TryInteract("treasure-acacia"));
            Assert.AreEqual(DiscoveryState.ClaimPending, View("treasure-acacia").State);

            _engine.Update(0.75f, Fix(Near(acacia, 5)));
            _engine.Update(0.75f, Fix(Near(acacia, 5)));

            Assert.AreEqual(DiscoveryState.Collected, View("treasure-acacia").State);
            Assert.Contains("treasure-acacia", collected);
            Assert.AreEqual(10, points);
            Assert.AreEqual(10, _engine.TotalRewardPoints);
            Assert.AreEqual(1, _engine.Session.CollectedCount);
        }

        [Test]
        public void Interact_OnNonDiscoverable_ReturnsFalse()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));

            Assert.IsFalse(_engine.TryInteract("treasure-acacia")); // Nearby, not Discoverable
            Assert.IsFalse(_engine.TryInteract("treasure-uhuru"));  // Hidden
            Assert.IsFalse(_engine.TryInteract("no-such-object"));
        }

        [Test]
        public void Interact_WithPoorAccuracy_ReturnsFalse()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            HuntObject acacia = _engine.FindObject("treasure-acacia");
            GeoCoordinate near = Near(acacia, 5);
            _engine.Update(0.1f, Fix(near, accuracy: 50f)); // inside radius but bad fix

            Assert.AreEqual(DiscoveryState.Discoverable, View("treasure-acacia").State);
            Assert.IsFalse(_engine.TryInteract("treasure-acacia"));
            Assert.AreEqual(DiscoveryState.Discoverable, View("treasure-acacia").State);
        }

        [Test]
        public void WalkingOutMidClaim_CancelsBackToDiscoverable()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            HuntObject acacia = _engine.FindObject("treasure-acacia");
            GeoCoordinate near = Near(acacia, 5);

            _engine.Update(0.1f, Fix(near));
            _engine.TryInteract("treasure-acacia");
            Assert.AreEqual(DiscoveryState.ClaimPending, View("treasure-acacia").State);

            // Player leaves the radius mid-claim → demotion cancels the claim.
            _engine.Update(0.1f, Fix(GeoMath.DestinationPoint(acacia.Position, 0, 50)));

            Assert.AreEqual(DiscoveryState.Nearby, View("treasure-acacia").State);
        }

        [Test]
        public void Pause_FreezesEvaluation_UntilResume()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));
            _engine.Pause();

            float before = _engine.Session.ElapsedSeconds;
            HuntObject acacia = _engine.FindObject("treasure-acacia");
            _engine.Update(0.1f, Fix(Near(acacia, 5)));

            Assert.AreEqual(before, _engine.Session.ElapsedSeconds);
            // Views are frozen at the pre-pause evaluation — acacia is still Nearby.
            Assert.AreEqual(DiscoveryState.Nearby, View("treasure-acacia").State);

            _engine.Resume();
            _engine.Update(0.1f, Fix(Near(acacia, 5)));
            Assert.AreEqual(DiscoveryState.Discoverable, View("treasure-acacia").State);
        }

        [Test]
        public void End_ClearsSessionAndObjects()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));
            _engine.End();

            Assert.AreEqual(HuntState.Idle, _engine.State);
            Assert.IsNull(_engine.Session);
            Assert.AreEqual(0, _engine.Objects.Count);
            Assert.AreEqual(0, _engine.Views.Count);
        }

        [Test]
        public void Collect_AllFive_AccumulatesAllRewards()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            int expected = 0;
            foreach (HuntObject o in _engine.Objects)
                expected += o.RewardPoints; // 10+15+20+25+30 = 100

            foreach (HuntObject o in new List<HuntObject>(_engine.Objects))
            {
                GeoCoordinate near = Near(o, 5);
                _engine.Update(0.1f, Fix(near));
                Assert.IsTrue(_engine.TryInteract(o.Id), o.Id + " interact failed");
                _engine.Update(0.8f, Fix(near));
                _engine.Update(0.8f, Fix(near));
            }

            Assert.AreEqual(expected, _engine.TotalRewardPoints);
            Assert.AreEqual(5, _engine.Session.CollectedCount);
            Assert.AreEqual(5, _engine.Rewards.PendingSync.Count);
        }

        [Test]
        public void ApplySettings_ChangesThresholdsLive()
        {
            _engine.Begin(SimulatedHuntWorld.CreateNairobi());
            _engine.Update(0.1f, Fix(Anchor));
            Assert.AreEqual(1, _engine.Session.CountInState(DiscoveryState.Hidden));

            _engine.ApplySettings(new HuntSettings { searchRadiusMeters = 200f, discoveryRadiusMeters = 15f, requiredAccuracyMeters = 20f, claimSeconds = 1.5f });
            _engine.Update(0.1f, Fix(Anchor));

            Assert.AreEqual(0, _engine.Session.CountInState(DiscoveryState.Hidden));
            Assert.AreEqual(5, _engine.Session.CountInState(DiscoveryState.Nearby));
        }
    }
}
