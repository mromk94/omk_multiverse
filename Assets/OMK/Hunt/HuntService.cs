using System;
using System.Collections.Generic;
using OMK.Core;
using OMK.Networking;
using OMK.Spatial;
using OMK.Storage;

namespace OMK.Hunt
{
    /// <summary>
    /// Hunt service shell: adapts the fused <see cref="SpatialSnapshot"/> into
    /// <see cref="HuntPlayerState"/> and pumps it into the engine. All gameplay
    /// rules live in <see cref="HuntEngine"/> and its components; this class
    /// only bridges the service lifecycle and remote/local configuration.
    /// </summary>
    public sealed class HuntService : IHuntService
    {
        const string RemoteSettingsStorageKey = "omk.hunt.remoteSettings";
        const float WorldAnchorTimeoutSeconds = 15f;
        const float WorldAnchorAccuracyMeters = 60f;
        const double ReprojectMinJumpMeters = 25.0;

        ISpatialProvider _spatial;
        IStorageService _storage;
        INetworkingService _network;
        OMKConfiguration _config;
        HuntEngine _engine;
        bool _worldPending;
        float _worldWait;
        GeoCoordinate _lastVirtualPos;
        bool _hadVirtualFix;

        public string ServiceName => "Hunt";
        public int InitPriority => 100;

        public HuntState State => _engine != null ? _engine.State : HuntState.Idle;
        public HuntSession Session => _engine?.Session;
        public IReadOnlyList<HuntObject> Objects => _engine != null ? _engine.Objects : (IReadOnlyList<HuntObject>)Array.Empty<HuntObject>();
        public IReadOnlyList<HuntObjectView> Views => _engine != null ? _engine.Views : (IReadOnlyList<HuntObjectView>)Array.Empty<HuntObjectView>();
        public HuntSettings Settings => _engine?.Settings;
        public int TotalRewardPoints => _engine != null ? _engine.TotalRewardPoints : 0;

        public event Action<HuntState> StateChanged;
        public event Action<HuntObject, DiscoveryState, DiscoveryState> ObjectStateChanged;
        public event Action<HuntObject> ObjectRevealed;
        public event Action<HuntObject> ObjectCollected;
        public event Action<RewardGrant> RewardGranted;
        public event Action<HuntObject> ClaimCancelled;

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            context.Services.TryGet(out _spatial);
            context.Services.TryGet(out _storage);
            context.Services.TryGet(out _network);

            if (_spatial == null)
                OMKLog.Warning(ServiceName, "ISpatialProvider not registered — proximity evaluation disabled");

            HuntSettings settings = HuntSettings.FromConfiguration(_config);
            if (_storage != null && _storage.TryLoad(RemoteSettingsStorageKey, out HuntSettings persisted) && persisted != null)
            {
                settings = persisted.Sanitized();
                OMKLog.Info(ServiceName, "Applied persisted remote hunt settings");
            }

            _engine = new HuntEngine(settings);
            _engine.SessionStateChanged += s => StateChanged?.Invoke(s);
            _engine.ObjectStateChanged += (o, from, to) => ObjectStateChanged?.Invoke(o, from, to);
            _engine.ObjectRevealed += o => ObjectRevealed?.Invoke(o);
            _engine.ObjectCollected += o =>
            {
                OMKLog.Info(ServiceName, "Collected '" + o.DisplayName + "' (+" + o.RewardPoints + " pts)");
                ObjectCollected?.Invoke(o);
            };
            _engine.RewardGranted += g => RewardGranted?.Invoke(g);
            _engine.ClaimCancelled += o => ClaimCancelled?.Invoke(o);

            if (_config.huntAutoStartWorld)
            {
                // Don't spawn yet — the sector anchors to the player's
                // first good position fix in Tick, not a fixed city.
                _worldPending = true;
                _worldWait = 0f;
            }

            FetchRemoteSettings();
        }

        public void Tick(float deltaTime)
        {
            if (_spatial == null || _engine == null)
                return;

            SpatialSnapshot snap = _spatial.Snapshot;
            var player = new HuntPlayerState(
                snap.Position,
                snap.HasPositionFix,
                snap.HorizontalAccuracyMeters,
                snap.HeadingTrueDegrees,
                snap.HeadingValid);
            _engine.Update(deltaTime, player);
            if (_worldPending)
                TryAnchorWorld(snap, deltaTime);
            TrackVirtualTransition(snap);
        }

        /// <summary>
        /// Indoor/virtual sessions anchor objects in the dead-reckoned
        /// frame. When the FIRST real GPS fix arrives the provider jumps
        /// the player to true position — anything already spawned keeps
        /// its virtual-frame coordinates and becomes unreachable (markers
        /// pinned at the rim, claims impossible or bogus). Re-project every
        /// live object around the real position, preserving each one's
        /// bearing/distance offset from the pre-jump virtual position, so
        /// the sector stays laid out exactly where the player left it.
        /// </summary>
        void TrackVirtualTransition(SpatialSnapshot snap)
        {
            if (snap.IsVirtualFix)
            {
                if (snap.Position.IsValid)
                {
                    _lastVirtualPos = snap.Position;
                    _hadVirtualFix = true;
                }
                return;
            }
            if (!_hadVirtualFix)
                return;

            // Only a real relocation re-projects. A marginal fix used to
            // flap in/out and translate the whole sector by its jitter
            // delta every cycle — objects random-walked off their anchor
            // ("the treasure keeps shifting"). Small deltas mean the two
            // frames already coincide: disarm without moving anything.
            // Bad accuracy keeps the flag armed until a trustworthy fix
            // lands, so the eventual correction still applies.
            double jump = ProximityCalculator.HaversineDistanceMeters(
                _lastVirtualPos, snap.Position);
            if (jump < ReprojectMinJumpMeters)
            {
                _hadVirtualFix = false;
                return;
            }
            if (snap.HorizontalAccuracyMeters > WorldAnchorAccuracyMeters)
                return;
            _hadVirtualFix = false;
            ReprojectObjects(_engine != null ? _engine.Objects : null, _lastVirtualPos, snap.Position);
        }

        /// <summary>
        /// Translates every object by the virtual→real jump: keeps each
        /// object's bearing+distance offset from <paramref name="from"/> and
        /// re-places it relative to <paramref name="to"/>. Public + pure for
        /// EditMode tests; called by <see cref="TrackVirtualTransition"/>.
        /// </summary>
        public static void ReprojectObjects(IReadOnlyList<HuntObject> objects, GeoCoordinate from, GeoCoordinate to)
        {
            if (objects == null || !from.IsValid || !to.IsValid)
                return;
            for (int i = 0; i < objects.Count; i++)
            {
                HuntObject o = objects[i];
                if (o == null || !o.Position.IsValid)
                    continue;
                double dist = ProximityCalculator.HaversineDistanceMeters(from, o.Position);
                double brg = ProximityCalculator.BearingDegrees(from, o.Position);
                o.Position = GeoMath.DestinationPoint(to, brg, dist);
            }
            OMKLog.Info("Hunt", "First real fix — re-projected the sector onto live position");
        }

        /// <summary>
        /// The simulated sector anchors to the player's first good REAL fix —
        /// never a hard-coded city — so distances, bearings and markers are
        /// true on-device. After a timeout it anchors on the best available
        /// position (coarse fix or the virtual indoor-training position),
        /// which keeps practice mode playable with no GPS at all.
        /// </summary>
        void TryAnchorWorld(SpatialSnapshot snap, float deltaTime)
        {
            if (_engine == null || _engine.State != HuntState.Idle)
            {
                _worldPending = false;
                return;
            }
            _worldWait += deltaTime;

            bool realFix = snap.HasPositionFix && !snap.IsVirtualFix;
            bool good = realFix && snap.HorizontalAccuracyMeters <= WorldAnchorAccuracyMeters;
            bool timedOut = _worldWait >= WorldAnchorTimeoutSeconds;
            if (!good && !(timedOut && snap.HasPositionFix))
                return;

            _worldPending = false;
            BeginHunt(SimulatedHuntWorld.Create(snap.Position));
            OMKLog.Info(ServiceName, "Sector anchored at " +
                snap.Position.Latitude.ToString("F5") + ", " + snap.Position.Longitude.ToString("F5") +
                " (±" + snap.HorizontalAccuracyMeters.ToString("F0") + "m" +
                (snap.IsVirtualFix ? ", virtual" : "") + (good ? "" : ", best-effort") + ")");
        }

        public void BeginHunt(IReadOnlyList<HuntObject> objects)
        {
            _engine?.Begin(objects);
            OMKLog.Info(ServiceName, "Hunt started with " + (objects != null ? objects.Count : 0) + " object(s)");
        }

        public HuntObject DeployObject(string displayName, int rewardPoints, string tier, string lore,
            double bearingDeg, double distanceMeters)
        {
            if (_engine == null || _spatial == null)
                return null;
            // Deploy is an explicit "I'm hunting" action — the session
            // auto-pauses whenever the camera screen is left, so a relic
            // deployed from the Field Guide must wake it, not fail.
            if (_engine.State == HuntState.Paused)
                _engine.Resume();
            if (_engine.State != HuntState.Active)
                return null;
            SpatialSnapshot snap = _spatial.Snapshot;
            // Deploy is a practice tool — it must work even without a live
            // fix. Prefer the live fix, fall back to the last accepted
            // position, then to the world anchor.
            GeoCoordinate origin = snap.Position;
            if (!(snap.HasPositionFix && origin.IsValid))
            {
                if (origin.IsValid)
                    OMKLog.Warning(ServiceName, "Deploy on stale fix — GPS currently cold");
                else
                {
                    origin = SimulatedHuntWorld.HomeAnchor;
                    OMKLog.Warning(ServiceName, "Deploy on sector anchor — no position fix yet");
                }
            }

            // Floor only: the tutorial relic intentionally lands inside
            // the discovery radius (a room-length drop) so the creature
            // appears immediately — but never a degenerate drop on the
            // player's own feet.
            if (distanceMeters < 2.0)
                distanceMeters = 2.0;

            var obj = new HuntObject
            {
                Id = "deploy-" + System.Guid.NewGuid().ToString("N").Substring(0, 8),
                DisplayName = displayName,
                Position = GeoMath.DestinationPoint(origin, bearingDeg, distanceMeters),
                DiscoveryRadiusMeters = 0f,
                RewardPoints = rewardPoints,
                Tier = tier,
                Lore = lore
            };
            _engine.DeployObject(obj);
            return obj;
        }

        public void PauseHunt() => _engine?.Pause();
        public void ResumeHunt() => _engine?.Resume();

        public void EndHunt()
        {
            _engine?.End();
            OMKLog.Info(ServiceName, "Hunt ended");
        }

        public bool TryInteract(string objectId) => _engine != null && _engine.TryInteract(objectId);
        public bool CancelClaim(string objectId) => _engine != null && _engine.CancelClaim(objectId);

        public void ApplySettings(HuntSettings settings) => _engine?.ApplySettings(settings);

        public bool ApplyRemoteSettingsJson(string json)
        {
            HuntSettings settings = HuntSettings.FromJson(json);
            if (settings == null)
            {
                OMKLog.Warning(ServiceName, "Remote hunt settings rejected — malformed JSON");
                return false;
            }

            _engine?.ApplySettings(settings);
            _storage?.Save(RemoteSettingsStorageKey, settings);
            OMKLog.Info(ServiceName, "Remote hunt settings applied (search " + settings.searchRadiusMeters +
                "m, discovery " + settings.discoveryRadiusMeters + "m, accuracy ≤" + settings.requiredAccuracyMeters + "m)");
            return true;
        }

        public void Shutdown()
        {
            _engine?.End();
        }

        void FetchRemoteSettings()
        {
            string url = _config.remoteConfigUrl;
            if (string.IsNullOrEmpty(url) || _network == null)
                return;

            OMKLog.Info(ServiceName, "Fetching remote hunt settings: " + url);
            _network.Get(url, response =>
            {
                if (!response.Success)
                {
                    OMKLog.Warning(ServiceName, "Remote settings fetch failed (" + response.StatusCode + "): " + response.Error);
                    return;
                }
                ApplyRemoteSettingsJson(response.Body);
            });
        }
    }
}
