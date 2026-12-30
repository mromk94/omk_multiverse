using System.Collections.Generic;

namespace OMK.App.Story
{
    /// <summary>
    /// User-facing terminology registry. Internal identifiers, class
    /// names, relic IDs and API contracts NEVER change — this maps only
    /// what the player reads. Defaults apply everywhere; a storyline may
    /// override any term with culturally appropriate wording.
    ///
    ///   Signal → Trace    Sigil → Relic        Deploy → RELEASE
    ///   Collect → CLAIM   Mission → Quest      Hunt Radar → SPIRIT RADAR
    /// </summary>
    public static class Terminology
    {
        static readonly Dictionary<string, string> Base = new Dictionary<string, string>
        {
            // Core nouns
            { "signal",        "Trace" },
            { "signals",       "Traces" },
            { "sigil",         "Relic" },
            { "sigils",        "Relics" },
            { "unknownSignal", "UNKNOWN TRACE" },
            { "noSignals",     "NO TRACES" },
            { "signalsInRange","TRACES IN RANGE" },
            { "noSignalsSector","NO TRACES IN SECTOR" },
            { "signalAcquired","TRACE ACQUIRED" },
            { "signalTicker",  "TRACE" },
            { "everySignal",   "EVERY TRACE IN YOUR SECTOR" },
            { "claimTheSignal","LIVE CAMERA — CLAIM THE TRACE" },
            { "pushSignals",   "push traces" },

            // Named practice relics (display-only; ids unchanged)
            { "trainingSigil", "Training Relic" },
            { "echoCache",     "Heritage Cache" },
            { "wispHoard",     "Spirit Trove" },
            { "signalDecoy",   "Trace Decoy" },

            // Verbs / state
            { "deploy",        "RELEASE" },
            { "deployed",      "RELEASED" },
            { "collect",       "CLAIM" },
            { "collected",     "CLAIMED" },
            { "mission",       "Quest" },

            // Navigation
            { "huntRadar",     "SPIRIT RADAR" },
            { "enterHunt",     "ENTER HUNT" },
        };

        /// <summary>Default terminology (storyline-agnostic).</summary>
        public static string T(string key)
        {
            string v;
            return Base.TryGetValue(key, out v) ? v : key;
        }

        /// <summary>Storyline-aware term — a storyline may override any key.</summary>
        public static string T(Storyline s, string key)
        {
            if (s != null)
            {
                string v;
                if (s.TermOverrides != null && s.TermOverrides.TryGetValue(key, out v))
                    return v;
            }
            return T(key);
        }
    }
}
