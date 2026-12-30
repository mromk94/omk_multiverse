using System.Collections.Generic;

namespace OMK.Hunt
{
    /// <summary>
    /// One hunt session: the object roster plus run statistics. Created by
    /// <see cref="HuntEngine.Begin"/> and discarded on End. Counts derive
    /// from the <see cref="TreasureStateManager"/> so they can never drift
    /// from the real states.
    /// </summary>
    public sealed class HuntSession
    {
        readonly TreasureStateManager _states;

        public HuntSession(string id, IReadOnlyList<HuntObject> objects, TreasureStateManager states)
        {
            Id = id;
            Objects = objects ?? new List<HuntObject>();
            _states = states;
        }

        public string Id { get; }
        public IReadOnlyList<HuntObject> Objects { get; }

        /// <summary>Seconds of Active time accumulated by the engine.</summary>
        public float ElapsedSeconds;

        public int TotalCount => Objects.Count;

        public int CollectedCount => CountInState(DiscoveryState.Collected);
        public int DiscoverableCount => CountInState(DiscoveryState.Discoverable);
        public int NearbyCount => CountInState(DiscoveryState.Nearby);

        /// <summary>Objects seen at least once (left Hidden at any point).</summary>
        public int FoundCount => TotalCount - CountInState(DiscoveryState.Hidden);

        public int CountInState(DiscoveryState state)
        {
            int count = 0;
            for (int i = 0; i < Objects.Count; i++)
            {
                if (_states.GetState(Objects[i]) == state)
                    count++;
            }
            return count;
        }
    }
}
