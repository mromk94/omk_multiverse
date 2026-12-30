using System;
using System.Collections.Generic;

namespace OMK.Hunt
{
    /// <summary>One granted reward. <see cref="syncPending"/> marks grants a future server sync has not confirmed — everything is local in Alpha 0.1.</summary>
    [Serializable]
    public sealed class RewardGrant
    {
        public string objectId;
        public string displayName;
        public int points;
        public string reason;
        public bool syncPending;
    }

    /// <summary>
    /// Local reward ledger. Grants once per object — repeats of the same id
    /// are rejected so retries and duplicate events never double-pay.
    /// No server interaction in Alpha 0.1: every grant is recorded
    /// <see cref="RewardGrant.syncPending"/> for the future sync channel.
    /// </summary>
    public sealed class RewardManager
    {
        readonly List<RewardGrant> _grants = new List<RewardGrant>();
        readonly HashSet<string> _granted = new HashSet<string>();

        public int TotalPoints { get; private set; }
        public IReadOnlyList<RewardGrant> Grants => _grants;

        /// <summary>Object ids still awaiting server confirmation (all of them in Alpha).</summary>
        public IReadOnlyList<RewardGrant> PendingSync => _grants.FindAll(g => g.syncPending);

        public event Action<RewardGrant> RewardGranted;

        /// <summary>
        /// Grants <paramref name="obj"/>'s reward once. Returns the grant, or
        /// null when the object was already rewarded.
        /// </summary>
        public RewardGrant Grant(HuntObject obj, string reason)
        {
            if (obj == null || !_granted.Add(obj.Id))
                return null;

            var grant = new RewardGrant
            {
                objectId = obj.Id,
                displayName = obj.DisplayName,
                points = obj.RewardPoints,
                reason = reason,
                syncPending = true
            };
            _grants.Add(grant);
            TotalPoints += grant.points;
            RewardGranted?.Invoke(grant);
            return grant;
        }

        /// <summary>Marks a grant as server-confirmed; returns false when unknown.</summary>
        public bool ConfirmSynced(string objectId)
        {
            for (int i = 0; i < _grants.Count; i++)
            {
                if (_grants[i].objectId == objectId)
                {
                    _grants[i].syncPending = false;
                    return true;
                }
            }
            return false;
        }

        public void Reset()
        {
            _grants.Clear();
            _granted.Clear();
            TotalPoints = 0;
        }
    }
}
