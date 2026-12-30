using System.Collections.Generic;
using UnityEngine;

namespace OMK.App.Story
{
    /// <summary>One mission inside a storyline — original game fiction.</summary>
    public struct StoryMission
    {
        public string Id;
        public string Name;
        public string Brief;
    }

    /// <summary>Oracle dialogue set for a storyline (short, natural lines).</summary>
    public struct OracleLines
    {
        public string Intro;     // storyline arrival / menu
        public string QuestHint; // "what to do next" narrator line
        public string Nearby;    // target in range
        public string Reveal;    // Discoverable
        public string Claim;     // ClaimPending
        public string Collect;   // Collected
        public string Hint;      // generic guidance
        public string Riddle;    // trickster/lore riddle line
        public string Complete;  // storyline finished
    }

    /// <summary>
    /// One independent cultural storyline. Everything a world needs is
    /// declared here — adding a ninth culture is a registry entry, not a
    /// rewrite. Fictional relics/characters are original fantasy inspired
    /// by documented traditions; sacred beings are never loot or enemies.
    /// </summary>
    public sealed class Storyline
    {
        public string Id;                 // "kirinyaga"
        public string Country;            // "Kenya"
        public string Tradition;          // documented tradition referenced
        public string DisplayName;        // "GUARDIANS OF KIRINYAGA"
        public string NarrativeTitle;     // "The Nine Paths"
        public string Description;
        public string Intro;              // narrative introduction
        public string Language;           // "en" — per-storyline config
        public Color Accent;              // sparing theme accent
        public string Motif;              // visual design notes
        public string AudioTheme;         // future audio mood id
        public StoryMission[] Missions;   // 4 per storyline
        public string[] RelicNames;       // the storyline's relic collection
        public string[] CharacterNames;   // collectible creature roster
        public OracleLines Oracle;
        public string[] Sources;          // cultural references used
        public Dictionary<string, string> RelicDisplayNames; // objectId → name
        public Dictionary<string, string> TermOverrides;     // optional
    }
}
