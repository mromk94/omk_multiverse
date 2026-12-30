using OMK.Spatial;

namespace OMK.Hunt
{
    /// <summary>
    /// Proximity evaluation pass. Each call measures one object against the
    /// player's latest state and drives the proximity-driven transitions in
    /// <see cref="TreasureStateManager"/> (HIDDEN ⇄ NEARBY ⇄ DISCOVERABLE,
    /// including demoting a CLAIM_PENDING whose player walked out of range).
    /// Produces the <see cref="HuntObjectView"/> consumed by UI.
    /// Pure logic — no Unity lifecycle, no sensor access.
    /// </summary>
    public sealed class DiscoveryEngine
    {
        readonly TreasureStateManager _states;

        public DiscoveryEngine(TreasureStateManager states)
        {
            _states = states ?? throw new System.ArgumentNullException(nameof(states));
        }

        /// <summary>
        /// Measures distance/bearing for <paramref name="obj"/>, applies the
        /// implied proximity transition, and returns the resulting view.
        /// </summary>
        public HuntObjectView Evaluate(HuntObject obj, HuntPlayerState player, HuntSettings settings)
        {
            DiscoveryState state = _states.GetState(obj);

            if (!player.HasFix || !player.Position.IsValid)
            {
                return new HuntObjectView(
                    obj, state,
                    distanceMeters: double.NaN,
                    bearingDegrees: double.NaN,
                    relativeHeadingDegrees: 0f,
                    headingKnown: false,
                    claimProgress01: 0f);
            }

            double distance = ProximityCalculator.HaversineDistanceMeters(player.Position, obj.Position);
            double bearing = ProximityCalculator.BearingDegrees(player.Position, obj.Position);

            float radius = obj.DiscoveryRadiusMeters > 0f
                ? obj.DiscoveryRadiusMeters
                : settings.discoveryRadiusMeters;

            DiscoveryState implied =
                ProximityCalculator.IsWithinRadius(distance, radius) ? DiscoveryState.Discoverable :
                ProximityCalculator.IsWithinRadius(distance, settings.searchRadiusMeters) ? DiscoveryState.Nearby :
                DiscoveryState.Hidden;

            // A pending claim is not a proximity state: it survives while the
            // player stays inside the radius, and only leaving the radius
            // (implied Nearby/Hidden) demotes it.
            bool impliedIsClaimRetain =
                state == DiscoveryState.ClaimPending && implied == DiscoveryState.Discoverable;

            if (state != implied && state != DiscoveryState.Collected && !impliedIsClaimRetain)
            {
                _states.TryTransition(obj, implied);
                state = _states.GetState(obj);
            }

            float relative = 0f;
            bool headingKnown = player.HeadingValid;
            if (headingKnown)
                relative = ProximityCalculator.RelativeHeadingDegrees((float)bearing, player.HeadingDegrees);

            return new HuntObjectView(
                obj, state, distance, bearing, relative, headingKnown, 0f);
        }
    }
}
