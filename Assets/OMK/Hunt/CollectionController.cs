using System;
using System.Collections.Generic;

namespace OMK.Hunt
{
    /// <summary>
    /// Claim-interaction flow. A claim may be started only while the object
    /// is DISCOVERABLE and the current GPS accuracy passes the configured
    /// gate; it then runs for <see cref="HuntSettings.claimSeconds"/> and
    /// completes into COLLECTED. The claim cancels back to DISCOVERABLE when
    /// the accuracy degrades or the player leaves the discovery radius
    /// (driven by <see cref="TreasureStateManager"/> demotions).
    /// </summary>
    public sealed class CollectionController
    {
        sealed class PendingClaim
        {
            public HuntObject Object;
            public float Elapsed;
        }

        readonly TreasureStateManager _states;
        readonly Dictionary<string, PendingClaim> _pending = new Dictionary<string, PendingClaim>();
        readonly List<PendingClaim> _scratch = new List<PendingClaim>();

        public CollectionController(TreasureStateManager states)
        {
            _states = states ?? throw new ArgumentNullException(nameof(states));
            _states.StateChanged += OnStateChanged;
        }

        public event Action<HuntObject> ClaimStarted;
        public event Action<HuntObject> ClaimCancelled;
        public event Action<HuntObject> ClaimCompleted;

        /// <summary>True while a claim on this object is in flight.</summary>
        public bool IsPending(HuntObject obj) => obj != null && _pending.ContainsKey(obj.Id);

        /// <summary>0..1 progress of the pending claim, or 0.</summary>
        public float ClaimProgress01(HuntObject obj)
        {
            return obj != null && _pending.TryGetValue(obj.Id, out PendingClaim claim)
                ? claim.Elapsed
                : 0f;
        }

        /// <summary>
        /// Starts a claim on a DISCOVERABLE object. Returns false when the
        /// object is in the wrong state or the GPS accuracy gate fails.
        /// </summary>
        public bool TryBeginClaim(HuntObject obj, float accuracyMeters, HuntSettings settings)
        {
            if (obj == null || settings == null)
                return false;
            if (_states.GetState(obj) != DiscoveryState.Discoverable)
                return false;
            if (!ProximityCalculator.IsAccuracyAcceptable(accuracyMeters, settings.requiredAccuracyMeters))
                return false;
            if (_pending.ContainsKey(obj.Id))
                return false;

            _pending.Add(obj.Id, new PendingClaim { Object = obj, Elapsed = 0f });
            _states.TryTransition(obj, DiscoveryState.ClaimPending);
            ClaimStarted?.Invoke(obj);
            return true;
        }

        /// <summary>Advances all pending claims; completes or cancels each as its timer/accuracy resolves.</summary>
        public void Tick(float deltaTime, float accuracyMeters, HuntSettings settings)
        {
            if (_pending.Count == 0)
                return;

            _scratch.Clear();
            foreach (PendingClaim claim in _pending.Values)
                _scratch.Add(claim);

            for (int i = 0; i < _scratch.Count; i++)
            {
                PendingClaim claim = _scratch[i];
                if (!_pending.ContainsKey(claim.Object.Id))
                    continue; // already resolved by a state transition this tick

                if (!ProximityCalculator.IsAccuracyAcceptable(accuracyMeters, settings.requiredAccuracyMeters))
                {
                    Cancel(claim.Object, "accuracy degraded");
                    continue;
                }

                claim.Elapsed += deltaTime / settings.claimSeconds;
                if (claim.Elapsed >= 1f && _states.GetState(claim.Object) == DiscoveryState.ClaimPending)
                {
                    _pending.Remove(claim.Object.Id);
                    _states.TryTransition(claim.Object, DiscoveryState.Collected);
                    ClaimCompleted?.Invoke(claim.Object);
                }
            }
        }

        /// <summary>Player-initiated cancel — returns the object to DISCOVERABLE.</summary>
        public bool CancelClaim(string objectId)
        {
            PendingClaim found = null;
            foreach (PendingClaim claim in _pending.Values)
            {
                if (claim.Object.Id == objectId)
                {
                    found = claim;
                    break;
                }
            }
            if (found == null)
                return false;

            Cancel(found.Object, "cancelled by player");
            return true;
        }

        /// <summary>Drops every pending claim back to DISCOVERABLE (session pause/end).</summary>
        public void CancelAll(string reason)
        {
            _scratch.Clear();
            foreach (PendingClaim claim in _pending.Values)
                _scratch.Add(claim);
            for (int i = 0; i < _scratch.Count; i++)
                Cancel(_scratch[i].Object, reason);
        }

        void Cancel(HuntObject obj, string reason)
        {
            if (!_pending.Remove(obj.Id))
                return;
            // ClaimPending → Discoverable is a legal proximity transition.
            _states.TryTransition(obj, DiscoveryState.Discoverable);
            ClaimCancelled?.Invoke(obj);
        }

        void OnStateChanged(HuntObject obj, DiscoveryState from, DiscoveryState to)
        {
            // A proximity demotion (player left the radius) removes the claim
            // without touching state — the state manager already moved it.
            if (to != DiscoveryState.ClaimPending && _pending.Remove(obj.Id))
                ClaimCancelled?.Invoke(obj);
        }
    }
}
