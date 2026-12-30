using NUnit.Framework;
using OMK.Hunt;
using OMK.Spatial;

namespace OMK.Tests
{
    /// <summary>Claim flow: gating, timer completion, cancels and accuracy re-validation.</summary>
    public class CollectionControllerTests
    {
        TreasureStateManager _states;
        CollectionController _claims;
        HuntSettings _settings;
        HuntObject _obj;

        [SetUp]
        public void SetUp()
        {
            _states = new TreasureStateManager();
            _claims = new CollectionController(_states);
            _settings = new HuntSettings
            {
                searchRadiusMeters = 100f,
                discoveryRadiusMeters = 15f,
                requiredAccuracyMeters = 20f,
                claimSeconds = 1.5f
            };
            _obj = new HuntObject { Id = "t1", DisplayName = "T1", Position = new GeoCoordinate(0, 0), RewardPoints = 10 };
            _states.Track(_obj);
        }

        void MakeDiscoverable()
        {
            _states.TryTransition(_obj, DiscoveryState.Nearby);
            _states.TryTransition(_obj, DiscoveryState.Discoverable);
        }

        [Test]
        public void BeginClaim_RequiresDiscoverable()
        {
            Assert.IsFalse(_claims.TryBeginClaim(_obj, 5f, _settings));
        }

        [Test]
        public void BeginClaim_RequiresAcceptableAccuracy()
        {
            MakeDiscoverable();
            Assert.IsFalse(_claims.TryBeginClaim(_obj, 25f, _settings));
            Assert.AreEqual(DiscoveryState.Discoverable, _states.GetState(_obj));
        }

        [Test]
        public void BeginClaim_RejectsNaNAccuracy()
        {
            MakeDiscoverable();
            Assert.IsFalse(_claims.TryBeginClaim(_obj, float.NaN, _settings));
        }

        [Test]
        public void BeginClaim_OnDiscoverable_StartsPending()
        {
            MakeDiscoverable();
            Assert.IsTrue(_claims.TryBeginClaim(_obj, 5f, _settings));
            Assert.AreEqual(DiscoveryState.ClaimPending, _states.GetState(_obj));
            Assert.IsTrue(_claims.IsPending(_obj));
        }

        [Test]
        public void BeginClaim_WhenAlreadyPending_IsRejected()
        {
            MakeDiscoverable();
            Assert.IsTrue(_claims.TryBeginClaim(_obj, 5f, _settings));
            Assert.IsFalse(_claims.TryBeginClaim(_obj, 5f, _settings));
        }

        [Test]
        public void Tick_CompletesAfterClaimSeconds()
        {
            MakeDiscoverable();
            _claims.TryBeginClaim(_obj, 5f, _settings);

            int completed = 0;
            _claims.ClaimCompleted += o => completed++;

            _claims.Tick(0.75f, 5f, _settings);
            Assert.AreEqual(DiscoveryState.ClaimPending, _states.GetState(_obj));
            Assert.AreEqual(0, completed);

            _claims.Tick(0.75f, 5f, _settings);
            Assert.AreEqual(DiscoveryState.Collected, _states.GetState(_obj));
            Assert.AreEqual(1, completed);
        }

        [Test]
        public void Progress_TracksElapsedFraction()
        {
            MakeDiscoverable();
            _claims.TryBeginClaim(_obj, 5f, _settings);
            _claims.Tick(0.75f, 5f, _settings);
            Assert.AreEqual(0.5f, _claims.ClaimProgress01(_obj), 1e-4f);
        }

        [Test]
        public void DegradedAccuracy_CancelsPendingClaim()
        {
            MakeDiscoverable();
            _claims.TryBeginClaim(_obj, 5f, _settings);

            int cancelled = 0;
            _claims.ClaimCancelled += o => cancelled++;

            _claims.Tick(0.1f, 50f, _settings);

            Assert.AreEqual(1, cancelled);
            Assert.AreEqual(DiscoveryState.Discoverable, _states.GetState(_obj));
            Assert.IsFalse(_claims.IsPending(_obj));
        }

        [Test]
        public void PlayerCancel_ReturnsToDiscoverable()
        {
            MakeDiscoverable();
            _claims.TryBeginClaim(_obj, 5f, _settings);

            Assert.IsTrue(_claims.CancelClaim(_obj.Id));
            Assert.AreEqual(DiscoveryState.Discoverable, _states.GetState(_obj));
            Assert.IsFalse(_claims.IsPending(_obj));
        }

        [Test]
        public void ProximityDemotion_AutoCancelsPendingClaim()
        {
            MakeDiscoverable();
            _claims.TryBeginClaim(_obj, 5f, _settings);

            int cancelled = 0;
            _claims.ClaimCancelled += o => cancelled++;

            // Player walks out of range — discovery engine demotes to Nearby.
            _states.TryTransition(_obj, DiscoveryState.Nearby);

            Assert.AreEqual(1, cancelled);
            Assert.IsFalse(_claims.IsPending(_obj));
        }
    }
}
