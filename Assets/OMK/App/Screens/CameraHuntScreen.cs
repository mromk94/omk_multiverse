using System.Collections.Generic;
using OMK.App.Story;
using OMK.Core;
using OMK.GPS;
using OMK.Hunt;
using OMK.Spatial;
using OMK.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Camera hunt view — a spatial-computing HUD over the live feed (the
    /// RawImage under every screen does the video — this root stays
    /// transparent). Composition: <see cref="SpatialStatusBar"/> on top,
    /// <see cref="SpatialReticle"/> at centre, <see cref="DirectionalGuide"/>
    /// at the edge for off-screen targets, <see cref="TreasureIdentityIndicator"/>,
    /// <see cref="ProximityIndicator"/> and <see cref="MissionStatus"/>
    /// contextual lines, <see cref="DiscoveryOverlay"/> one-shot flourish
    /// and <see cref="ClaimInteraction"/> as the sole primary action.
    ///
    /// Progressive disclosure — exactly one <see cref="SpatialHudMode"/>
    /// at a time (Exploration → TargetAcquired → Discovered → Claimable);
    /// <see cref="UpdateSpatialHud"/> drives them all from the same
    /// filtered nav state the world markers use.
    /// </summary>
    public sealed class CameraHuntScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "CameraHunt";

        // Two markers nearer than this (px) declutter — keep the closer one.
        const float DeclutterPx = 64f;

        readonly IHuntService _hunt;
        readonly ISpatialProvider _spatial;
        readonly ScreenNavigator _nav;
        readonly OMK.Camera.ICameraService _camera;
        readonly WorldMarkerPool _markers;
        readonly WorldProjection.Settings _proj;
        readonly RectTransform _screenRoot;
        readonly bool _guidanceEnabled;
        readonly float _alignYawDeg;
        WorldProjection.Result _focusR;
        Vector2 _focusMPos, _focusMEdge;
        bool _focusValid;
        double _focusDist;
        bool _worldActive;
        float _camPitch;

        // HUD customization (cached from PlayerProfile on OnShown).
        bool _showArrows, _showDist, _scannerOn, _gridOn, _oracleOn;
        float _hudOpacity = 1f;
        CanvasGroup _hudGroup;
        Image _grid;
        // 3D relic layer over the feed (Phase 4 spatial foundation).
        readonly World3DLayer _world3d;
        readonly bool _ar3DEnabled;
        readonly float _ar3DScale;
        readonly float _ar3DMin, _ar3DMax, _groundDrop, _airborneElev, _markerAlignM;
        readonly SpatialIntelligence.CreatureScaleParams _scale;
        readonly CharacterLibrary _charLib = new CharacterLibrary();
        // Reused per-frame buffers — no allocations in the marker path.
        struct Cand
        {
            public int View;
            public double Dist;
            public WorldProjection.Result R;
            public CharacterProfile Profile;
            public float ProfElevDeg;   // creature elevation, world degrees
            public Vector3 ElevDir;     // creature placement dir (camera-local)
            public Vector3 MarkerDir;   // blended marker dir (camera-local)
        }
        readonly Cand[] _cands = new Cand[32];
        readonly WorldMarkerPool.Data[] _data;
        readonly Dictionary<string, string> _nameCache = new Dictionary<string, string>(16);

        // ── Spatial HUD 2.0 components (progressive disclosure) ──
        readonly SpatialStatusBar _statusBar;
        readonly SpatialReticle _hudReticle;
        readonly DirectionalGuide _guide;
        readonly TreasureIdentityIndicator _identity;
        readonly ProximityIndicator _proximity;
        readonly MissionStatus _mission;
        readonly DiscoveryOverlay _discovery;
        readonly ClaimInteraction _claim;
        SpatialHudMode _mode;

        string _targetId;
        float _anim;

        // ── Dev diagnostics (SpatialDiagnosticOverlay) ────────────
        readonly GpsService _gps;
        readonly SpatialDiagnosticOverlay _diag;
        readonly List<World3DLayer.ProxyDiag> _proxyBuf = new List<World3DLayer.ProxyDiag>(8);
        // Sim target — a synthetic treasure injected into the real
        // projection/3D pipeline; never touches production hunt data.
        HuntObject _simObj;
        HuntObjectView _simView;
        // Per-frame capture of the diagnosed target's marker points.
        string _diagWantId;
        Vector2 _diagMarkPos;
        bool _diagMarkOn;
        float _diagElev, _diagMkPitch;
        float _diagSimRelYaw;

        public string Id => ScreenId;
        public bool Stackable => true;

        public CameraHuntScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt, ISpatialProvider spatial,
            OMK.Camera.ICameraService camera, OMKConfiguration config, IGpsService gps = null)
        {
            _hunt = hunt;
            _spatial = spatial;
            _nav = nav;
            // Back (status-bar chevron or OS back) exits the hunt view to
            // the main page — never walks the stack into the Field Guide
            // mid-flow, and can never fall through to Application.Quit.
            nav.HomeOnBackId = ScreenId;
            _camera = camera;
            _gps = gps as GpsService;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            _screenRoot = screen;
            // Transparent root — the camera feed RawImage shows through.

            _proj = new WorldProjection.Settings
            {
                FovH = config != null ? config.markerCamFovH : 55f,
                FovV = config != null ? config.markerCamFovV : 70f,
                MinScale = config != null ? config.markerMinScale : 0.55f,
                MaxScale = config != null ? config.markerMaxScale : 1.15f,
                NearMeters = config != null ? config.markerNearMeters : 12f,
                FadeStartMeters = config != null ? config.markerFadeStartMeters : 50f,
                FadeEndMeters = config != null ? config.markerFadeEndMeters : 110f,
                EdgeMargin = config != null ? config.edgeIndicatorMargin : 48f
            };

            // Spatial lattice under the whole HUD — toggleable (HudGrid);
            // kept faint — the feed is the visual dominant.
            _grid = OMKTheme.SpriteImage(screen, "Grid", OMKTheme.Grid,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 0.62f, 0.30f, 0.28f), raycast: false);

            // 3D relic layer — its RawImage sits right above the grid,
            // below every HUD element. Objects are placed by the same
            // angular math as the markers, so alignment is by construction.
            _ar3DEnabled = config == null || config.ar3DLayerEnabled != 0;
            _ar3DScale = config != null ? config.ar3DRenderScale : 0.5f;
            _ar3DMin = config != null ? config.ar3DMinDistMeters : 3f;
            _ar3DMax = config != null ? config.ar3DMaxDistMeters : 60f;
            _groundDrop = config != null ? config.groundDropMeters : 1.5f;
            _airborneElev = config != null ? config.airborneElevDeg : 14f;
            _markerAlignM = config != null ? config.markerCreatureAlignMeters : 15f;
            _scale = new SpatialIntelligence.CreatureScaleParams
            {
                Min = config != null ? config.creatureScaleMin : 0.4f,
                Max = config != null ? config.creatureScaleMax : 3f,
                ReferenceMeters = config != null ? config.creatureScaleReferenceMeters : 10f,
                NearExponent = config != null ? config.creatureScaleNearExponent : 0.4f,
                FarExponent = config != null ? config.creatureScaleFarExponent : 0.55f,
                BoostStartMeters = config != null ? config.creatureNearBoostStartMeters : 12f,
                BoostEndMeters = config != null ? config.creatureNearBoostEndMeters : 4f,
                BoostGain = config != null ? config.creatureNearBoostGain : 1.15f
            };
            var w3dGo = new GameObject("OMKWorld3D");
            _world3d = w3dGo.AddComponent<World3DLayer>();
            RawImage w3dView = _world3d.AttachView(screen);
            w3dView.rectTransform.SetSiblingIndex(_grid.transform.GetSiblingIndex() + 1);

            // World-locked marker layer — full-stretch, markers anchored to
            // its center. Below HUD elements in draw order, above the feed.
            RectTransform markerLayer = OMKTheme.Rect(screen, "WorldMarkers",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int cap = Mathf.Clamp(config != null ? config.maxVisibleMarkers : 6, 1, 8);
            _markers = new WorldMarkerPool(markerLayer, cap,
                config != null ? config.projectionSmoothing : 14f);
            _data = new WorldMarkerPool.Data[cap];
            _guidanceEnabled = config == null || config.guidanceOverlayEnabled != 0;
            _alignYawDeg = config != null ? config.guidanceAlignYawDeg : 5f;

            // Spatial HUD 2.0 — glass language, progressive disclosure.
            // Draw order: status → guide → reticle → identity → proximity
            // → mission → discovery → claim (topmost, above the feed).
            _statusBar = new SpatialStatusBar(screen, nav);
            _guide = new DirectionalGuide(screen);
            _hudReticle = new SpatialReticle(screen);
            _identity = new TreasureIdentityIndicator(screen);
            _proximity = new ProximityIndicator(screen);
            _mission = new MissionStatus(screen);
            _discovery = new DiscoveryOverlay(screen);
            _claim = new ClaimInteraction(screen);
            _claim.OnClaim = () =>
            {
                OMKSound.Play(OMKSound.Sfx.Click, 0.7f);
                if (_targetId != null)
                    _hunt?.TryInteract(_targetId);
            };

            // Screen entrance + shared HUD-opacity group (one CanvasGroup).
            _hudGroup = UIEntrance.Attach(screen, slide: 26f,
                direction: Vector2.right).GetComponent<CanvasGroup>();

            // Dev-only spatial diagnostic overlay — inert in release builds.
            _diag = new SpatialDiagnosticOverlay();
            _diag.Build(screen, _world3d.transform);
            _diag.OnPlayerNudge = NudgeSimFix;
        }

        /// <summary>Overlay PLAYER± button — nudges the editor-simulated
        /// GPS fix along the sim bearing (no-op outside editor sim).</summary>
        void NudgeSimFix(double meters)
        {
            if (_gps == null || !_gps.IsSimulating) return;
            _gps.SetSimulatedFix(
                GeoMath.DestinationPoint(_gps.Current, _diag.SimBearing, meters),
                _diag.SimAcc);
        }

        public void OnShown()
        {
            _anim = 0f;
            _camera?.StartCameraFeed();
            if (_camera != null)
                _camera.EnhancementIntensity = PlayerProfile.CameraFx;
            _showArrows = PlayerProfile.HudArrows;
            _showDist = PlayerProfile.HudDistance;
            _scannerOn = PlayerProfile.HudScanner;
            _gridOn = PlayerProfile.HudGrid;
            _oracleOn = PlayerProfile.HudOracle;
            _hudOpacity = PlayerProfile.HudOpacity;
            if (_ar3DEnabled)
            {
                _world3d.Configure(_screenRoot.rect.size, _ar3DScale, _proj.FovH);
                for (int i = 0; i < CharacterCatalog.All.Count; i++)
                    _charLib.Prefetch(CharacterCatalog.All[i]);
            }
        }
        // Leaving the hunt view pauses the session — engine stops
        // evaluating discovery and firing reveals on whatever screen
        // the player lands on. Back used to look like "camera off but
        // still searching"; resuming is self-healing in Tick, which also
        // covers app foreground after OnApplicationPause's PauseHunt.
        public void OnHidden()
        {
            _camera?.StopCameraFeed();
            _markers?.Clear();
            _world3d?.Clear();
            _hunt?.PauseHunt();
        }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            _charLib.Tick();
            if (_hunt != null && _hunt.State == HuntState.Paused)
                _hunt.ResumeHunt();

            HuntObjectView? target = PickTarget();
            SpatialSnapshot snap = _spatial != null ? _spatial.Snapshot : default;
            bool hasFix = snap.HasPositionFix;
            _camPitch = snap.CameraPitchDegrees;

            // World-locked projection runs whenever position + heading are
            // known (virtual training fix counts). Without them the legacy
            // bearing-slide sigil stays as the fallback path.
            _worldActive = snap.HeadingValid && hasFix;

            // Which object the diagnostic overlay inspects — the sim
            // target while simming, else the focused treasure.
            _diagWantId = _diag != null && _diag.SimOn
                ? "DIAG-TARGET"
                : _targetId;

            UpdateWorldMarkers(snap, target, deltaTime);
            UpdateSpatialHud(snap, target, hasFix, deltaTime);
            ApplyHudPrefs();
            FeedDiagnostics(snap, target, deltaTime);
        }

        // ── Target selection: tracked object wins, else nearest ──

        HuntObjectView? PickTarget()
        {
            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            if (views == null)
                return null;

            // A player-tracked signal (discovery list / menu card) takes priority.
            string tracked = _nav?.TrackedObjectId;
            if (tracked != null)
            {
                for (int i = 0; i < views.Count; i++)
                {
                    HuntObjectView v = views[i];
                    if (v.Object.Id == tracked && v.State != DiscoveryState.Collected)
                    {
                        _targetId = v.Object.Id;
                        return v;
                    }
                }
                _nav.TrackedObjectId = null; // stale — collected or out of session
            }

            HuntObjectView? best = null;
            double bestDist = double.MaxValue;
            for (int i = 0; i < views.Count; i++)
            {
                HuntObjectView v = views[i];
                if (v.State == DiscoveryState.Collected || double.IsNaN(v.DistanceMeters))
                    continue;
                if (v.DistanceMeters < bestDist)
                {
                    bestDist = v.DistanceMeters;
                    best = v;
                }
            }
            _targetId = best.HasValue ? best.Value.Object.Id : null;
            return best;
        }

        // ── Spatial HUD 2.0 — progressive disclosure update ─────────

        /// <summary>
        /// Maps the focused target + sensor state onto the four
        /// presentation modes. One mode at a time — never everything.
        /// </summary>
        SpatialHudMode ResolveMode(HuntObjectView? target, bool accuracyOk)
        {
            if (!target.HasValue || double.IsNaN(target.Value.DistanceMeters))
                return SpatialHudMode.Exploration;
            switch (target.Value.State)
            {
                case DiscoveryState.ClaimPending:
                    return SpatialHudMode.Claimable;
                case DiscoveryState.Discoverable:
                    return accuracyOk ? SpatialHudMode.Claimable : SpatialHudMode.Discovered;
                case DiscoveryState.Hidden:
                case DiscoveryState.Collected:
                    return SpatialHudMode.Exploration;
                default:
                    return SpatialHudMode.TargetAcquired;
            }
        }

        void UpdateSpatialHud(SpatialSnapshot snap, HuntObjectView? target, bool hasFix, float dt)
        {
            HuntSettings hs = _hunt?.Settings;
            float gate = hs != null ? hs.requiredAccuracyMeters : 20f;
            bool accuracyOk = hasFix && snap.HorizontalAccuracyMeters <= gate;

            SpatialHudMode mode = ResolveMode(target, accuracyOk);
            if (mode != _mode)
            {
                // Discovery flourish fires once on the rise into
                // Discovered — never on state churn back and forth.
                if (mode >= SpatialHudMode.Discovered && _mode < SpatialHudMode.Discovered
                    && target.HasValue)
                {
                    _discovery.Trigger(CachedName(target.Value.Object));
                    OMKSound.Play(OMKSound.Sfx.Reveal, 0.5f);
                }
                _mode = mode;
            }

            bool focused = mode >= SpatialHudMode.TargetAcquired;
            float prox01 = 0f;
            if (target.HasValue)
            {
                double range = hs != null ? hs.searchRadiusMeters : 100f;
                prox01 = Mathf.Clamp01(1f - (float)(target.Value.DistanceMeters / System.Math.Max(range, 1f)));
            }
            bool aligned = _focusValid && _focusR.OnScreen
                && Mathf.Abs(_focusR.RelBearingDeg) <= _alignYawDeg;

            // TOP — spatial status line.
            _statusBar.Set(hasFix, snap.IsVirtualFix, snap.HorizontalAccuracyMeters,
                snap.HeadingValid, snap.HeadingTrueDegrees,
                snap.CameraFeedActive, snap.GyroscopeActive,
                snap.HeadingValid, _camera != null ? _camera.EnhancementBoost : 0f);

            // CENTRE — reticle + acquisition brackets.
            _hudReticle.Set(focused, aligned, dt);

            // EDGE — guidance chevron / acquisition bracket (authoritative
            // projection output, smoothed inside the component).
            bool guideOn = _guidanceEnabled && _worldActive && _focusValid;
            _guide.Set(guideOn, _focusR.OnScreen, _focusMPos, _focusMEdge,
                aligned, prox01, dt);
            // Subtle 3D trail on the floor — same filtered nav state,
            // real target distance so the path reaches out as far as
            // the target actually is.
            float yawClamp = Mathf.Max(4f, _proj.FovH * 0.5f - 6f);
            _world3d.SetNavTrail(guideOn && _ar3DEnabled && _focusDist > 2.5,
                _focusValid ? _focusR.RelBearingDeg : 0f, (float)_focusDist,
                _camPitch, yawClamp,
                aligned ? OMKTheme.Ok : SpatialHud.Cyan, dt);

            // TARGET IDENTITY — eyebrow / name / distance.
            bool idShow = focused && target.HasValue;
            _identity.Set(idShow,
                mode >= SpatialHudMode.Discovered ? "RELIC IDENTIFIED" : "TARGET ACQUIRED",
                mode >= SpatialHudMode.Discovered ? SpatialHud.Orange : SpatialHud.Cyan,
                idShow ? CachedName(target.Value.Object) : "",
                idShow ? (float)target.Value.DistanceMeters : 0f,
                prox01, _showDist, dt);

            // PROXIMITY — sensor failures only; markers are absent in both
            // cases, so the line can never collide with a marker. The
            // "in range but weak GPS" reason rides the marker's own chip.
            bool proxShow = true; string proxLabel; Color proxColor;
            if (!hasFix)
            {
                proxLabel = "NO GPS FIX"; proxColor = OMKTheme.Danger;
            }
            else if (!snap.HeadingValid)
            {
                proxLabel = "CALIBRATING…"; proxColor = SpatialHud.Faint;
            }
            else
            {
                proxShow = false; proxLabel = ""; proxColor = SpatialHud.Faint;
            }
            _proximity.Set(proxShow, proxLabel, proxColor, dt);

            // CLAIM — primary action exists only in Claimable mode.
            bool claiming = idShow && target.Value.State == DiscoveryState.ClaimPending;
            float claim01 = claiming ? target.Value.ClaimProgress01 : 0f;
            bool armed = mode == SpatialHudMode.Claimable && !claiming;
            string claimLabel = claiming
                ? "CLAIMING " + Mathf.RoundToInt(claim01 * 100f) + "%"
                : "COLLECT";
            _claim.Set(mode == SpatialHudMode.Claimable, armed, claimLabel, claim01, dt);
            if (claiming)
                OMKSound.ClaimTick();

            // BOTTOM — mission line.
            int found = 0, total = 0;
            IReadOnlyList<HuntObjectView> vs = _hunt?.Views;
            if (vs != null)
            {
                total = vs.Count;
                for (int i = 0; i < vs.Count; i++)
                    if (vs[i].State == DiscoveryState.Collected) found++;
            }
            Storyline sl = StorylineRegistry.Current;
            _mission.Tick(dt,
                sl != null ? (sl.NarrativeTitle ?? sl.DisplayName).ToUpperInvariant() : "OMK HUNT",
                found, total);

            _discovery.Tick(dt);
        }

        /// <summary>
        /// Applies the persisted HUD preferences: lattice grid, distances,
        /// guidance, scanner breathing and overall HUD opacity.
        /// </summary>
        void ApplyHudPrefs()
        {
            _grid.enabled = _gridOn;
            _markers.ShowDistances = _showDist;
            _guide.Visible = _showArrows;
            _mission.Visible = _oracleOn;
            _hudReticle.ScannerOn = _scannerOn;
            // The entrance owns the CanvasGroup alpha for its first ~0.3 s.
            if (_hudGroup != null && _anim > 0.4f)
                _hudGroup.alpha = _hudOpacity;
        }

        // ── World-locked markers ─────────────────────────────────────

        /// <summary>
        /// Projects every in-range hunt object through <see cref="WorldProjection"/>
        /// into the pooled marker layer. Candidates are distance-sorted and
        /// decluttered before slots are assigned — the focused/tracked target
        /// gets the brighter styling. Falls back cleanly to the sigil when
        /// heading or position is unknown.
        /// </summary>
        void UpdateWorldMarkers(SpatialSnapshot snap, HuntObjectView? target, float dt)
        {
            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            if (!_worldActive || views == null)
            {
                if (_worldActive != _wasWorldActive || views == null)
                {
                    _markers.Clear();
                    _world3d.Clear();
                }
                _wasWorldActive = _worldActive;
                return;
            }
            _wasWorldActive = true;

            Vector2 size = _screenRoot.rect.size;
            WorldProjection.Settings proj = _proj;

            // ONE camera attitude for every transform this frame — the
            // authoritative snapshot quaternion, or a yaw+pitch Euler
            // for dev sim overrides (zero-roll camera convention, same
            // construction OrientationFusion documents).
            bool simActive = SpatialDiagnosticOverlay.Active && _diag.SimOn;
            Quaternion attUse = snap.DeviceAttitude;
            if (simActive && (_diag.SimHeading.HasValue || _diag.SimPitch.HasValue))
            {
                float az = _diag.SimHeading ?? snap.HeadingTrueDegrees;
                float pitch = _diag.SimPitch ?? snap.CameraPitchDegrees;
                attUse = Quaternion.Euler(-pitch, az, 0f);
            }

            // Distance-sorted candidates, nearest first (insertion sort —
            // the session roster is a handful of objects).
            _focusValid = false;
            int candCount = 0;
            for (int i = 0; i < views.Count && candCount < _cands.Length; i++)
            {
                HuntObjectView v = views[i];
                if (v.State == DiscoveryState.Collected)
                {
                    // Freshly collected → let the creature celebrate & vanish.
                    _world3d.NotifyCollected(v.Object.Id);
                    continue;
                }
                if (v.State == DiscoveryState.Hidden || double.IsNaN(v.DistanceMeters))
                    continue;
                WorldProjection.Result r = WorldProjection.Project(
                    snap.Position, v.Object.Position,
                    attUse, proj, size);
                if (!r.Valid)
                    continue;

                // Marker↔creature alignment: both directions come out of
                // the SAME camera transform — far targets keep the marker
                // on the geographic bearing point; closing in blends its
                // elevation onto the creature's, so aiming at the marker
                // IS aiming at the treasure. The geographic position is
                // never touched.
                CharacterProfile cp = CharacterCatalog.For(v.Object);
                float profElev = r.GeoElevDeg;
                if (_ar3DEnabled)
                    profElev = (float)SpatialIntelligence.ProfileElevationDeg(
                        cp.Placement, v.DistanceMeters,
                        _groundDrop, _airborneElev);
                float blendElev = Mathf.Lerp(r.GeoElevDeg, profElev,
                    (float)SpatialIntelligence.MarkerAlignBlend(
                        v.DistanceMeters, _markerAlignM));
                Vector3 elevDir = WorldProjection.CameraLocalDir(
                    r.BearingDeg, profElev, attUse);
                Vector3 markerDir = WorldProjection.CameraLocalDir(
                    r.BearingDeg, blendElev, attUse);

                if (target.HasValue && v.Object.Id == target.Value.Object.Id)
                {
                    _focusR = r;
                    _focusValid = true;
                    _focusDist = v.DistanceMeters;
                    WorldProjection.ProjectCamDir(markerDir, proj, size,
                        out _focusMPos, out _focusMEdge, out _, out _);
                }

                int j = candCount++;
                while (j > 0 && _cands[j - 1].Dist > v.DistanceMeters)
                {
                    _cands[j] = _cands[j - 1];
                    j--;
                }
                _cands[j].View = i;
                _cands[j].Dist = v.DistanceMeters;
                _cands[j].R = r;
                _cands[j].Profile = cp;
                _cands[j].ProfElevDeg = profElev;
                _cands[j].ElevDir = elevDir;
                _cands[j].MarkerDir = markerDir;
            }

            // Dev sim target — a synthetic treasure running through the
            // REAL projection/marker/3D pipeline (View index −1 resolves
            // to _simView in the emit loop). No production data touched.
            if (simActive && snap.HasPositionFix && candCount < _cands.Length)
            {
                if (_simObj == null)
                    _simObj = new HuntObject
                    {
                        Id = "DIAG-TARGET",
                        DisplayName = "DIAG TARGET",
                        DiscoveryRadiusMeters = 15f,
                        RewardPoints = 50,
                        Tier = "DIAG"
                    };
                _simObj.Position = GeoMath.DestinationPoint(
                    snap.Position, _diag.SimBearing, _diag.SimDist);
                _simView = new HuntObjectView(_simObj, DiscoveryState.Discoverable,
                    _diag.SimDist, _diag.SimBearing, 0f, true, 0f);
                WorldProjection.Result r = WorldProjection.Project(
                    snap.Position, _simObj.Position, attUse, proj, size);
                _diagSimRelYaw = r.Valid ? r.RelBearingDeg : 0f;
                if (r.Valid)
                {
                    CharacterProfile cp = CharacterCatalog.For(_simObj);
                    float profElev = r.GeoElevDeg;
                    if (_ar3DEnabled)
                        profElev = (float)SpatialIntelligence.ProfileElevationDeg(
                            cp.Placement, _diag.SimDist,
                            _groundDrop, _airborneElev);
                    float blendElev = Mathf.Lerp(r.GeoElevDeg, profElev,
                        (float)SpatialIntelligence.MarkerAlignBlend(
                            _diag.SimDist, _markerAlignM));
                    int j = candCount++;
                    while (j > 0 && _cands[j - 1].Dist > _diag.SimDist)
                    {
                        _cands[j] = _cands[j - 1];
                        j--;
                    }
                    _cands[j].View = -1;
                    _cands[j].Dist = _diag.SimDist;
                    _cands[j].R = r;
                    _cands[j].Profile = cp;
                    _cands[j].ProfElevDeg = profElev;
                    _cands[j].ElevDir = WorldProjection.CameraLocalDir(
                        r.BearingDeg, profElev, attUse);
                    _cands[j].MarkerDir = WorldProjection.CameraLocalDir(
                        r.BearingDeg, blendElev, attUse);
                }
            }

            // Emit up to pool capacity, decluttering overlaps.
            int emit = 0;
            for (int i = 0; i < candCount && emit < _data.Length; i++)
            {
                HuntObjectView v = _cands[i].View >= 0 ? views[_cands[i].View] : _simView;
                WorldProjection.Result r = _cands[i].R;
                // Blended marker point — same camera transform, its
                // direction eased toward the creature's elevation at
                // close range.
                WorldProjection.ProjectCamDir(_cands[i].MarkerDir, proj, size,
                    out Vector2 mScreen, out Vector2 mEdge, out _, out _);
                Vector2 at = r.OnScreen ? mScreen : mEdge;

                bool cluttered = false;
                for (int e = 0; e < emit; e++)
                {
                    Vector2 o = _data[e].OnScreen ? _data[e].Pos : _data[e].EdgePos;
                    if (Mathf.Abs(o.x - at.x) < DeclutterPx && Mathf.Abs(o.y - at.y) < DeclutterPx)
                    {
                        cluttered = true;
                        break;
                    }
                }
                if (cluttered)
                    continue;

                bool revealed = v.State == DiscoveryState.Discoverable
                    || v.State == DiscoveryState.ClaimPending;
                bool focused = target.HasValue && v.Object.Id == target.Value.Object.Id;
                // In-range but the accuracy gate blocks the claim — the
                // marker itself explains why, exactly where the eye is.
                float accGate = _hunt?.Settings != null ? _hunt.Settings.requiredAccuracyMeters : 20f;
                bool weakGps = v.State == DiscoveryState.Discoverable
                    && snap.HorizontalAccuracyMeters > accGate;

                _data[emit].Id = v.Object.Id;
                _data[emit].Name = revealed ? CachedName(v.Object) : Terminology.T(StorylineRegistry.Current, "unknownSignal");
                _data[emit].Chip = weakGps
                    ? "WEAK GPS"
                    : revealed ? v.Object.Tier : OMKTheme.StateLabel(v.State);
                _data[emit].ChipBg = focused
                    ? OMKTheme.Accent
                    : new Color(OMKTheme.AccentDim.r, OMKTheme.AccentDim.g, OMKTheme.AccentDim.b, 0.5f);
                _data[emit].Accent = OMKTheme.StateColor(v.State);
                _data[emit].Rarity = RarityColor(v.Object.RewardPoints);
                _data[emit].DistMeters = v.DistanceMeters;
                _data[emit].BearingDeg = (float)v.BearingDegrees;
                _data[emit].Pos = mScreen;
                _data[emit].EdgePos = mEdge;
                _data[emit].OnScreen = r.OnScreen;
                _data[emit].EdgeDir = r.EdgeDirX;
                _data[emit].Scale = r.Scale;
                _data[emit].Alpha = r.Alpha;
                _data[emit].Focused = focused;
                emit++;

                // Capture the diagnosed target's marker points.
                if (v.Object.Id == _diagWantId)
                {
                    _diagMarkPos = at;
                    _diagMarkOn = r.OnScreen;
                    _diagElev = _cands[i].ProfElevDeg;
                    _diagMkPitch = Mathf.Asin(Mathf.Clamp(
                        _cands[i].MarkerDir.y, -1f, 1f)) * Mathf.Rad2Deg;
                }

                // 3D creature — same camera transform the marker used,
                // placed per its profile (Grounded on the estimated floor,
                // Floating on the horizon). On-screen only; edge/behind
                // targets keep their UI marker alone.
                if (_ar3DEnabled)
                {
                    CharacterProfile cp = _cands[i].Profile;
                    float dd = (float)SpatialIntelligence.DisplayDistanceMeters(
                        v.DistanceMeters, _ar3DMin, _ar3DMax);
                    // Distance-aware scale — the creature LOOMS on approach
                    // (apparent size grows), bounded and pop-free. Visual
                    // only; the geographic anchor is untouched.
                    float ws = (float)SpatialIntelligence.CreatureScale(dd, _scale);
                    _world3d.Set(emit - 1, r.OnScreen, v.Object.Id, cp,
                        _cands[i].ElevDir, dd, ws,
                        RarityColor(v.Object.RewardPoints), v.State);
                    // Late-resolving async load → bind when it lands.
                    if (_world3d.NeedsModel(v.Object.Id)
                        && _charLib.TryGet(cp.CharacterId, out GameObject pf, out AnimationClip[] clips))
                        _world3d.AssignModel(v.Object.Id, cp, pf, clips);
                }
            }

            for (int i = emit; i < _data.Length; i++)
                _world3d.Set(i, false, null, default, Vector3.forward, 0f, 0f, default, default);

            _markers.Apply(_data, emit, dt);
        }

        // ── Dev diagnostics feed ──────────────────────────────────

        /// <summary>
        /// Pushes one value-type frame into the SpatialDiagnosticOverlay
        /// each tick; the overlay refreshes its panel/log at ~2Hz. All
        /// reads are on already-computed values — no extra math beyond a
        /// proxy describe and one camera projection for the focus slot.
        /// </summary>
        void FeedDiagnostics(SpatialSnapshot snap, HuntObjectView? target, float dt)
        {
            if (_diag == null) return;

            var f = new SpatialDiagnosticOverlay.Frame
            {
                GpsStatus = _gps != null ? _gps.Status.ToString() : "—",
                HasPlayer = snap.HasPositionFix,
                Player = snap.Position,
                Virtual = snap.IsVirtualFix,
                Accuracy = snap.HorizontalAccuracyMeters,
                FixAge = snap.SecondsSinceFix,
                LastAccepted = _gps != null ? _gps.LastAcceptedFix : null,
                LastRejected = _gps != null ? _gps.LastRejectedFix : null,
                Heading = snap.HeadingTrueDegrees,
                CamPitch = snap.CameraPitchDegrees
            };

            // NAV block — sim view while simming, else the focused target.
            if (_diag.SimOn && _simObj != null)
            {
                f.HasTarget = true;
                f.Target = _simObj.Position;
                f.Distance = _diag.SimDist;
                f.Bearing = _diag.SimBearing;
                f.RelYaw = _diagSimRelYaw; // authoritative projection, not heading subtraction
                f.ProxState = "SIM";
            }
            else if (target.HasValue && !double.IsNaN(target.Value.DistanceMeters)
                && target.Value.State != DiscoveryState.Collected)
            {
                HuntObjectView v = target.Value;
                f.HasTarget = true;
                f.Target = v.Object.Position;
                f.Distance = v.DistanceMeters;
                f.Bearing = v.BearingDegrees;
                f.RelYaw = v.RelativeHeadingDegrees;
                f.ProxState = v.State.ToString();
            }
            f.Elev3d = _diagElev;
            f.MarkerPitch = _diagMkPitch;
            f.MarkerView = _diagMarkPos;
            f.MarkerOnScreen = _diagMarkOn;

            // 3D block — the proxy owning the diagnosed object.
            if (_ar3DEnabled && _world3d != null && _diagWantId != null)
            {
                _world3d.DescribeProxies(_proxyBuf);
                for (int i = 0; i < _proxyBuf.Count; i++)
                {
                    World3DLayer.ProxyDiag p = _proxyBuf[i];
                    if (p.OwnerId != _diagWantId) continue;
                    f.HasProxy = true;
                    f.ProxyPos = p.ProxyPos;
                    f.ModelPos = p.ModelPos;
                    f.BoundsCenter = p.BoundsCenter;
                    f.BoundsSize = p.BoundsSize;
                    f.CamToProxy = p.CamToProxy;
                    f.Scale = p.Scale;
                    f.ModelActive = p.ModelActive;
                    f.RendererVisible = p.RendererVisible;
                    f.Clip = p.Clip;
                    f.Mood = p.Mood;
                    f.CharOnScreen = _world3d.WorldToView(p.ModelPos, out Vector2 cv);
                    f.CharView = cv;
                    break;
                }
            }

            _diag.Push(in f);
            _diag.Tick(dt, _world3d);
        }


        /// <summary>Rarity tint from reward points (heuristic thresholds).</summary>
        static Color RarityColor(int points)
        {
            if (points >= 200) return new Color(0.75f, 0.45f, 1.00f, 1f); // epic — violet
            if (points >= 75) return OMKTheme.AccentBright;               // rare — bright orange
            return OMKTheme.Info;                                          // common — blue
        }

        bool _wasWorldActive;

        /// <summary>Stable uppercase name per object — storyline name when
        /// the active storyline claims this id, else the engine name.
        /// No per-frame string allocs.</summary>
        string CachedName(HuntObject obj)
        {
            if (!_nameCache.TryGetValue(obj.Id, out string name))
            {
                name = (StorylineRegistry.RelicName(obj, StorylineRegistry.Current)
                    ?? obj.DisplayName).ToUpperInvariant();
                _nameCache[obj.Id] = name;
            }
            return name;
        }
    }
}
