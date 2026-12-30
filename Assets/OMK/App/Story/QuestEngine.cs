using System;
using System.Collections.Generic;

namespace OMK.App.Story
{
    /// <summary>Live progress of one objective (counts + distinct-id dedupe).</summary>
    public sealed class ObjectiveProgress
    {
        public double Count;
        public bool Done;
        public readonly HashSet<string> Seen = new HashSet<string>();
    }

    /// <summary>Live progress of one quest.</summary>
    public sealed class QuestProgress
    {
        public ObjectiveProgress[] Objectives;
        public bool Complete;
        public bool Rewarded;
    }

    /// <summary>Per-storyline progression: XP, quest states, relic milestones.</summary>
    public sealed class StorylineProgress
    {
        public int Xp;
        public int RelicsClaimed;
        public int MilestonesClaimed; // bitmask over MilestoneThresholds
        public readonly Dictionary<string, QuestProgress> Quests = new Dictionary<string, QuestProgress>();
    }

    /// <summary>
    /// Quest progression engine — pure C#, no Unity lifecycle. Consumes
    /// hunt events (reveal/collect) and travel meters for the ACTIVE
    /// storyline only; every storyline keeps an isolated progress record.
    /// Completing a quest grants its XP; relic milestones grant bonus XP.
    /// Serializes to a small JSON blob per storyline for PlayerPrefs.
    /// </summary>
    public sealed class QuestEngine
    {
        /// <summary>Relic-claim milestones (count → +25 storyline XP each).</summary>
        public static readonly int[] MilestoneThresholds = { 1, 3, 5 };
        public const int MilestoneXp = 25;

        readonly Dictionary<string, StorylineProgress> _progress
            = new Dictionary<string, StorylineProgress>();

        /// <summary>Fired when a quest completes (storylineId, quest).</summary>
        public event Action<string, StorylineQuest> QuestCompleted;

        // ── Access ──────────────────────────────────────────────────

        public StorylineProgress For(string storylineId)
        {
            if (string.IsNullOrEmpty(storylineId)) storylineId = "";
            StorylineProgress p;
            if (!_progress.TryGetValue(storylineId, out p))
            {
                p = new StorylineProgress();
                _progress[storylineId] = p;
            }
            return p;
        }

        public QuestProgress QuestProgressFor(StorylineQuest q)
        {
            if (q == null) return null;
            var p = For(StorylineOf(q));
            QuestProgress qp;
            if (!p.Quests.TryGetValue(q.Id, out qp))
            {
                qp = new QuestProgress();
                int n = q.Objectives != null ? q.Objectives.Length : 0;
                qp.Objectives = new ObjectiveProgress[n];
                for (int i = 0; i < n; i++) qp.Objectives[i] = new ObjectiveProgress();
                p.Quests[q.Id] = qp;
            }
            return qp;
        }

        static string StorylineOf(StorylineQuest q) => q != null ? (q.StorylineId ?? "") : "";

        /// <summary>A quest is available when its prerequisite is complete.</summary>
        public bool IsQuestUnlocked(StorylineQuest q)
        {
            if (q == null) return false;
            if (string.IsNullOrEmpty(q.UnlockedBy)) return true;
            var p = For(StorylineOf(q));
            QuestProgress dep;
            return p.Quests.TryGetValue(q.UnlockedBy, out dep) && dep.Complete;
        }

        /// <summary>Quests completed / total for a storyline (0..1).</summary>
        public float Completion01(Storyline s)
        {
            if (s == null || s.Quests == null || s.Quests.Length == 0) return 0f;
            var p = For(s.Id);
            int done = 0;
            for (int i = 0; i < s.Quests.Length; i++)
            {
                QuestProgress qp;
                if (p.Quests.TryGetValue(s.Quests[i].Id, out qp) && qp.Complete)
                    done++;
            }
            return (float)done / s.Quests.Length;
        }

        // ── Events → progress ───────────────────────────────────────

        /// <summary>An object reached discovery radius (active storyline).</summary>
        public void OnObjectRevealed(string storylineId, string objectId, Storyline storyline)
        {
            Feed(storylineId, storyline, o =>
            {
                switch (o.Kind)
                {
                    case ObjectiveKind.RevealAny: return 1.0;
                    case ObjectiveKind.RevealTarget: return o.TargetId == objectId ? 1.0 : 0.0;
                    default: return 0.0;
                }
            }, objectId);
        }

        /// <summary>An object was claimed (active storyline).</summary>
        public void OnObjectCollected(string storylineId, string objectId, Storyline storyline)
        {
            Feed(storylineId, storyline, o =>
            {
                switch (o.Kind)
                {
                    case ObjectiveKind.CollectAny: return 1.0;
                    case ObjectiveKind.CollectTarget: return o.TargetId == objectId ? 1.0 : 0.0;
                    default: return 0.0;
                }
            }, objectId);

            // Milestones — +25 XP at 1/3/5 relics claimed in this storyline.
            var p = For(storylineId);
            p.RelicsClaimed++;
            for (int i = 0; i < MilestoneThresholds.Length; i++)
            {
                if (p.RelicsClaimed == MilestoneThresholds[i] && (p.MilestonesClaimed & (1 << i)) == 0)
                {
                    p.MilestonesClaimed |= 1 << i;
                    p.Xp += MilestoneXp;
                }
            }
        }

        /// <summary>Travelled meters accrue toward distance objectives.</summary>
        public void OnTraveled(string storylineId, double meters, Storyline storyline)
        {
            if (meters <= 0.0 || double.IsNaN(meters)) return;
            Feed(storylineId, storyline, o => o.Kind == ObjectiveKind.TravelMeters ? meters : 0.0, null);
        }

        /// <summary>
        /// Applies a per-objective delta to every unlocked, incomplete quest.
        /// Expedition quests are sequential — an objective only accrues once
        /// all earlier objectives are done. Target-kind objectives dedupe by
        /// object id; counted kinds (Any) dedupe per object too, so a
        /// re-reveal of the same relic can't farm progress.
        /// </summary>
        void Feed(string storylineId, Storyline storyline, Func<QuestObjective, double> delta, string objectId)
        {
            if (storyline == null || storyline.Quests == null) return;
            var p = For(storylineId);
            for (int i = 0; i < storyline.Quests.Length; i++)
            {
                var q = storyline.Quests[i];
                var qp = QuestProgressFor(q);
                if (qp.Complete || !IsQuestUnlocked(q)) continue;
                if (q.Objectives == null) continue;

                bool sequential = q.Type == QuestType.Expedition;
                bool changed = false;
                bool blocked = false;
                for (int oi = 0; oi < q.Objectives.Length; oi++)
                {
                    var o = q.Objectives[oi];
                    var op = qp.Objectives[oi];
                    if (sequential && op.Done) continue;
                    if (sequential && blocked) break;
                    if (op.Done) continue;

                    double d = delta(o);
                    if (d > 0.0)
                    {
                        bool counts = true;
                        bool dedupe = o.Kind == ObjectiveKind.RevealTarget || o.Kind == ObjectiveKind.CollectTarget
                            || o.Kind == ObjectiveKind.RevealAny || o.Kind == ObjectiveKind.CollectAny;
                        if (dedupe && objectId != null)
                            counts = op.Seen.Add(objectId);
                        if (o.Kind == ObjectiveKind.RevealTarget || o.Kind == ObjectiveKind.CollectTarget)
                            counts = objectId != null && objectId == o.TargetId && counts;

                        if (counts)
                        {
                            op.Count = Math.Min(o.Required, op.Count + d);
                            if (op.Count >= o.Required) op.Done = true;
                            changed = true;
                        }
                    }
                    if (sequential && !op.Done) blocked = true;
                }

                if (changed && AllDone(qp) && !qp.Complete)
                {
                    qp.Complete = true;
                    p.Xp += Math.Max(0, q.Xp);
                    QuestCompleted?.Invoke(storylineId, q);
                }
            }
        }

        static bool AllDone(QuestProgress qp)
        {
            if (qp.Objectives == null || qp.Objectives.Length == 0) return false;
            for (int i = 0; i < qp.Objectives.Length; i++)
                if (!qp.Objectives[i].Done) return false;
            return true;
        }

        // ── Persistence ─────────────────────────────────────────────

        [Serializable] class ObjState { public double count; public bool done; public string[] seen; }
        [Serializable] class QuestState { public string id; public ObjState[] objectives; public bool complete; }
        [Serializable] class StorylineState
        {
            public int xp; public int relics; public int milestones; public QuestState[] quests;
        }

        /// <summary>Serializes one storyline's progress to JSON (PlayerPrefs).</summary>
        public string ToJson(string storylineId)
        {
            var p = For(storylineId);
            var qs = new List<QuestState>(p.Quests.Count);
            foreach (var kv in p.Quests)
            {
                var st = new QuestState { id = kv.Key, complete = kv.Value.Complete };
                var ops = kv.Value.Objectives;
                st.objectives = new ObjState[ops != null ? ops.Length : 0];
                for (int i = 0; i < st.objectives.Length; i++)
                {
                    var seen = new string[ops[i].Seen.Count];
                    ops[i].Seen.CopyTo(seen);
                    st.objectives[i] = new ObjState { count = ops[i].Count, done = ops[i].Done, seen = seen };
                }
                qs.Add(st);
            }
            var state = new StorylineState { xp = p.Xp, relics = p.RelicsClaimed, milestones = p.MilestonesClaimed, quests = qs.ToArray() };
            return UnityEngine.JsonUtility.ToJson(state);
        }

        /// <summary>Restores one storyline's progress from JSON.</summary>
        public void FromJson(string storylineId, string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            StorylineState state;
            try { state = UnityEngine.JsonUtility.FromJson<StorylineState>(json); }
            catch { return; }
            if (state == null) return;

            var p = For(storylineId);
            p.Xp = state.xp;
            p.RelicsClaimed = state.relics;
            p.MilestonesClaimed = state.milestones;
            if (state.quests == null) return;
            foreach (var qs in state.quests)
            {
                var qp = new QuestProgress { Complete = qs.complete };
                qp.Objectives = new ObjectiveProgress[qs.objectives != null ? qs.objectives.Length : 0];
                for (int i = 0; i < qp.Objectives.Length; i++)
                {
                    var op = new ObjectiveProgress();
                    if (qs.objectives[i] != null)
                    {
                        op.Count = qs.objectives[i].count;
                        op.Done = qs.objectives[i].done;
                        if (qs.objectives[i].seen != null)
                            foreach (var s in qs.objectives[i].seen) op.Seen.Add(s);
                    }
                    qp.Objectives[i] = op;
                }
                p.Quests[qs.id] = qp;
            }
        }
    }
}
