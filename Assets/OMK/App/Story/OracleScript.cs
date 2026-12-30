using OMK.Hunt;

namespace OMK.App.Story
{
    /// <summary>
    /// The Oracle as a dynamic story narrator. Each call takes the
    /// active storyline's voice; anything a storyline doesn't override
    /// falls through to the existing generic OMKVoice lines — so screens
    /// keep working even with no storyline selected.
    /// </summary>
    public static class OracleScript
    {
        /// <summary>Menu narrator — storyline intro until collection completes.</summary>
        public static string Menu(int collected, int total, Storyline s)
        {
            if (s == null) return OMKVoice.Menu(collected, total);
            if (collected <= 0) return s.Oracle.Intro;
            if (collected >= total) return s.Oracle.Complete;
            return s.Oracle.QuestHint;
        }

        /// <summary>World-discovery narrator.</summary>
        public static string Discovery(int inRange, Storyline s)
        {
            if (s == null) return OMKVoice.Discovery(inRange);
            return inRange <= 0 ? s.Oracle.Hint : s.Oracle.QuestHint;
        }

        /// <summary>Radar narrator.</summary>
        public static string Radar(int inRange, Storyline s)
        {
            if (s == null) return OMKVoice.Radar(inRange);
            return inRange <= 0 ? s.Oracle.Riddle : s.Oracle.Nearby;
        }

        /// <summary>Camera-hunt narrator, driven by discovery state.</summary>
        public static string CameraHunt(DiscoveryState? state, Storyline s)
        {
            if (s == null) return OMKVoice.CameraHunt(state);
            switch (state)
            {
                case DiscoveryState.Nearby:       return s.Oracle.Nearby;
                case DiscoveryState.Discoverable: return s.Oracle.Reveal;
                case DiscoveryState.ClaimPending: return s.Oracle.Claim;
                case DiscoveryState.Collected:    return s.Oracle.Collect;
                default:                          return s.Oracle.Hint;
            }
        }

        /// <summary>Wisp barks stay short and universal.</summary>
        public static string Bark(DiscoveryState? state) => OMKVoice.Bark(state);

        /// <summary>Inventory narrator.</summary>
        public static string Inventory(int collected, int total, Storyline s)
        {
            if (s == null) return OMKVoice.Inventory(collected, total);
            if (collected >= total && total > 0) return s.Oracle.Complete;
            return collected <= 0 ? s.Oracle.Intro : s.Oracle.QuestHint;
        }
    }
}
