using System;
using System.Collections.Generic;

namespace OMK.Hunt
{
    /// <summary>
    /// Owns the <see cref="DiscoveryState"/> of every tracked
    /// <see cref="HuntObject"/> and enforces the legal transition graph:
    ///
    ///   — proximity states (HIDDEN / NEARBY / DISCOVERABLE) may be entered
    ///     from any non-terminal state, in either direction
    ///   — CLAIM_PENDING is entered only from DISCOVERABLE
    ///   — COLLECTED is entered only from CLAIM_PENDING and is terminal
    ///
    /// Components drive transitions through <see cref="TryTransition"/>;
    /// illegal transitions return false and leave the state untouched.
    /// </summary>
    public sealed class TreasureStateManager
    {
        readonly Dictionary<string, DiscoveryState> _states = new Dictionary<string, DiscoveryState>();

        /// <summary>(object, previousState, newState)</summary>
        public event Action<HuntObject, DiscoveryState, DiscoveryState> StateChanged;

        /// <summary>Starts tracking an object in <see cref="DiscoveryState.Hidden"/>. Re-tracking resets it.</summary>
        public void Track(HuntObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            _states[obj.Id] = DiscoveryState.Hidden;
        }

        /// <summary>Stops tracking an object (state is forgotten).</summary>
        public void Untrack(HuntObject obj)
        {
            if (obj != null)
                _states.Remove(obj.Id);
        }

        public void Clear() => _states.Clear();

        /// <summary>Current state; untracked objects report Hidden.</summary>
        public DiscoveryState GetState(HuntObject obj) =>
            obj != null && _states.TryGetValue(obj.Id, out DiscoveryState state)
                ? state
                : DiscoveryState.Hidden;

        /// <summary>True when the transition is allowed by the graph.</summary>
        public static bool CanTransition(DiscoveryState from, DiscoveryState to)
        {
            if (from == to || from == DiscoveryState.Collected)
                return false;

            switch (to)
            {
                case DiscoveryState.Hidden:
                case DiscoveryState.Nearby:
                case DiscoveryState.Discoverable:
                    // Proximity-driven: leaving a pending claim (player walked
                    // away) lands back on the implied proximity state.
                    return true;
                case DiscoveryState.ClaimPending:
                    return from == DiscoveryState.Discoverable;
                case DiscoveryState.Collected:
                    return from == DiscoveryState.ClaimPending;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Attempts a transition. Returns false (no state change, no event)
        /// when the graph forbids it or the object is untracked.
        /// </summary>
        public bool TryTransition(HuntObject obj, DiscoveryState to)
        {
            if (obj == null || !_states.TryGetValue(obj.Id, out DiscoveryState from))
                return false;
            if (!CanTransition(from, to))
                return false;

            _states[obj.Id] = to;
            StateChanged?.Invoke(obj, from, to);
            return true;
        }
    }
}
