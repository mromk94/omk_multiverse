namespace OMK.App.Story
{
    /// <summary>Quest categories — new mechanics plug in behind the enum.</summary>
    public enum QuestType
    {
        Discovery,    // reach a treasure's discovery radius
        Collection,   // claim relics
        Exploration,  // travel to locations
        Distance,     // distance challenges
        Puzzle,       // riddle-framed objectives
        Expedition,   // multi-stage, sequential objectives
        Character,    // creature discovery
        Timed,        // special timed events (declared; no content yet)
    }

    /// <summary>How an objective accrues progress.</summary>
    public enum ObjectiveKind
    {
        RevealAny,      // reveal N objects (discovery radius reached)
        RevealTarget,   // reveal a specific object id
        CollectAny,     // claim N objects
        CollectTarget,  // claim a specific object id
        TravelMeters,   // accumulate walked distance
    }

    /// <summary>One measurable step inside a quest.</summary>
    public sealed class QuestObjective
    {
        public string Id;
        public string Label;
        public ObjectiveKind Kind;
        public string TargetId;   // object id for RevealTarget/CollectTarget
        public double Required;   // count (reveal/collect) or meters (travel)
    }

    /// <summary>
    /// A trackable quest inside a storyline. Progress state lives in
    /// QuestEngine — this is the immutable definition.
    /// </summary>
    public sealed class StorylineQuest
    {
        public string Id;          // "kirinyaga-q1"
        public string StorylineId; // owning storyline — progress stays per-world
        public string Title;
        public string Description;
        public QuestType Type;
        public int Xp;             // storyline XP granted on completion
        public string UnlockedBy;  // quest id that must complete first (null = open)
        public QuestObjective[] Objectives;
    }
}
