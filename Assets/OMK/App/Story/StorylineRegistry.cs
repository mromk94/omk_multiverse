using System.Collections.Generic;
using OMK.Hunt;
using UnityEngine;

namespace OMK.App.Story
{
    /// <summary>
    /// Modular registry of OMK Multiverse's African cultural storylines.
    /// Each world is a self-contained Storyline record — new cultures are
    /// added here, not by rewriting the game.
    ///
    /// Content rules (enforced in every entry):
    ///  - Relics, missions and creatures are ORIGINAL fantasy inspired by
    ///    documented traditions — never actual sacred objects, ritual
    ///    implements, or deities presented as loot/enemies.
    ///  - Distinct traditions stay distinct (e.g. Kikuyu ≠ Kebra Nagast;
    ///    Shona ≠ Tonga — Nyami Nyami is Tonga river folklore).
    ///  - Where sources disagree, the variation is recorded in Sources —
    ///    no invented "definitive" versions.
    /// </summary>
    public static class StorylineRegistry
    {
        public const string DefaultId = "kirinyaga";

        // ── A. Nigeria — Lost Kingdoms of Ilé-Ifẹ̀ ──────────────────

        public static readonly Storyline Ife = new Storyline
        {
            Id = "ife",
            Country = "Nigeria",
            Tradition = "Yoruba history — Ilé-Ifẹ̀, Odùduwà traditions; Ògún, Ọ̀ṣun and Ifá as cultural references (never as loot or enemies)",
            DisplayName = "LOST KINGDOMS OF ILÉ-IFẸ̀",
            NarrativeTitle = "The Seven Lost Ire Relics",
            Description = "Seven blessing-shards scattered across the old kingdom. A surveyor-spirit asks you to bring the ire home.",
            Intro = "Ilé-Ifẹ̀ remembers everything the bronze forgot. Seven blessings were cast into the forest — the smith-spirit asks that you carry them home.",
            Language = "en",
            Accent = new Color(0.72f, 0.45f, 0.20f), // bronze
            Motif = "Cast-bronze surfaces, Ifẹ̀ head geometry, forest understory, river light; refined metalwork — never mud-hut cliché.",
            AudioTheme = "bronze_bell_forest",
            Quests = new[]
            {
                new StorylineQuest { Id = "ife-q1", StorylineId = "ife", Title = "The Iron Trail",
                    Description = "Follow the smith's cold embers to the first blessing-shard.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the nearest relic", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "ife-q2", StorylineId = "ife", Title = "The River's Memory",
                    Description = "Read the current where it bends — the river keeps what it carried.", Type = QuestType.Collection, Xp = 40, UnlockedBy = "ife-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the river relic", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-baobab", Required = 1 },
                    } },
                new StorylineQuest { Id = "ife-q3", StorylineId = "ife", Title = "The Diviner's Puzzle",
                    Description = "Sixteen patterns, one answer. Choose where the palm nuts fall.", Type = QuestType.Puzzle, Xp = 60, UnlockedBy = "ife-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Walk the diviner’s circuit", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 300 },
                        new QuestObjective { Id = "o2", Label = "Claim the diviner’s relic", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-savanna", Required = 1 },
                    } },
                new StorylineQuest { Id = "ife-q4", StorylineId = "ife", Title = "The Lost Courtyard",
                    Description = "The last blessing sits where kings once stood. Walk the court clockwise.", Type = QuestType.Expedition, Xp = 100, UnlockedBy = "ife-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Find the courtyard gate", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-keystone", Required = 1 },
                        new QuestObjective { Id = "o2", Label = "Claim the courtyard relic", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "Ire of the Smith", "Ire of the River", "Ire of the Diviner", "Ire of the Courtyard", "Ire of the First King", "Ire of the Forest", "Ire of the Ancestors' Road" },
            RelicDisplayNames = NairobiMap("Ire of the Smith", "Ire of the River", "Ire of the Diviner", "Ire of the Courtyard", "Ire of the First King"),
            CharacterNames = new[] { "Ember Pup", "Bronze Calf", "River Scale" },
            Oracle = new OracleLines
            {
                Intro     = "The kingdom's blessings scattered like seed. You are the hand that gathers.",
                QuestHint = "Iron first — the smith marked the trail in cold embers.",
                Nearby    = "Bronze hums under the soil. Slow now.",
                Reveal    = "An ire unsealed — the old kingdom nods.",
                Claim     = "Hold. Blessings don't like to be rushed.",
                Collect   = "One blessing home. The smith's forge glows warmer.",
                Hint      = "The forest keeps what the city lost — look under old shade.",
                Riddle    = "What is cast once, lost twice, and found by the patient?",
                Complete  = "Seven blessings home. Ilé-Ifẹ̀ keeps your name in bronze now.",
            },
            Sources = new[]
            {
                "https://ich.unesco.org/en/RL/ifa-divination-system-00146",
                "Yoruba art & Ilé-Ifẹ̀ bronze tradition — museum literature",
            },
        };

        // ── B. Ghana — The Ananse Chronicles ────────────────────────

        public static readonly Storyline Ananse = new Storyline
        {
            Id = "ananse",
            Country = "Ghana",
            Tradition = "Akan storytelling — Kwaku Ananse, Anansesɛm; Ashanti heritage",
            DisplayName = "THE ANANSE CHRONICLES",
            NarrativeTitle = "The Broken Web",
            Description = "The spider's web of stories snapped in a storm. Re-thread it strand by strand.",
            Intro = "A storm tore Ananse's web of stories into seven threads. The old spider laughs — he says only a clever hunter can hold a thread of wind.",
            Language = "en",
            Accent = new Color(0.85f, 0.65f, 0.15f), // gold
            Motif = "Web-radial navigation lines, kente-influenced geometry, warm gold on charcoal.",
            AudioTheme = "kora_web",
            Quests = new[]
            {
                new StorylineQuest { Id = "ananse-q1", StorylineId = "ananse", Title = "The Spider's Riddle",
                    Description = "Answer sideways, not straight — the first thread tests your wit.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the first thread", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "ananse-q2", StorylineId = "ananse", Title = "The Seven Threads",
                    Description = "Each strand hums a different story. Follow the one that lies.", Type = QuestType.Collection, Xp = 40, UnlockedBy = "ananse-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim any two threads", Kind = ObjectiveKind.CollectAny, TargetId = null, Required = 2 },
                    } },
                new StorylineQuest { Id = "ananse-q3", StorylineId = "ananse", Title = "The Wisdom Heist",
                    Description = "Stories were once kept in a jar. Prove you can hold one without breaking it.", Type = QuestType.Expedition, Xp = 60, UnlockedBy = "ananse-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Follow the thread 400 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 400 },
                        new QuestObjective { Id = "o2", Label = "Claim the hidden thread", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-uhuru", Required = 1 },
                    } },
                new StorylineQuest { Id = "ananse-q4", StorylineId = "ananse", Title = "The Golden Legacy",
                    Description = "The final thread is gold — and it asks why gold was ever wanted.", Type = QuestType.Collection, Xp = 100, UnlockedBy = "ananse-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the golden thread", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "First Thread", "River Thread", "Hill Thread", "Market Thread", "Moon Thread", "Jest Thread", "Golden Thread" },
            RelicDisplayNames = NairobiMap("First Thread", "River Thread", "Hill Thread", "Market Thread", "Moon Thread"),
            // Per-storyline terminology: in the Ananse world a trace is a
            // thread of the broken web — culturally-appropriate override.
            TermOverrides = new Dictionary<string, string>
            {
                { "signal",        "Thread" },
                { "signals",       "Threads" },
                { "unknownSignal", "UNSPUN THREAD" },
                { "noSignals",     "NO THREADS" },
                { "signalsInRange","THREADS IN RANGE" },
                { "noSignalsSector","NO THREADS IN SECTOR" },
                { "signalTicker",  "THREAD" },
                { "signalAcquired","THREAD FOUND" },
            },
            CharacterNames = new[] { "Web Sprite", "Amber Beetle", "Tale Mouse" },
            Oracle = new OracleLines
            {
                Intro     = "Every story Ananse ever stole is tangled in the grass. Unspin them.",
                QuestHint = "The spider rewards the indirect step.",
                Nearby    = "A thread trembles — you are close to the strand.",
                Reveal    = "The web caught you catching it. Take the thread.",
                Claim     = "Careful — a story squirms when grabbed.",
                Collect   = "A thread re-strung. The web learns your name.",
                Hint      = "If the trail lies straight, the answer lies sideways.",
                Riddle    = "I am woven without a loom, carried without hands. What am I?",
                Complete  = "The web holds again — and now it tells your story too.",
            },
            Sources = new[]
            {
                "https://www.explore-vc.org/en/objects/ananse.html",
                "Anansesɛm — Akan oral storytelling corpus",
            },
        };

        // ── C. Egypt — Guardians of Kemet ────────────────────────────

        public static readonly Storyline Kemet = new Storyline
        {
            Id = "kemet",
            Country = "Egypt",
            Tradition = "Ancient Egyptian history and mythology — Ra, Horus, Isis, Osiris, Ma'at as documented cultural references",
            DisplayName = "GUARDIANS OF KEMET",
            NarrativeTitle = "The Scattered Sun",
            Description = "The sun's light was divided into seven embers at dusk. Sail the map of stars to gather them before night deepens.",
            Intro = "At dusk the solar barque broke its light into seven embers and scattered them across the black land. The horizon waits for someone to carry them back.",
            Language = "en",
            Accent = new Color(0.90f, 0.70f, 0.25f), // solar gold
            Motif = "Stone mass and shadow, desert gradient, star-chart navigation, solar disc geometry.",
            AudioTheme = "desert_wind_string",
            Quests = new[]
            {
                new StorylineQuest { Id = "kemet-q1", StorylineId = "kemet", Title = "The Eye of the Falcon",
                    Description = "Watch the dunes from height — the first ember hides in plain sight.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the first ember", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "kemet-q2", StorylineId = "kemet", Title = "The Lost Solar Chamber",
                    Description = "Align the light where two shadows meet at noon.", Type = QuestType.Collection, Xp = 40, UnlockedBy = "kemet-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the chamber ember", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-savanna", Required = 1 },
                    } },
                new StorylineQuest { Id = "kemet-q3", StorylineId = "kemet", Title = "The Weight of Truth",
                    Description = "A feather and a heart. Walk as if weighed.", Type = QuestType.Expedition, Xp = 60, UnlockedBy = "kemet-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Walk the weighing path", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 450 },
                        new QuestObjective { Id = "o2", Label = "Claim the true ember", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-uhuru", Required = 1 },
                    } },
                new StorylineQuest { Id = "kemet-q4", StorylineId = "kemet", Title = "The River of Eternity",
                    Description = "Follow the green vein of the river until it forgets the sea.", Type = QuestType.Collection, Xp = 100, UnlockedBy = "kemet-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the eternal ember", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "Ember of the East", "Ember of the Field", "Ember of the Two Lands", "Ember of the Horizon", "Ember of the River", "Ember of the Night Watch", "Ember of Noon" },
            RelicDisplayNames = NairobiMap("Ember of the East", "Ember of the Field", "Ember of the Two Lands", "Ember of the Horizon", "Ember of the River"),
            CharacterNames = new[] { "Scarab Ember", "Dune Kit", "Reed Kite" },
            Oracle = new OracleLines
            {
                Intro     = "Seven embers, one dusk. The sun lends you its map.",
                QuestHint = "Begin where light first touches the stone.",
                Nearby    = "The sand glows faintly. Ember-close.",
                Reveal    = "An ember of the sun — it burns without heat.",
                Claim     = "Steady. The sun weighs every hand that takes.",
                Collect   = "An ember sails home. The barque leans brighter.",
                Hint      = "The stars remember where daylight hides.",
                Riddle    = "I cross the sky daily, yet leave no footprints. Who am I?",
                Complete  = "The sun is whole again. Night passes over you like water.",
            },
            Sources = new[]
            {
                "https://egyptianmuseumcairo.eg/artefacts/statuette-of-osiris/",
                "Egyptian solar mythology — documented sources",
            },
        };

        // ── D. Morocco — Atlas of Forgotten Stories ─────────────────

        public static readonly Storyline Atlas = new Storyline
        {
            Id = "atlas",
            Country = "Morocco",
            Tradition = "Amazigh (Tamazgha) oral traditions, Tifinagh script, Atlas Mountains storytelling heritage",
            DisplayName = "ATLAS OF FORGOTTEN STORIES",
            NarrativeTitle = "The Seven Atlas Keys",
            Description = "Seven keys sleep along the caravan trails. Each opens a chamber where a story was locked for safekeeping.",
            Intro = "The mountain keeps seven keys, and each key keeps a story older than the road. The last caravan told them all — then forgot where it left them.",
            Language = "en",
            Accent = new Color(0.60f, 0.40f, 0.85f), // amethyst
            Motif = "Amazigh geometric zigzag/diamond motifs, indigo-and-earth palette, pass silhouette, star-desert sky.",
            AudioTheme = "atlas_flute_drum",
            Quests = new[]
            {
                new StorylineQuest { Id = "atlas-q1", StorylineId = "atlas", Title = "The Tifinagh Cipher",
                    Description = "Three letters, one sign. Read the rock where the trail splits.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the first key", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "atlas-q2", StorylineId = "atlas", Title = "The Atlas Passage",
                    Description = "The pass only opens for those who climb without looking back.", Type = QuestType.Distance, Xp = 40, UnlockedBy = "atlas-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Walk the passage 500 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 500 },
                    } },
                new StorylineQuest { Id = "atlas-q3", StorylineId = "atlas", Title = "The Desert Lantern",
                    Description = "A light that was never lit still marks the way at dusk.", Type = QuestType.Collection, Xp = 60, UnlockedBy = "atlas-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the lantern key", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-uhuru", Required = 1 },
                    } },
                new StorylineQuest { Id = "atlas-q4", StorylineId = "atlas", Title = "The Seven Caravan Trails",
                    Description = "Walk where seven routes braided once — the last key waits there.", Type = QuestType.Expedition, Xp = 100, UnlockedBy = "atlas-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim three caravan keys", Kind = ObjectiveKind.CollectAny, TargetId = null, Required = 3 },
                    } },
            },
            RelicNames = new[] { "Key of the First Pass", "Key of the Wells", "Key of the Salt Road", "Key of the Red Rock", "Key of the Night Camp", "Key of the North Wind", "Key of the Story Chamber" },
            RelicDisplayNames = NairobiMap("Key of the First Pass", "Key of the Wells", "Key of the Salt Road", "Key of the Red Rock", "Key of the Night Camp"),
            CharacterNames = new[] { "Fennec Shade", "Rock Gecko", "Caravan Wren" },
            Oracle = new OracleLines
            {
                Intro     = "The mountain doesn't hand out keys. It lets the worthy find them.",
                QuestHint = "Read the marks before you walk the trail.",
                Nearby    = "Stone remembers footsteps. Yours echo the last caravan's.",
                Reveal    = "A key from the rock itself — take it, and listen.",
                Claim     = "The mountain is patient. Match it.",
                Collect   = "A key turns somewhere dark — a story unlocks.",
                Hint      = "Where the trail braids, the story hides.",
                Riddle    = "I have teeth but never bite; I open what was never shut. What am I?",
                Complete  = "All chambers open. The Atlas tells its stories to the wind again.",
            },
            Sources = new[]
            {
                "https://mucem.org/en/expositions/amazigh-cycles-parures-motifs-cycles-ornaments/",
                "Amazigh/Tifinagh documented heritage",
            },
        };

        // ── E. Ethiopia — Legacy of Makeda ───────────────────────────

        public static readonly Storyline Makeda = new Storyline
        {
            Id = "makeda",
            Country = "Ethiopia",
            Tradition = "Kebra Nagast, Queen Makeda, Aksumite history, Ge'ez manuscript tradition — Oromo storyline kept as a separate world by design",
            DisplayName = "LEGACY OF MAKEDA",
            NarrativeTitle = "The Crown of Seven Stars",
            Description = "The queen's star-crown lost its seven lights on the long road south. Trace the old caravan sky to restore it.",
            Intro = "On the night road south, the crown shed seven stars into the highlands. The queen's ledger names you their seeker.",
            Language = "en",
            Accent = new Color(0.30f, 0.65f, 0.85f), // highland blue
            Motif = "Aksumite stela geometry, parchment-and-ink manuscript texture, highland sky, seven-star chart.",
            AudioTheme = "masinqo_highland",
            Quests = new[]
            {
                new StorylineQuest { Id = "makeda-q1", StorylineId = "makeda", Title = "The Queen's Missing Seal",
                    Description = "A ring-mark in the dust — begin where the road meets stone.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the seal star", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "makeda-q2", StorylineId = "makeda", Title = "The Aksumite Star Map",
                    Description = "Seven points on stone mirror seven lights in the grass.", Type = QuestType.Collection, Xp = 40, UnlockedBy = "makeda-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the mapped star", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-savanna", Required = 1 },
                    } },
                new StorylineQuest { Id = "makeda-q3", StorylineId = "makeda", Title = "The Ge'ez Manuscript",
                    Description = "A page was copied so carefully it forgot it was a map.", Type = QuestType.Expedition, Xp = 60, UnlockedBy = "makeda-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Follow the ink road 400 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 400 },
                        new QuestObjective { Id = "o2", Label = "Claim the manuscript star", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-uhuru", Required = 1 },
                    } },
                new StorylineQuest { Id = "makeda-q4", StorylineId = "makeda", Title = "The Highland Passage",
                    Description = "Above the clouds the road narrows to a single star.", Type = QuestType.Collection, Xp = 100, UnlockedBy = "makeda-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the crown star", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "First Star of the Road", "Star of the Wells", "Star of the Gate", "Star of the Ink Road", "Star of the Highland", "Star of the Return", "Crown Star" },
            RelicDisplayNames = NairobiMap("First Star of the Road", "Star of the Wells", "Star of the Gate", "Star of the Ink Road", "Star of the Highland"),
            CharacterNames = new[] { "Manuscript Moth", "Stela Sprite", "Highland Bee" },
            Oracle = new OracleLines
            {
                Intro     = "A crown without stars is only metal. Go find its lights.",
                QuestHint = "The road south kept a ledger — read the ground.",
                Nearby    = "A star sleeps under the dust here.",
                Reveal    = "Starlight in hand — the crown stirs.",
                Claim     = "The queen counted twice. So do we.",
                Collect   = "A star re-seated. The road shines a little straighter.",
                Hint      = "Seven lights below mirror seven above.",
                Riddle    = "What was carried a thousand miles and weighed nothing?",
                Complete  = "The crown burns with seven stars. The road remembers your footsteps in gold.",
            },
            Sources = new[]
            {
                "https://en.wikisource.org/wiki/Kebra_Nagast",
                "Aksumite archaeology — documented sources",
            },
        };

        // ── F. Kenya — Guardians of Kirinyaga ───────────────────────

        public static readonly Storyline Kirinyaga = new Storyline
        {
            Id = "kirinyaga",
            Country = "Kenya",
            Tradition = "Kikuyu oral tradition — Gikuyu, Mumbi, the nine clans, the mũgumo fig, Mount Kenya (Kirinyaga)",
            DisplayName = "GUARDIANS OF KIRINYAGA",
            NarrativeTitle = "The Nine Paths",
            Description = "Nine clan-paths once climbed the white mountain. Their markers sleep in the tall grass — walk them back to memory.",
            Intro = "At the mountain's feet, nine paths once braided upward like rivers of feet. The grass swallowed the trail-markers. The highlands ask you to walk them awake.",
            Language = "en",
            Accent = new Color(0.35f, 0.70f, 0.40f), // highland green
            Motif = "Highland forest, nine-path braid motif, fig-leaf geometry, wildlife silhouettes, mist levels.",
            AudioTheme = "highland_bird_drum",
            Quests = new[]
            {
                new StorylineQuest { Id = "kirinyaga-q1", StorylineId = "kirinyaga", Title = "The First Path",
                    Description = "Gikuyu's first footprint — the trail still faces the mountain.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the first pathstone", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "kirinyaga-q2", StorylineId = "kirinyaga", Title = "The Mugumo Tree",
                    Description = "Under the oldest fig the clans left their marks — count them.", Type = QuestType.Collection, Xp = 40, UnlockedBy = "kirinyaga-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the root-sign", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-baobab", Required = 1 },
                    } },
                new StorylineQuest { Id = "kirinyaga-q3", StorylineId = "kirinyaga", Title = "The Nine Clans",
                    Description = "Nine marks, nine paths. Miss one and the trail forgets you.", Type = QuestType.Expedition, Xp = 60, UnlockedBy = "kirinyaga-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Walk the clan paths 500 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 500 },
                        new QuestObjective { Id = "o2", Label = "Claim two clan relics", Kind = ObjectiveKind.CollectAny, TargetId = null, Required = 2 },
                    } },
                new StorylineQuest { Id = "kirinyaga-q4", StorylineId = "kirinyaga", Title = "The Summit of Kirinyaga",
                    Description = "Where the paths finally meet — the mountain holds the last marker.", Type = QuestType.Collection, Xp = 100, UnlockedBy = "kirinyaga-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the summit stone", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "Pathstone of the First Walk", "Mugumo Root-Sign", "Clan Ember", "Highland Water-Stone", "Forest Drum-Shell", "Nine-Paths Marker", "Summit Stone" },
            CharacterNames = new[] { "Colobus Kit", "Firefinch", "Mist Dik-dik" },
            // The live Nairobi world — engine ids map to storyline names
            // without touching HuntObject.Id, rewards or state.
            RelicDisplayNames = new Dictionary<string, string>
            {
                { "treasure-acacia",   "Pathstone of the First Walk" },
                { "treasure-baobab",   "Mugumo Root-Sign" },
                { "treasure-savanna",  "Savanna Star-Stone" },
                { "treasure-uhuru",    "Ember of the Nine Paths" },
                { "treasure-keystone", "Kirinyaga Keystone" },
            },
            Oracle = new OracleLines
            {
                Intro     = "Nine paths, one mountain. Your feet already know the first.",
                QuestHint = "The mũgumo tree is patient — ask the oldest root.",
                Nearby    = "The grass leans. Something under it remembers the path.",
                Reveal    = "A trail-marker stirs — the mountain acknowledges you.",
                Claim     = "The mountain is in no hurry. Neither are you.",
                Collect   = "A path marked. The highlands fold it back into memory.",
                Hint      = "Walk as the clans did — toward the white peak, never away.",
                Riddle    = "Nine rivers run uphill. What mountain do they feed?",
                Complete  = "All nine paths walked awake. Kirinyaga keeps your name in the mist.",
            },
            Sources = new[]
            {
                "https://artsandculture.google.com/story/the-kikuyu-creation-story-national-museums-of-kenya/oQVx2wBiHdvOhw",
                "Kikuyu oral tradition — documented sources",
            },
        };

        // ── G. South Africa — The Trickster's Trail ─────────────────

        public static readonly Storyline Trickster = new Storyline
        {
            Id = "trickster",
            Country = "South Africa",
            Tradition = "Zulu/Nguni storytelling — uHlakanyana the trickster; San traditions documented separately",
            DisplayName = "THE TRICKSTER'S TRAIL",
            NarrativeTitle = "The Hidden Path",
            Description = "uHlakanyana hid the trail itself this time. Out-jest the trickster — follow footprints that refuse to be followed.",
            Intro = "The small clever one moved the path while nobody watched. Now the trail only exists where nobody looks for it — that's your kind of problem.",
            Language = "en",
            Accent = new Color(0.85f, 0.45f, 0.30f), // savanna rust
            Motif = "Savanna and rock-shelter palettes, footprint-trail motif, dry-grass gold, sandstone forms.",
            AudioTheme = "savanna_clicks_marimba",
            Quests = new[]
            {
                new StorylineQuest { Id = "trickster-q1", StorylineId = "trickster", Title = "The Mongoose's Challenge",
                    Description = "Something small out-thought the lions. Find what it left.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the first footprint", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "trickster-q2", StorylineId = "trickster", Title = "The Hidden Footprints",
                    Description = "Tracks that end mid-rock — the trick only shows once.", Type = QuestType.Distance, Xp = 40, UnlockedBy = "trickster-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Follow the prints 600 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 600 },
                    } },
                new StorylineQuest { Id = "trickster-q3", StorylineId = "trickster", Title = "The River Crossing",
                    Description = "Cross where the water lies about its depth.", Type = QuestType.Collection, Xp = 60, UnlockedBy = "trickster-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the river mark", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-savanna", Required = 1 },
                    } },
                new StorylineQuest { Id = "trickster-q4", StorylineId = "trickster", Title = "The Trickster's Last Riddle",
                    Description = "He keeps one riddle for the hunter who followed everything.", Type = QuestType.Expedition, Xp = 100, UnlockedBy = "trickster-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reach the last mark", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-keystone", Required = 1 },
                        new QuestObjective { Id = "o2", Label = "Claim the last mark", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "First Footprint", "Rock-Shelter Sign", "River-Stone Jest", "Dust-Trail Mark", "Mongoose's Prize", "Hidden Path Mark" },
            RelicDisplayNames = NairobiMap("First Footprint", "Rock-Shelter Sign", "River-Stone Jest", "Dust-Trail Mark", "Mongoose's Prize"),
            CharacterNames = new[] { "Meerkat Scout", "Dassie", "Sunbird Wisp" },
            Oracle = new OracleLines
            {
                Intro     = "The trail was hidden by someone who laughs at straight lines.",
                QuestHint = "Never chase the footprints — let them come to you.",
                Nearby    = "The grass giggles. The trickster was here first.",
                Reveal    = "Found the hiding place — he's already gone, that's the point.",
                Claim     = "Slow hands. Trick things slip.",
                Collect   = "He lets you keep it — he wanted to be followed, not caught.",
                Hint      = "When the trail lies, walk the opposite of obvious.",
                Riddle    = "The smaller I am, the more lions I outsmart. Who am I?",
                Complete  = "The trail reappeared — it was never lost, only entertained.",
            },
            Sources = new[]
            {
                "https://researchspace.ukzn.ac.za/items/9d40d662-e363-44b2-bdb4-11dc387e8625",
                "Nguni trickster cycle (uHlakanyana) — documented sources",
            },
        };

        // ── H. Zimbabwe — The Lost City of Stone ────────────────────

        public static readonly Storyline Zimbabwe = new Storyline
        {
            Id = "zimbabwe",
            Country = "Zimbabwe",
            Tradition = "Great Zimbabwe, Shona heritage, Zimbabwe Birds; Tonga river folklore kept distinct (Nyami Nyami is Tonga — never re-labelled)",
            DisplayName = "THE LOST CITY OF STONE",
            NarrativeTitle = "The Stone Memory",
            Description = "The great walls hold memory in fitted stone. Seven stones were moved — return them and the city speaks again.",
            Intro = "The walls were built without mortar and remember without words. Seven remembering-stones wandered from the courtyards. The city asks for them back.",
            Language = "en",
            Accent = new Color(0.55f, 0.55f, 0.60f), // granite
            Motif = "Coursed-stone geometry, chevron wall motif, granite boulder stacks, dry-gold grass, soapstone bird silhouette.",
            AudioTheme = "mbira_stone",
            Quests = new[]
            {
                new StorylineQuest { Id = "zimbabwe-q1", StorylineId = "zimbabwe", Title = "The Zimbabwe Bird",
                    Description = "The stone bird watches the east — begin under its gaze.", Type = QuestType.Discovery, Xp = 25,
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reveal the bird-gate stone", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-acacia", Required = 1 },
                    } },
                new StorylineQuest { Id = "zimbabwe-q2", StorylineId = "zimbabwe", Title = "The Silent Walls",
                    Description = "Passage the corridors without waking the dust.", Type = QuestType.Distance, Xp = 40, UnlockedBy = "zimbabwe-q1",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Walk the walls 450 m", Kind = ObjectiveKind.TravelMeters, TargetId = null, Required = 450 },
                    } },
                new StorylineQuest { Id = "zimbabwe-q3", StorylineId = "zimbabwe", Title = "The River Guardian",
                    Description = "The river crossing is guarded by an old river-folk tale — listen, don't claim.", Type = QuestType.Collection, Xp = 60, UnlockedBy = "zimbabwe-q2",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Claim the river-bend stone", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-uhuru", Required = 1 },
                    } },
                new StorylineQuest { Id = "zimbabwe-q4", StorylineId = "zimbabwe", Title = "The Lost Stone Passage",
                    Description = "A gap in the wall where a stone was carried away — close it.", Type = QuestType.Expedition, Xp = 100, UnlockedBy = "zimbabwe-q3",
                    Objectives = new[]
                    {
                        new QuestObjective { Id = "o1", Label = "Reach the passage stone", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-keystone", Required = 1 },
                        new QuestObjective { Id = "o2", Label = "Claim the passage stone", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-keystone", Required = 1 },
                    } },
            },
            RelicNames = new[] { "Chevron Stone", "Courtyard Marker", "Wall-Fit Stone", "Bird-Gate Stone", "Hill-Complex Stone", "River-Bend Stone", "Great Enclosure Stone" },
            RelicDisplayNames = NairobiMap("Chevron Stone", "Courtyard Marker", "Wall-Fit Stone", "Bird-Gate Stone", "Hill-Complex Stone"),
            CharacterNames = new[] { "Stone Agama", "Granite Hopper", "River Otter Shade" },
            Oracle = new OracleLines
            {
                Intro     = "Stone remembers longer than song. The walls ask you to listen.",
                QuestHint = "Where stones fit without mortar, memory needs no words.",
                Nearby    = "The granite hums faintly — a remembering-stone lies close.",
                Reveal    = "A stone turns in your palm — it knows the way home.",
                Claim     = "The wall waited seven centuries. Wait seven more seconds.",
                Collect   = "Stone reseated. Somewhere a wall closes its hand.",
                Hint      = "The bird looks east. Start where the light does.",
                Riddle    = "Built with no glue, it has stood seven hundred years. What holds it?",
                Complete  = "The city's memory is whole. The walls say your name in fitted stone.",
            },
            Sources = new[]
            {
                "https://whc.unesco.org/en/list/364",
                "Great Zimbabwe archaeology; Tonga river folklore documented separately",
            },
        };

        public static readonly Storyline[] All =
        {
            Ife, Ananse, Kemet, Atlas, Makeda, Kirinyaga, Trickster, Zimbabwe
        };

        // ── Lookup ──────────────────────────────────────────────────

        static Dictionary<string, Storyline> _byId;

        public static Storyline Get(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, Storyline>(All.Length);
                foreach (var s in All) _byId[s.Id] = s;
            }
            Storyline s2;
            return _byId.TryGetValue(id ?? "", out s2) ? s2 : null;
        }

        /// <summary>The player's active storyline (persisted; defaults to Kirinyaga — the Nairobi world).</summary>
        public static Storyline Current => Get(PlayerProfile.StorylineId) ?? Kirinyaga;

        /// <summary>
        /// Storyline display name for a hunt object, or null when the
        /// active storyline doesn't claim this id — callers fall back to
        /// the engine's DisplayName. IDs, rewards and state never change.
        /// </summary>
        public static string RelicName(HuntObject o, Storyline s)
        {
            if (o == null || s == null || s.RelicDisplayNames == null) return null;
            string n;
            return s.RelicDisplayNames.TryGetValue(o.Id, out n) ? n : null;
        }

        /// <summary>Display name honoring storyline overrides; never null.</summary>
        public static string DisplayName(HuntObject o, Storyline s)
        {
            return RelicName(o, s) ?? (o != null ? o.DisplayName : "");
        }

        /// <summary>
        /// Maps the five live Nairobi sim objects to a storyline's
        /// display names — engine ids, rewards and state never change.
        /// </summary>
        static Dictionary<string, string> NairobiMap(
            string acacia, string baobab, string savanna, string uhuru, string keystone)
        {
            return new Dictionary<string, string>
            {
                { "treasure-acacia",   acacia },
                { "treasure-baobab",   baobab },
                { "treasure-savanna",  savanna },
                { "treasure-uhuru",    uhuru },
                { "treasure-keystone", keystone },
            };
        }
    }
}
