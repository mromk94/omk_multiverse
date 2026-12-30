namespace OMK.Hunt
{
    /// <summary>
    /// Lifecycle of one hunt object relative to the player.
    ///
    ///   HIDDEN        — outside the search radius; not shown.
    ///   NEARBY        — inside the search radius; listed with distance and
    ///                   direction but not yet interactable.
    ///   DISCOVERABLE  — inside the discovery radius; the treasure is revealed
    ///                   and a collection can be started.
    ///   CLAIM_PENDING — a collection is in flight (claim timer running).
    ///   COLLECTED     — terminal; reward granted.
    ///
    /// Proximity drives transitions between the first three states in both
    /// directions; CLAIM_PENDING and COLLECTED are interaction-driven.
    /// </summary>
    public enum DiscoveryState
    {
        Hidden = 0,
        Nearby = 1,
        Discoverable = 2,
        ClaimPending = 3,
        Collected = 4
    }
}
