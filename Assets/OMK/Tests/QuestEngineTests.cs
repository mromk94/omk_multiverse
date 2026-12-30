using NUnit.Framework;
using OMK.App.Story;

namespace OMK.Tests
{
    /// <summary>
    /// Quest progression: objective accrual, sequential unlocks, storyline
    /// isolation, milestone XP and JSON round-trip — pure C#, no Unity.
    /// </summary>
    public class QuestEngineTests
    {
        QuestEngine _engine;
        Storyline _story;

        [SetUp]
        public void SetUp()
        {
            _engine = new QuestEngine();
            _story = new Storyline
            {
                Id = "test-world",
                Quests = new[]
                {
                    new StorylineQuest
                    {
                        Id = "tw-q1", StorylineId = "test-world", Title = "First",
                        Type = QuestType.Discovery, Xp = 25,
                        Objectives = new[]
                        {
                            new QuestObjective { Id = "o1", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-a", Required = 1 },
                        },
                    },
                    new StorylineQuest
                    {
                        Id = "tw-q2", StorylineId = "test-world", Title = "Second",
                        Type = QuestType.Collection, Xp = 40, UnlockedBy = "tw-q1",
                        Objectives = new[]
                        {
                            new QuestObjective { Id = "o1", Kind = ObjectiveKind.CollectTarget, TargetId = "treasure-a", Required = 1 },
                        },
                    },
                    new StorylineQuest
                    {
                        Id = "tw-q3", StorylineId = "test-world", Title = "Journey",
                        Type = QuestType.Distance, Xp = 60, UnlockedBy = "tw-q2",
                        Objectives = new[]
                        {
                            new QuestObjective { Id = "o1", Kind = ObjectiveKind.TravelMeters, Required = 400 },
                        },
                    },
                },
            };
        }

        [Test]
        public void LockedQuest_DoesNotProgress()
        {
            _engine.OnObjectCollected("test-world", "treasure-a", _story);
            Assert.IsFalse(_engine.IsQuestUnlocked(_story.Quests[1]));
            Assert.IsFalse(_engine.QuestProgressFor(_story.Quests[1]).Complete);
        }

        [Test]
        public void RevealTarget_CompletesDiscoveryQuest_AndUnlocksNext()
        {
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            Assert.IsTrue(_engine.QuestProgressFor(_story.Quests[0]).Complete);
            Assert.IsTrue(_engine.IsQuestUnlocked(_story.Quests[1]));
            Assert.AreEqual(25, _engine.For("test-world").Xp);
        }

        [Test]
        public void WrongTarget_DoesNotCompleteTargetQuest()
        {
            _engine.OnObjectRevealed("test-world", "treasure-other", _story);
            Assert.IsFalse(_engine.QuestProgressFor(_story.Quests[0]).Complete);
        }

        [Test]
        public void TravelMeters_Accumulate_AcrossEvents()
        {
            _engine.QuestProgressFor(_story.Quests[1]).Complete = true; // unlock q3
            _engine.OnTraveled("test-world", 150, _story);
            _engine.OnTraveled("test-world", 300, _story);
            var qp = _engine.QuestProgressFor(_story.Quests[2]);
            Assert.IsTrue(qp.Complete);
            Assert.AreEqual(400, qp.Objectives[0].Count); // clamped at Required
        }

        [Test]
        public void Completion_TracksRatio()
        {
            Assert.AreEqual(0f, _engine.Completion01(_story));
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            Assert.AreEqual(1f / 3f, _engine.Completion01(_story), 0.001f);
        }

        [Test]
        public void RelicMilestones_GrantXp()
        {
            _engine.OnObjectCollected("test-world", "treasure-a", _story);
            Assert.AreEqual(QuestEngine.MilestoneXp, _engine.For("test-world").Xp);
            _engine.OnObjectCollected("test-world", "treasure-b", _story);
            _engine.OnObjectCollected("test-world", "treasure-c", _story);
            Assert.AreEqual(QuestEngine.MilestoneXp * 2, _engine.For("test-world").Xp);
        }

        [Test]
        public void Progress_IsIsolatedPerStoryline()
        {
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            var other = new Storyline
            {
                Id = "other-world",
                Quests = new[]
                {
                    new StorylineQuest
                    {
                        Id = "ow-q1", StorylineId = "other-world", Title = "X",
                        Type = QuestType.Discovery, Xp = 10,
                        Objectives = new[]
                        {
                            new QuestObjective { Id = "o1", Kind = ObjectiveKind.RevealTarget, TargetId = "treasure-a", Required = 1 },
                        },
                    },
                },
            };
            Assert.AreEqual(0f, _engine.Completion01(other));
            Assert.AreEqual(0, _engine.For("other-world").Xp);
        }

        [Test]
        public void Json_RoundTrip_PreservesProgress()
        {
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            _engine.OnObjectCollected("test-world", "treasure-a", _story);
            string json = _engine.ToJson("test-world");

            var restored = new QuestEngine();
            restored.FromJson("test-world", json);
            Assert.IsTrue(restored.QuestProgressFor(_story.Quests[0]).Complete);
            Assert.AreEqual(_engine.For("test-world").Xp, restored.For("test-world").Xp);
            Assert.AreEqual(1, restored.For("test-world").RelicsClaimed);
        }

        [Test]
        public void QuestCompleted_Event_FiresOnce()
        {
            int fired = 0;
            _engine.QuestCompleted += (id, q) => fired++;
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            _engine.OnObjectRevealed("test-world", "treasure-a", _story);
            Assert.AreEqual(1, fired);
        }
    }
}
