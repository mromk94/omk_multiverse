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
            Missions = new[]
            {
                new StoryMission { Id = "ife-m1", Name = "The Iron Trail",      Brief = "Follow the smith's cold embers to the first blessing-shard." },
                new StoryMission { Id = "ife-m2", Name = "The River's Memory",  Brief = "Read the current where it bends — the river keeps what it carried." },
                new StoryMission { Id = "ife-m3", Name = "The Diviner's Puzzle", Brief = "Sixteen patterns, one answer. Choose where the palm nuts fall." },
                new StoryMission { Id = "ife-m4", Name = "The Lost Courtyard",  Brief = "The last blessing sits where kings once stood. Walk the court clockwise." },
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
            Missions = new[]
            {
                new StoryMission { Id = "ananse-m1", Name = "The Spider's Riddle", Brief = "Answer sideways, not straight — the first thread tests your wit." },
                new StoryMission { Id = "ananse-m2", Name = "The Seven Threads",   Brief = "Each strand hums a different story. Follow the one that lies." },
                new StoryMission { Id = "ananse-m3", Name = "The Wisdom Heist",    Brief = "Stories were once kept in a jar. Prove you can hold one without breaking it." },
                new StoryMission { Id = "ananse-m4", Name = "The Golden Legacy",   Brief = "The final thread is gold — and it asks why gold was ever wanted." },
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
            Missions = new[]
            {
                new StoryMission { Id = "kemet-m1", Name = "The Eye of the Falcon",   Brief = "Watch the dunes from height — the first ember hides in plain sight." },
                new StoryMission { Id = "kemet-m2", Name = "The Lost Solar Chamber", Brief = "Align the light where two shadows meet at noon." },
                new StoryMission { Id = "kemet-m3", Name = "The Weight of Truth",    Brief = "A feather and a heart. Walk as if weighed." },
                new StoryMission { Id = "kemet-m4", Name = "The River of Eternity",  Brief = "Follow the green vein of the river until it forgets the sea." },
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
            Missions = new[]
            {
                new StoryMission { Id = "atlas-m1", Name = "The Tifinagh Cipher",       Brief = "Three letters, one sign. Read the rock where the trail splits." },
                new StoryMission { Id = "atlas-m2", Name = "The Atlas Passage",         Brief = "The pass only opens for those who climb without looking back." },
                new StoryMission { Id = "atlas-m3", Name = "The Desert Lantern",        Brief = "A light that was never lit still marks the way at dusk." },
                new StoryMission { Id = "atlas-m4", Name = "The Seven Caravan Trails",  Brief = "Walk where seven routes braided once — the last key waits there." },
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
            Missions = new[]
            {
                new StoryMission { Id = "makeda-m1", Name = "The Queen's Missing Seal", Brief = "A ring-mark in the dust — begin where the road meets stone." },
                new StoryMission { Id = "makeda-m2", Name = "The Aksumite Star Map",    Brief = "Seven points on stone mirror seven lights in the grass." },
                new StoryMission { Id = "makeda-m3", Name = "The Ge'ez Manuscript",     Brief = "A page was copied so carefully it forgot it was a map." },
                new StoryMission { Id = "makeda-m4", Name = "The Highland Passage",     Brief = "Above the clouds the road narrows to a single star." },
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
            Missions = new[]
            {
                new StoryMission { Id = "kirinyaga-m1", Name = "The First Path",        Brief = "Gikuyu's first footprint — the trail still faces the mountain." },
                new StoryMission { Id = "kirinyaga-m2", Name = "The Mugumo Tree",       Brief = "Under the oldest fig the clans left their marks — count them." },
                new StoryMission { Id = "kirinyaga-m3", Name = "The Nine Clans",        Brief = "Nine marks, nine paths. Miss one and the trail forgets you." },
                new StoryMission { Id = "kirinyaga-m4", Name = "The Summit of Kirinyaga", Brief = "Where the paths finally meet — the mountain holds the last marker." },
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
            Missions = new[]
            {
                new StoryMission { Id = "trick-m1", Name = "The Mongoose's Challenge",   Brief = "Something small out-thought the lions. Find what it left." },
                new StoryMission { Id = "trick-m2", Name = "The Hidden Footprints",      Brief = "Tracks that end mid-rock — the trick only shows once." },
                new StoryMission { Id = "trick-m3", Name = "The River Crossing",         Brief = "Cross where the water lies about its depth." },
                new StoryMission { Id = "trick-m4", Name = "The Trickster's Last Riddle", Brief = "He keeps one riddle for the hunter who followed everything." },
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
            Missions = new[]
            {
                new StoryMission { Id = "zim-m1", Name = "The Zimbabwe Bird",       Brief = "The stone bird watches the east — begin under its gaze." },
                new StoryMission { Id = "zim-m2", Name = "The Silent Walls",        Brief = "Passage the corridors without waking the dust." },
                new StoryMission { Id = "zim-m3", Name = "The River Guardian",      Brief = "The river crossing is guarded by an old river-folk tale — listen, don't claim." },
                new StoryMission { Id = "zim-m4", Name = "The Lost Stone Passage",  Brief = "A gap in the wall where a stone was carried away — close it." },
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
