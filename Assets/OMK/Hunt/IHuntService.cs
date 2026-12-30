using System;
using System.Collections.Generic;
using OMK.Core;

namespace OMK.Hunt
{
    public enum HuntState
    {
        Idle = 0,
        Active = 1,
        Paused = 2
    }

    /// <summary>
    /// OMK Hunt gameplay service. Owns a <see cref="HuntEngine"/> and feeds it
    /// fused player state from <see cref="OMK.Spatial.ISpatialProvider"/> each
    /// tick — gameplay never touches GPS, compass or camera APIs directly.
    /// Consumers query <see cref="Views"/> for per-object distance, direction
    /// and state, and call <see cref="TryInteract"/> to collect.
    /// </summary>
    public interface IHuntService : IOMKService, IOMKTickable
    {
        HuntState State { get; }
        HuntSession Session { get; }

        /// <summary>Object roster of the active session (empty when Idle).</summary>
        IReadOnlyList<HuntObject> Objects { get; }

        /// <summary>Per-object read models from the latest evaluation pass.</summary>
        IReadOnlyList<HuntObjectView> Views { get; }

        HuntSettings Settings { get; }
        int TotalRewardPoints { get; }

        event Action<HuntState> StateChanged;
        event Action<HuntObject, DiscoveryState, DiscoveryState> ObjectStateChanged;
        event Action<HuntObject> ObjectRevealed;
        event Action<HuntObject> ObjectCollected;
        event Action<RewardGrant> RewardGranted;
        event Action<HuntObject> ClaimCancelled;

        void BeginHunt(IReadOnlyList<HuntObject> objects);

        /// <summary>
        /// Drops a deployable treasure into the live session, projected
        /// <paramref name="distanceMeters"/> out along <paramref name="bearingDeg"/>
        /// from the player's current position (pass heading for "ahead").
        /// Returns the spawned object, or null without an active session.
        /// Deploys fall back to the virtual training position / world anchor
        /// when no hardware fix exists, so practice always works.
        /// </summary>
        HuntObject DeployObject(string displayName, int rewardPoints, string tier, string lore,
            double bearingDeg, double distanceMeters);
        void PauseHunt();
        void ResumeHunt();
        void EndHunt();

        /// <summary>Interact with an object (reveal → collect). False when not DISCOVERABLE or accuracy gate fails.</summary>
        bool TryInteract(string objectId);
        bool CancelClaim(string objectId);

        /// <summary>Applies new thresholds live (local or remote source).</summary>
        void ApplySettings(HuntSettings settings);

        /// <summary>Parses and applies a remote settings JSON document; persists it for the next boot. False on malformed input.</summary>
        bool ApplyRemoteSettingsJson(string json);
    }
}
