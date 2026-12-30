using System;
using System.Collections.Generic;

namespace OMK.Hunt
{
    /// <summary>
    /// The OMK Hunt gameplay engine. Pure C# orchestrator — no Unity
    /// lifecycle, no sensor access. The service layer feeds it a
    /// <see cref="HuntPlayerState"/> per update and forwards its events.
    ///
    /// Owns: the <see cref="HuntSession"/>, the <see cref="DiscoveryEngine"/>
    /// (proximity evaluation), <see cref="TreasureStateManager"/> (state
    /// graph), <see cref="CollectionController"/> (claim flow) and
    /// <see cref="RewardManager"/> (local rewards). Deterministic: identical
    /// inputs produce identical outputs — tests drive it frame by frame.
    /// </summary>
    public sealed class HuntEngine
    {
        readonly TreasureStateManager _states = new TreasureStateManager();
        readonly DiscoveryEngine _discovery;
        readonly CollectionController _collection;
        readonly RewardManager _rewards = new RewardManager();
        readonly List<HuntObjectView> _views = new List<HuntObjectView>();
        readonly List<HuntObject> _objects = new List<HuntObject>();

        HuntSettings _settings;
        HuntSession _session;
        HuntPlayerState _player;
        HuntState _state = HuntState.Idle;
        int _sessionCounter;

        public HuntEngine(HuntSettings settings)
        {
            _settings = (settings ?? new HuntSettings()).Sanitized();
            _discovery = new DiscoveryEngine(_states);
            _collection = new CollectionController(_states);
            WireEvents();
        }

        public HuntState State => _state;
        public HuntSession Session => _session;
        public HuntSettings Settings => _settings;
        public IReadOnlyList<HuntObject> Objects => _objects;
        public IReadOnlyList<HuntObjectView> Views => _views;
        public RewardManager Rewards => _rewards;
        public int TotalRewardPoints => _rewards.TotalPoints;

        /// <summary>Session lifecycle changed (Idle/Active/Paused).</summary>
        public event Action<HuntState> SessionStateChanged;

        /// <summary>(object, from, to) — every legal state transition.</summary>
        public event Action<HuntObject, DiscoveryState, DiscoveryState> ObjectStateChanged;

        /// <summary>An object became DISCOVERABLE — the treasure is revealed.</summary>
        public event Action<HuntObject> ObjectRevealed;

        public event Action<HuntObject> ObjectCollected;
        public event Action<RewardGrant> RewardGranted;
        public event Action<HuntObject> ClaimCancelled;

        /// <summary>Applies new thresholds live; pending claims keep running under the new timer length.</summary>
        public void ApplySettings(HuntSettings settings)
        {
            if (settings == null)
                return;
            _settings = settings.Sanitized();
        }

        /// <summary>Starts a session over the given object roster.</summary>
        public void Begin(IReadOnlyList<HuntObject> objects)
        {
            _objects.Clear();
            _states.Clear();
            _collection.CancelAll("session reset");
            _rewards.Reset();
            _views.Clear();

            if (objects != null)
            {
                _objects.AddRange(objects);
                for (int i = 0; i < _objects.Count; i++)
                    _states.Track(_objects[i]);
            }

            _sessionCounter++;
            _session = new HuntSession("hunt-" + _sessionCounter, _objects, _states);
            SetState(HuntState.Active);
        }

        public void Pause()
        {
            if (_state == HuntState.Active)
                SetState(HuntState.Paused);
        }

        public void Resume()
        {
            if (_state == HuntState.Paused)
                SetState(HuntState.Active);
        }

        /// <summary>Ends the session: pending claims cancel, objects clear.</summary>
        public void End()
        {
            _collection.CancelAll("session ended");
            _objects.Clear();
            _states.Clear();
            _views.Clear();
            _session = null;
            SetState(HuntState.Idle);
        }

        /// <summary>
        /// Advances the engine one step. Call per frame (service) or per
        /// step (tests). <paramref name="player"/> is the fused player state —
        /// pass HasFix = false when no usable position exists.
        /// </summary>
        public void Update(float deltaTime, HuntPlayerState player)
        {
            _player = player;
            if (_state != HuntState.Active || _session == null)
                return;

            _session.ElapsedSeconds += deltaTime;

            _views.Clear();
            for (int i = 0; i < _objects.Count; i++)
                _views.Add(_discovery.Evaluate(_objects[i], player, _settings));

            _collection.Tick(deltaTime, player.AccuracyMeters, _settings);
            SyncViews(); // Tick may complete/cancel claims after views were stamped.
        }

        /// <summary>
        /// Player interaction on an object — taps "collect". Starts a claim
        /// when DISCOVERABLE and the accuracy gate passes.
        /// </summary>
        /// <summary>
        /// Drops an extra object into the live session mid-run — practice
        /// deployments and future server pushes land here. Session totals
        /// and the view list pick it up on the next pass.
        /// </summary>
        public void DeployObject(HuntObject obj)
        {
            if (obj == null || _state != HuntState.Active || _session == null)
                return;
            _objects.Add(obj);
            _states.Track(obj);
            OMK.Core.OMKLog.Info("Hunt", "Deployed '" + obj.DisplayName + "' into live session");
        }

        public bool TryInteract(string objectId)
        {
            HuntObject obj = FindObject(objectId);
            if (obj == null || _state != HuntState.Active)
                return false;
            bool started = _collection.TryBeginClaim(obj, _player.AccuracyMeters, _settings);
            if (started)
                SyncViews();
            return started;
        }

        /// <summary>Cancels a pending claim (player walked away or pressed cancel).</summary>
        public bool CancelClaim(string objectId)
        {
            bool cancelled = _collection.CancelClaim(objectId);
            if (cancelled)
                SyncViews();
            return cancelled;
        }

        public HuntObject FindObject(string objectId)
        {
            if (string.IsNullOrEmpty(objectId))
                return null;
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i].Id == objectId)
                    return _objects[i];
            }
            return null;
        }

        /// <summary>Latest view for one object, or null when no view exists yet.</summary>
        public HuntObjectView? GetView(string objectId)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i].Object.Id == objectId)
                    return _views[i];
            }
            return null;
        }

        /// <summary>
        /// Re-stamps each view's state and claim progress from the state
        /// manager — keeps the read model live between Update passes
        /// (interactions) and reflects claim completion inside the same step.
        /// </summary>
        void SyncViews()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                HuntObjectView view = _views[i];
                DiscoveryState state = _states.GetState(view.Object);
                float progress = _collection.ClaimProgress01(view.Object);
                if (view.State != state || view.ClaimProgress01 != progress)
                {
                    _views[i] = new HuntObjectView(
                        view.Object, state, view.DistanceMeters, view.BearingDegrees,
                        view.RelativeHeadingDegrees, view.HeadingKnown, progress);
                }
            }
        }

        void WireEvents()
        {
            _states.StateChanged += (obj, from, to) =>
            {
                if (to == DiscoveryState.Discoverable)
                    ObjectRevealed?.Invoke(obj);
                if (to == DiscoveryState.Collected)
                    ObjectCollected?.Invoke(obj);
                ObjectStateChanged?.Invoke(obj, from, to);
            };

            _collection.ClaimCompleted += obj =>
            {
                RewardGrant grant = _rewards.Grant(obj, "collection");
                if (grant != null)
                    RewardGranted?.Invoke(grant);
            };

            _collection.ClaimCancelled += obj => ClaimCancelled?.Invoke(obj);
        }

        void SetState(HuntState next)
        {
            if (_state == next)
                return;
            _state = next;
            SessionStateChanged?.Invoke(next);
        }
    }
}
