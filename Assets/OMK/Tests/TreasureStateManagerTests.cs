using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>State-graph legality and event behavior of the treasure state machine.</summary>
    public class TreasureStateManagerTests
    {
        TreasureStateManager _states;
        HuntObject _obj;

        [SetUp]
        public void SetUp()
        {
            _states = new TreasureStateManager();
            _obj = new HuntObject { Id = "t1", DisplayName = "T1", Position = new GeoCoordinate(0, 0) };
            _states.Track(_obj);
        }

        [Test]
        public void NewlyTrackedObject_IsHidden()
        {
            Assert.AreEqual(DiscoveryState.Hidden, _states.GetState(_obj));
        }

        [Test]
        public void ProximityStates_AreReachableInBothDirections()
        {
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Nearby));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Discoverable));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Nearby));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Hidden));
            Assert.AreEqual(DiscoveryState.Hidden, _states.GetState(_obj));
        }

        [Test]
        public void FullChain_HiddenToCollected_Works()
        {
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Nearby));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Discoverable));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.ClaimPending));
            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Collected));
        }

        [Test]
        public void ClaimPending_RequiresDiscoverable()
        {
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.ClaimPending));

            _states.TryTransition(_obj, DiscoveryState.Nearby);
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.ClaimPending));
        }

        [Test]
        public void Collected_RequiresClaimPending()
        {
            _states.TryTransition(_obj, DiscoveryState.Discoverable);
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.Collected));
        }

        [Test]
        public void Collected_IsTerminal()
        {
            _states.TryTransition(_obj, DiscoveryState.Nearby);
            _states.TryTransition(_obj, DiscoveryState.Discoverable);
            _states.TryTransition(_obj, DiscoveryState.ClaimPending);
            _states.TryTransition(_obj, DiscoveryState.Collected);

            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.Hidden));
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.Nearby));
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.Discoverable));
        }

        [Test]
        public void ClaimPending_DemotesToNearbyWhenPlayerLeaves()
        {
            _states.TryTransition(_obj, DiscoveryState.Nearby);
            _states.TryTransition(_obj, DiscoveryState.Discoverable);
            _states.TryTransition(_obj, DiscoveryState.ClaimPending);

            Assert.IsTrue(_states.TryTransition(_obj, DiscoveryState.Nearby));
        }

        [Test]
        public void IllegalTransition_FiresNoEvent()
        {
            int events = 0;
            _states.StateChanged += (o, f, t) => events++;

            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.ClaimPending));
            Assert.IsFalse(_states.TryTransition(_obj, DiscoveryState.Collected));
            Assert.AreEqual(0, events);
        }

        [Test]
        public void LegalTransition_FiresEventWithStates()
        {
            DiscoveryState from = DiscoveryState.Collected, to = DiscoveryState.Collected;
            HuntObject seen = null;
            _states.StateChanged += (o, f, t) => { seen = o; from = f; to = t; };

            _states.TryTransition(_obj, DiscoveryState.Nearby);

            Assert.AreSame(_obj, seen);
            Assert.AreEqual(DiscoveryState.Hidden, from);
            Assert.AreEqual(DiscoveryState.Nearby, to);
        }

        [Test]
        public void UntrackedObject_ReportsHiddenAndRejectsTransitions()
        {
            var stray = new HuntObject { Id = "stray", Position = new GeoCoordinate(0, 0) };
            Assert.AreEqual(DiscoveryState.Hidden, _states.GetState(stray));
            Assert.IsFalse(_states.TryTransition(stray, DiscoveryState.Nearby));
        }
    }
}
