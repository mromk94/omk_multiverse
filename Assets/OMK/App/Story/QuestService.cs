using System;
using OMK.Core;
using OMK.Hunt;
using OMK.Spatial;
using UnityEngine;

namespace OMK.App.Story
{
    /// <summary>Quest/storyline progression service — see QuestService.</summary>
    public interface IQuestService : IOMKService
    {
        QuestEngine Engine { get; }
        event Action<string, StorylineQuest> QuestCompleted;
    }

    /// <summary>
    /// Bridges hunt events + travel distance into <see cref="QuestEngine"/>
    /// for the ACTIVE storyline, and persists per-storyline progress in
    /// PlayerPrefs. Quest state is fully separate from the treasure state
    /// machine — it observes engine events, never touches them.
    ///
    /// Global identity is untouched: points/inventory/collected treasures
    /// live in the hunt engine; this only adds storyline-local progress.
    /// </summary>
    public sealed class QuestService : IQuestService
    {
        const double MaxStepMeters = 120.0; // ignore teleports/re-anchors
        const float SaveInterval = 5f;

        readonly QuestEngine _engine = new QuestEngine();
        IHuntService _hunt;
        ISpatialProvider _spatial;
        GeoCoordinate _lastPos;
        bool _hasLastPos;
        bool _dirty;
        float _saveTimer;
        string _loadedStoryline;

        public string ServiceName => "Quests";
        public int InitPriority => 120;

        public QuestEngine Engine => _engine;
        public event Action<string, StorylineQuest> QuestCompleted
        {
            add => _engine.QuestCompleted += value;
            remove => _engine.QuestCompleted -= value;
        }

        public void Initialize(OMKServiceContext context)
        {
            context.Services.TryGet(out _hunt);
            context.Services.TryGet(out _spatial);
            if (_hunt != null)
            {
                _hunt.ObjectRevealed += OnRevealed;
                _hunt.ObjectCollected += OnCollected;
            }
            LoadActive();
        }

        public void Tick(float deltaTime)
        {
            // Storyline switched → persist old, load new.
            string active = StorylineRegistry.Current.Id;
            if (active != _loadedStoryline)
            {
                Flush();
                _loadedStoryline = active;
                LoadActive();
            }

            // Travel distance — real and dead-reckoned fixes both count;
            // absurd jumps (re-anchoring, GPS glitches) are filtered out.
            if (_spatial != null)
            {
                SpatialSnapshot snap = _spatial.Snapshot;
                if (snap.HasPositionFix && snap.Position.IsValid)
                {
                    if (_hasLastPos)
                    {
                        double d = GeoMath.DistanceMeters(_lastPos, snap.Position);
                        if (d > 0.05 && d < MaxStepMeters)
                        {
                            _engine.OnTraveled(active, d, StorylineRegistry.Current);
                            _dirty = true;
                        }
                    }
                    _lastPos = snap.Position;
                    _hasLastPos = true;
                }
            }

            if (_dirty)
            {
                _saveTimer += deltaTime;
                if (_saveTimer >= SaveInterval)
                    Flush();
            }
        }

        public void Shutdown()
        {
            Flush();
            if (_hunt != null)
            {
                _hunt.ObjectRevealed -= OnRevealed;
                _hunt.ObjectCollected -= OnCollected;
            }
        }

        void OnRevealed(HuntObject obj)
        {
            if (obj == null) return;
            _engine.OnObjectRevealed(StorylineRegistry.Current.Id, obj.Id, StorylineRegistry.Current);
            _dirty = true;
        }

        void OnCollected(HuntObject obj)
        {
            if (obj == null) return;
            _engine.OnObjectCollected(StorylineRegistry.Current.Id, obj.Id, StorylineRegistry.Current);
            _dirty = true;
        }

        void LoadActive()
        {
            string key = PrefsKey(_loadedStoryline);
            if (PlayerPrefs.HasKey(key))
                _engine.FromJson(_loadedStoryline, PlayerPrefs.GetString(key));
        }

        void Flush()
        {
            if (!_dirty && !PlayerPrefs.HasKey(PrefsKey(_loadedStoryline))) return;
            PlayerPrefs.SetString(PrefsKey(_loadedStoryline), _engine.ToJson(_loadedStoryline));
            PlayerPrefs.Save();
            _dirty = false;
            _saveTimer = 0f;
        }

        static string PrefsKey(string storylineId) => "omk.quests." + (storylineId ?? "");
    }
}
