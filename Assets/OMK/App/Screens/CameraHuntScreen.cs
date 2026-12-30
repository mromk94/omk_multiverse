using System.Collections.Generic;
using System.Text;
using OMK.App.Story;
using OMK.Core;
using OMK.Hunt;
using OMK.Spatial;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Camera hunt view: a camera-space overlay on the live feed (the
    /// RawImage under every screen does the video — this root stays
    /// transparent). A center reticle, a bobbing treasure sigil that
    /// slides toward the target's bearing, a turn-arrow at the screen
    /// edge when the target is off-axis, distance + claim progress ring,
    /// a GPS accuracy chip and the COLLECT button.
    ///
    /// The sigil is an overlay anchored to SCREEN space — it is not a
    /// world-anchored 3D object and never pretends to be one: it encodes
    /// bearing horizontally and fades out of view off-axis.
    /// </summary>
    public sealed class CameraHuntScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "CameraHunt";

        // Field-of-view cone inside which the sigil slides across the center.
        const float SigilConeDeg = 45f;
        const float SigilTravel = 250f;
        // Two markers nearer than this (px) declutter — keep the closer one.
        const float DeclutterPx = 64f;

        readonly IHuntService _hunt;
        readonly ISpatialProvider _spatial;
        readonly ScreenNavigator _nav;
        readonly OMK.Camera.ICameraService _camera;
        readonly StringBuilder _sb = new StringBuilder(160);
        readonly WorldMarkerPool _markers;
        readonly WorldProjection.Settings _proj;
        readonly RectTransform _screenRoot;
        // Guidance arrow orbiting the reticle toward the focused target.
        readonly Image _guideArrow;
        readonly RectTransform _guideArrowRect;
        readonly TMP_Text _alignChip;
        readonly bool _guidanceEnabled;
        readonly float _alignYawDeg;
        WorldProjection.Result _focusR;
        bool _focusValid;
        double _focusDist;
        float _guideT;
        float _guideZ;
        bool _worldActive;

        // HUD customization (cached from PlayerProfile on OnShown).
        bool _showArrows, _showDist, _scannerOn, _gridOn, _oracleOn;
        float _hudOpacity = 1f;
        CanvasGroup _hudGroup;
        Image _grid;
        // 3D relic layer over the feed (Phase 4 spatial foundation).
        readonly World3DLayer _world3d;
        readonly bool _ar3DEnabled;
        readonly float _ar3DScale;
        readonly float _ar3DMin, _ar3DMax, _groundDrop, _airborneElev;
        readonly CharacterLibrary _charLib = new CharacterLibrary();
        RectTransform _reticleSpin;
        Image _reticleDot;
        TMP_Text _pBrg, _pTurn, _pSigPct, _pDist, _pState;
        Image _pSigFill;
        // Reused per-frame buffers — no allocations in the marker path.
        struct Cand { public int View; public double Dist; public WorldProjection.Result R; }
        readonly Cand[] _cands = new Cand[32];
        readonly WorldMarkerPool.Data[] _data;
        readonly Dictionary<string, string> _nameCache = new Dictionary<string, string>(16);

        readonly RectTransform _reticle;
        readonly RectTransform _sigil;
        RectTransform _sigilOrbit;
        readonly Image _sigilGlow;
        readonly TMP_Text _sigilName;
        readonly TMP_Text _sigilDist;
        readonly Image _edgeArrow;
        readonly TMP_Text _distance;
        readonly TMP_Text _hint;
        readonly Image _progress;
        readonly Button _collect;
        readonly TMP_Text _collectLabel;
        readonly Image _collectBg;
        // Assigned inside BuildTopBar — methods can't write readonly fields.
        TMP_Text _gpsChip;
        TMP_Text _headingChip;
        TMP_Text _targetChip;
        SignalTicker _oracle;
        TMP_Text _visionChip;
        OracleWisp _wisp;
        DiscoveryState? _lastOracleState;

        readonly TMP_Text[] _tapeLabels = new TMP_Text[4];
        readonly RectTransform[] _tapeRects = new RectTransform[4];
        static readonly string[] TapeNames = { "N", "E", "S", "W" };
        static readonly float[] TapeBearings = { 0f, 90f, 180f, 270f };
        const float TapeHalfWidth = 210f;
        const float TapeFovDeg = 60f;
        RectTransform _scanline;

        string _targetId;
        float _anim;

        public string Id => ScreenId;
        public bool Stackable => true;

        public CameraHuntScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt, ISpatialProvider spatial,
            OMK.Camera.ICameraService camera, OMKConfiguration config)
        {
            _hunt = hunt;
            _spatial = spatial;
            _nav = nav;
            _camera = camera;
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

            OMKTheme.HudFrame(screen);
            // Spatial lattice under the whole HUD — toggleable (HudGrid).
            _grid = OMKTheme.SpriteImage(screen, "Grid", OMKTheme.Grid,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 0.62f, 0.30f, 0.5f), raycast: false);

            // 3D relic layer — its RawImage sits right above the grid,
            // below every HUD element. Objects are placed by the same
            // angular math as the markers, so alignment is by construction.
            _ar3DEnabled = config == null || config.ar3DLayerEnabled != 0;
            _ar3DScale = config != null ? config.ar3DRenderScale : 0.5f;
            _ar3DMin = config != null ? config.ar3DMinDistMeters : 3f;
            _ar3DMax = config != null ? config.ar3DMaxDistMeters : 60f;
            _groundDrop = config != null ? config.groundDropMeters : 1.5f;
            _airborneElev = config != null ? config.airborneElevDeg : 14f;
            var w3dGo = new GameObject("OMKWorld3D");
            _world3d = w3dGo.AddComponent<World3DLayer>();
            RawImage w3dView = _world3d.AttachView(screen);
            w3dView.rectTransform.SetSiblingIndex(_grid.transform.GetSiblingIndex() + 1);

            BuildTopBar(screen, nav);
            BuildSidePanel(screen);
            BuildCompassTape(screen);
            _scanline = OMKTheme.Scanline(screen, "Scanline",
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.10f));
            _reticle = BuildReticle(screen);

            var sigil = BuildSigil(screen);
            _sigil = sigil.Root;
            _sigilGlow = sigil.Glow;
            _sigilName = sigil.Name;
            _sigilDist = sigil.Dist;

            _edgeArrow = BuildEdgeArrow(screen);

            // World-locked marker layer — full-stretch, markers anchored to
            // its center. Below the readouts/buttons in draw order, above
            // the feed, reticle and legacy sigil.
            RectTransform markerLayer = OMKTheme.Rect(screen, "WorldMarkers",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int cap = Mathf.Clamp(config != null ? config.maxVisibleMarkers : 6, 1, 8);
            _markers = new WorldMarkerPool(markerLayer, cap,
                config != null ? config.projectionSmoothing : 14f);
            _data = new WorldMarkerPool.Data[cap];
            _guidanceEnabled = config == null || config.guidanceOverlayEnabled != 0;
            _alignYawDeg = config != null ? config.guidanceAlignYawDeg : 5f;

            // Guidance arrow — orbits the reticle, points at the focused
            // target (or its rim position when off-screen/behind).
            _guideArrowRect = OMKTheme.Center(screen, "GuideArrow", 0f, 240f, 44f, 34f);
            _guideArrow = _guideArrowRect.gameObject.AddComponent<Image>();
            _guideArrow.sprite = OMKTheme.Arrow;
            _guideArrow.color = OMKTheme.Accent;
            _guideArrow.raycastTarget = false;
            _alignChip = OMKTheme.TextAt(screen, "AlignChip", "ON TARGET",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-110f, 190f), new Vector2(110f, 226f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Ok, FontStyles.Bold, 2f);
            _guideArrowRect.gameObject.SetActive(false);
            _alignChip.gameObject.SetActive(false);

            var readout = BuildProgressAndReadout(screen);
            _progress = readout.Progress;
            _distance = readout.Distance;
            _hint = readout.Hint;

            var collect = BuildCollect(screen);
            _collect = collect.Button;
            _collectLabel = collect.Label;
            _collectBg = collect.Bg;

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.Margin, 166f), new Vector2(-OMKTheme.Margin, 212f)));

            _wisp = OracleWisp.Attach(screen, new Vector2(-255f, -360f));

            // Discovery-state chip — sits just above the oracle strip.
            _pState = OMKTheme.TextAt(screen, "StateChip", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-140f, 224f), new Vector2(140f, 258f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 2f);

            // Screen entrance + shared HUD-opacity group (one CanvasGroup).
            _hudGroup = UIEntrance.Attach(screen, slide: 26f,
                direction: Vector2.right).GetComponent<CanvasGroup>();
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
        public void OnHidden() { _camera?.StopCameraFeed(); _markers?.Clear(); _world3d?.Clear(); }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            _charLib.Tick();

            HuntObjectView? target = PickTarget();
            SpatialSnapshot snap = _spatial != null ? _spatial.Snapshot : default;
            bool hasFix = snap.HasPositionFix;

            // World-locked projection runs whenever position + heading are
            // known (virtual training fix counts). Without them the legacy
            // bearing-slide sigil stays as the fallback path.
            _worldActive = snap.HeadingValid && hasFix;

            UpdateChips(snap, target);
            UpdateReticle(target, hasFix);
            UpdateSigil(target);
            UpdateEdgeArrow(target);
            UpdateWorldMarkers(snap, target, deltaTime);
            UpdateGuidance(deltaTime);
            UpdateCollect(target, snap);
            UpdateCompassTape(snap);
            UpdateScanline();
            UpdateSidePanel(target);
            ApplyHudPrefs();

            DiscoveryState? state = target.HasValue ? target.Value.State : (DiscoveryState?)null;
            _oracle.SetContent(OMKVoice.Say(OracleScript.CameraHunt(state, StorylineRegistry.Current)));
            if (state != _lastOracleState)
            {
                _lastOracleState = state;
                _wisp?.Say(OracleScript.Bark(state));
            }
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

        // ── Top bar ─────────────────────────────────────────────────

        void BuildTopBar(RectTransform screen, ScreenNavigator nav)
        {
            // Back chip — top left.
            RectTransform backRect = OMKTheme.Center(screen, "Back", -268f, 736f, 176f, 64f);
            var backImg = backRect.gameObject.AddComponent<Image>();
            backImg.sprite = OMKTheme.Box;
            backImg.type = Image.Type.Sliced;
            backImg.color = OMKTheme.Scrim;
            backImg.raycastTarget = true;
            var back = backRect.gameObject.AddComponent<Button>();
            back.targetGraphic = backImg;
            back.onClick.AddListener(() => nav.Back());
            TMP_Text backLabel = OMKTheme.Text(backRect, "Label", "< MENU", OMKTheme.Body,
                TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            OMKTheme.StretchFill(backLabel.rectTransform);

            // Heading chip — top right.
            _headingChip = OMKTheme.TextAt(screen, "HeadingChip", "---°",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-220f, -40f), new Vector2(-OMKTheme.Margin, -104f),
                OMKTheme.Body, TextAlignmentOptions.MidlineRight, OMKTheme.Info, FontStyles.Bold, 1f);

            // Target name chip — top center.
            _targetChip = OMKTheme.TextAt(screen, "TargetChip", "SCANNING…",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-160f, -40f), new Vector2(160f, -104f),
                OMKTheme.Body, TextAlignmentOptions.Midline, OMKTheme.TextPrimary, FontStyles.Bold, 2f);

            // GPS accuracy chip — below back button.
            _gpsChip = OMKTheme.TextAt(screen, "GpsChip", "GPS —",
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(OMKTheme.Margin, -120f), new Vector2(OMKTheme.Margin + 180f, -160f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Bold, 1f);

            // Vision boost chip — lights up when low-light enhancement is working.
            _visionChip = OMKTheme.TextAt(screen, "VisionChip", "",
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(OMKTheme.Margin, -168f), new Vector2(OMKTheme.Margin + 260f, -204f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextDisabled, FontStyles.Bold, 1f);
        }

        void UpdateChips(SpatialSnapshot snap, HuntObjectView? target)
        {
            float hdg = snap.HeadingTrueDegrees % 360f;
            if (hdg < 0f) hdg += 360f;
            _headingChip.text = snap.HeadingValid ? hdg.ToString("000") + "°" : "---°";

            if (snap.IsVirtualFix)
            {
                _gpsChip.text = "TRAINING  NO GPS";
                _gpsChip.color = OMKTheme.Info;
            }
            else if (!snap.HasPositionFix)
            {
                _gpsChip.text = "GPS  NO FIX";
                _gpsChip.color = OMKTheme.Danger;
            }
            else
            {
                float acc = snap.HorizontalAccuracyMeters;
                _sb.Length = 0;
                _sb.Append("GPS  ±").Append(acc.ToString("F0")).Append('m');
                _gpsChip.text = _sb.ToString();
                HuntSettings s = _hunt?.Settings;
                float gate = s != null ? s.requiredAccuracyMeters : 20f;
                _gpsChip.color = acc <= gate ? OMKTheme.Ok : OMKTheme.Accent;
            }

            float boost = _camera != null ? _camera.EnhancementBoost : 0f;
            if (boost > 0.1f)
            {
                _visionChip.text = "VISION +" + Mathf.RoundToInt(boost * 100f) + "%";
                _visionChip.color = OMKTheme.Info;
            }
            else
            {
                _visionChip.text = "VISION STD";
                _visionChip.color = OMKTheme.TextDisabled;
            }

            _targetChip.text = target.HasValue ? CachedName(target.Value.Object) : "SCANNING…";
        }

        // ── Compass tape: cardinal letters slide across under the bar ──

        void BuildCompassTape(RectTransform screen)
        {
            OMKTheme.HBar(screen, "TapeRule", 0f, 640f, TapeHalfWidth * 2f + 60f, 2f, OMKTheme.Stroke);
            for (int i = 0; i < 4; i++)
            {
                TMP_Text label = OMKTheme.TextAt(screen, "Tape" + TapeNames[i], TapeNames[i],
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-30f, -150f), new Vector2(30f, -118f),
                    OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 1f);
                _tapeLabels[i] = label;
                _tapeRects[i] = label.rectTransform;
            }
            // Center caret — fixed, marks where the nose points.
            var caret = OMKTheme.Center(screen, "TapeCaret", 0f, 672f, 4f, 14f);
            var caretImg = caret.gameObject.AddComponent<Image>();
            caretImg.color = OMKTheme.Accent;
            caretImg.raycastTarget = false;
        }

        void UpdateCompassTape(SpatialSnapshot snap)
        {
            for (int i = 0; i < 4; i++)
            {
                if (!snap.HeadingValid)
                {
                    _tapeLabels[i].gameObject.SetActive(false);
                    continue;
                }
                float rel = WrapDeg(TapeBearings[i] - snap.HeadingTrueDegrees);
                bool show = Mathf.Abs(rel) <= TapeFovDeg;
                _tapeLabels[i].gameObject.SetActive(show);
                if (!show)
                    continue;
                float x = rel / TapeFovDeg * TapeHalfWidth;
                Vector2 p = _tapeRects[i].anchoredPosition;
                _tapeRects[i].anchoredPosition = new Vector2(x, p.y);
                float edge = 1f - Mathf.Abs(rel) / TapeFovDeg;
                var c = OMKTheme.TextSecondary;
                _tapeLabels[i].color = new Color(c.r, c.g, c.b, 0.25f + edge * 0.75f);
            }
        }

        void UpdateScanline()
        {
            // One slow pass every ~7 s — feels like a live sensor sweep.
            float t = (_anim % 7f) / 7f;
            _scanline.anchoredPosition = new Vector2(0f, Mathf.Lerp(760f, -700f, t));
        }

        /// <summary>
        /// Applies the persisted HUD preferences (Settings → HUNT HUD):
        /// grid, scanner sweep, oracle strip, distance readout, arrows and
        /// the overall HUD opacity. Cheap flag sets — safe every frame.
        /// </summary>
        void ApplyHudPrefs()
        {
            _grid.enabled = _gridOn;
            _scanline.gameObject.SetActive(_scannerOn);
            if (_reticleSpin != null)
                _reticleSpin.gameObject.SetActive(_scannerOn);
            _oracle.gameObject.SetActive(_oracleOn);
            _distance.enabled = _showDist;
            _markers.ShowDistances = _showDist;
            // The entrance owns the CanvasGroup alpha for its first ~0.3 s.
            if (_hudGroup != null && _anim > 0.4f)
                _hudGroup.alpha = _hudOpacity;
        }

        // ── Side NAV panel: bearing / turn / signal strength ────────

        void BuildSidePanel(RectTransform screen)
        {
            RectTransform panel = OMKTheme.Center(screen, "NavPanel", 272f, 410f, 152f, 226f);
            var glass = OMKTheme.SpriteImage(panel, "Glass", OMKTheme.Glass,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 1f, 1f, 0.9f), raycast: false);
            glass.type = Image.Type.Sliced;
            var frame = OMKTheme.SpriteImage(panel, "Frame", OMKTheme.Frame,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OMKTheme.Stroke);
            frame.type = Image.Type.Sliced;
            OMKTheme.HBar(panel, "Bar", -(152f * 0.5f) + 4f, 0f, 4f, 226f - 28f, OMKTheme.Accent);

            OMKTheme.TextAt(panel, "Cap", "NAV",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(20f, -34f), new Vector2(-8f, -8f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 3f);

            _pBrg = OMKTheme.TextAt(panel, "Brg", "BRG ---°",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(20f, -70f), new Vector2(-8f, -42f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 1f);
            _pTurn = OMKTheme.TextAt(panel, "Turn", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(20f, -102f), new Vector2(-8f, -74f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Info, FontStyles.Bold, 1f);
            _pDist = OMKTheme.TextAt(panel, "Dist", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(20f, -134f), new Vector2(-8f, -106f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 1f);

            // Signal strength bar — proximity inside the search radius.
            OMKTheme.TextAt(panel, "SigCap", "TRACE",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(20f, 40f), new Vector2(-8f, 64f),
                OMKTheme.Caption - 4, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Bold, 2f);
            RectTransform track = OMKTheme.Rect(panel, "SigTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(20f, 22f), new Vector2(-12f, 32f));
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = OMKTheme.Box;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = OMKTheme.Stroke;
            trackImg.raycastTarget = false;
            RectTransform fill = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            _pSigFill = fill.gameObject.AddComponent<Image>();
            _pSigFill.sprite = OMKTheme.Box;
            _pSigFill.type = Image.Type.Filled;
            _pSigFill.fillMethod = Image.FillMethod.Horizontal;
            _pSigFill.color = OMKTheme.Accent;
            _pSigFill.raycastTarget = false;
            _pSigPct = OMKTheme.TextAt(panel, "SigPct", "",
                new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-56f, 40f), new Vector2(-12f, 64f),
                OMKTheme.Caption - 4, TextAlignmentOptions.MidlineRight, OMKTheme.TextSecondary, FontStyles.Bold, 1f);
        }

        void UpdateSidePanel(HuntObjectView? target)
        {
            bool has = target.HasValue && !double.IsNaN(target.Value.DistanceMeters)
                && target.Value.State != DiscoveryState.Collected;
            if (!has)
            {
                _pBrg.text = "BRG ---°";
                _pTurn.text = "";
                _pDist.text = "";
                _pSigFill.fillAmount = 0f;
                _pSigPct.text = "";
                _pState.text = "";
                return;
            }

            HuntObjectView v = target.Value;
            int brg = ((int)(v.BearingDegrees + 0.5)) % 360;
            _sb.Length = 0;
            _sb.Append("BRG ").Append(brg.ToString("000")).Append('°');
            _pBrg.text = _sb.ToString();

            if (v.HeadingKnown)
            {
                float rel = v.RelativeHeadingDegrees;
                bool right = rel >= 0f;
                _sb.Length = 0;
                // Worded cue — the ▶/◀ glyphs render as tofu boxes on
                // several Android devices, leaving players with a
                // directionless degree readout.
                _sb.Append(right ? "TURN RIGHT " : "TURN LEFT ")
                    .Append(Mathf.Abs(rel).ToString("F0")).Append('°');
                _pTurn.text = _sb.ToString();
                _pTurn.color = Mathf.Abs(rel) <= _alignYawDeg ? OMKTheme.Ok : OMKTheme.Info;
            }
            else
            {
                _pTurn.text = "HEADING —";
                _pTurn.color = OMKTheme.TextDisabled;
            }

            _pDist.text = _showDist ? v.DistanceMeters.ToString("F0") + " M" : "";

            HuntSettings s = _hunt?.Settings;
            float range = s != null ? s.searchRadiusMeters : 100f;
            float sig = Mathf.Clamp01(1f - (float)(v.DistanceMeters / System.Math.Max(range, 1f)));
            _pSigFill.fillAmount = sig;
            _pSigFill.color = sig > 0.66f ? OMKTheme.Ok : sig > 0.33f ? OMKTheme.Accent : OMKTheme.Info;
            _pSigPct.text = Mathf.RoundToInt(sig * 100f) + "%";

            _pState.text = OMKTheme.StateLabel(v.State);
            _pState.color = OMKTheme.StateColor(v.State);
        }

        static float WrapDeg(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }

        // ── Reticle ─────────────────────────────────────────────────

        RectTransform BuildReticle(RectTransform screen)
        {
            RectTransform root = OMKTheme.Center(screen, "Reticle", 0f, 90f, 220f, 220f);

            // Diamond frame + cardinal ticks + center dot.
            OMKTheme.DiamondFrame(root, "Frame", 0f, 0f, 200f, 4f, OMKTheme.Accent);
            OMKTheme.HBar(root, "TickN", 0f, 128f, 6f, 24f, OMKTheme.TextSecondary);
            OMKTheme.HBar(root, "TickS", 0f, -128f, 6f, 24f, OMKTheme.TextSecondary);
            _reticleDot = OMKTheme.Circle(root, "Dot", 0f, 0f, 12f, OMKTheme.AccentBright);

            // Scanner arc: a fine tick ring on a spinning child — cheap
            // rotation, no extra draw (toggleable via HudScanner).
            _reticleSpin = OMKTheme.Center(root, "Spin", 0f, 0f, 1f, 1f);
            OMKTheme.TickRing(_reticleSpin, "Arc", 0f, 0f, 252f, 24, 2f, 10f,
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.30f));
            OMKTheme.Circle(_reticleSpin, "Blip", 0f, 126f, 9f, OMKTheme.AccentBright);
            return root;
        }

        void UpdateReticle(HuntObjectView? target, bool hasFix)
        {
            // Gentle breathing; target-lock adds a sharper pop.
            bool locked = _worldActive && _focusValid && _focusR.OnScreen
                && Mathf.Abs(_focusR.RelBearingDeg) <= _alignYawDeg;
            float pulse = 1f + Mathf.Sin(_anim * 2.2f) * 0.03f + (locked ? 0.06f : 0f);
            _reticle.localScale = new Vector3(pulse, pulse, 1f);
            _reticleDot.color = locked ? OMKTheme.Ok : OMKTheme.AccentBright;
            if (_scannerOn && _reticleSpin != null)
                _reticleSpin.localEulerAngles = new Vector3(0f, 0f, -_anim * 40f);
        }

        // ── Treasure sigil (screen-space overlay, not world-anchored) ──

        struct SigilParts { public RectTransform Root; public Image Glow; public TMP_Text Name; public TMP_Text Dist; }
        struct ReadoutParts { public Image Progress; public TMP_Text Distance; public TMP_Text Hint; }
        struct CollectParts { public Button Button; public TMP_Text Label; public Image Bg; }

        SigilParts BuildSigil(RectTransform screen)
        {
            RectTransform root = OMKTheme.Center(screen, "Sigil", 0f, 90f, 96f, 96f);

            var glow = OMKTheme.Circle(root, "Glow", 0f, 0f, 96f, OMKTheme.AccentSoft);
            var core = OMKTheme.Diamond(root, "Core", 0f, 0f, 48f, OMKTheme.Accent);
            OMKTheme.Diamond(root, "Inner", 0f, 0f, 20f, OMKTheme.TextPrimary);

            // Orbiting satellites — the treasure's escort marks.
            _sigilOrbit = OMKTheme.Center(root, "Orbit", 0f, 0f, 1f, 1f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                OMKTheme.Circle(_sigilOrbit, "Sat" + i,
                    Mathf.Cos(a) * 64f, Mathf.Sin(a) * 64f, i == 0 ? 10f : 7f, OMKTheme.Accent);
            }
            OMKTheme.TickRing(_sigilOrbit, "Escort", 0f, 0f, 150f, 12, 2f, 8f,
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.4f));

            var name = OMKTheme.TextAt(root, "Name", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-120f, -78f), new Vector2(120f, -46f),
                OMKTheme.Caption, TextAlignmentOptions.Top, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            var dist = OMKTheme.TextAt(root, "Dist", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-120f, -110f), new Vector2(120f, -80f),
                OMKTheme.Caption, TextAlignmentOptions.Top, OMKTheme.Accent, FontStyles.Bold, 2f);
            return new SigilParts { Root = root, Glow = glow, Name = name, Dist = dist };
        }

        void UpdateSigil(HuntObjectView? target)
        {
            bool show = !_worldActive
                && target.HasValue && !double.IsNaN(target.Value.DistanceMeters)
                && target.Value.State != DiscoveryState.Hidden && target.Value.State != DiscoveryState.Collected
                && target.Value.HeadingKnown && Mathf.Abs(target.Value.RelativeHeadingDegrees) <= SigilConeDeg;

            _sigil.gameObject.SetActive(show);
            if (!show)
                return;

            HuntObjectView v = target.Value;
            // Slide toward the bearing; bob vertically. Screen-space only.
            float x = Mathf.Clamp(v.RelativeHeadingDegrees / SigilConeDeg, -1f, 1f) * SigilTravel;
            float y = 90f + Mathf.Sin(_anim * 2.6f) * 12f;
            _sigil.anchoredPosition = new Vector2(x, y);

            float glow = 0.14f + Mathf.Sin(_anim * 3.4f) * 0.07f;
            _sigilGlow.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, glow);
            _sigilOrbit.localEulerAngles = new Vector3(0f, 0f, _anim * 55f);

            bool revealed = v.State == DiscoveryState.Discoverable || v.State == DiscoveryState.ClaimPending;
            _sigilName.text = revealed ? CachedName(v.Object) : Terminology.T(StorylineRegistry.Current, "unknownSignal");
            _sigilName.color = revealed ? OMKTheme.TextPrimary : OMKTheme.TextSecondary;
            _sigilDist.text = v.DistanceMeters.ToString("F0") + " m";
        }

        // ── Edge turn-arrow ─────────────────────────────────────────

        Image BuildEdgeArrow(RectTransform screen)
        {
            RectTransform rect = OMKTheme.Center(screen, "EdgeArrow", 0f, 90f, 64f, 64f);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Arrow;
            img.color = OMKTheme.Accent;
            img.raycastTarget = false;
            return img;
        }

        void UpdateEdgeArrow(HuntObjectView? target)
        {
            bool show = _showArrows && !_worldActive
                && target.HasValue && !double.IsNaN(target.Value.DistanceMeters)
                && target.Value.State != DiscoveryState.Collected && target.Value.State != DiscoveryState.Hidden
                && target.Value.HeadingKnown && Mathf.Abs(target.Value.RelativeHeadingDegrees) > SigilConeDeg;

            _edgeArrow.gameObject.SetActive(show);
            if (!show)
                return;

            float rel = target.Value.RelativeHeadingDegrees;
            bool turnRight = rel > 0f;
            _edgeArrow.rectTransform.anchoredPosition = new Vector2(turnRight ? 300f : -300f, 90f);
            _edgeArrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, turnRight ? 90f : -90f);
            float a = 0.75f + Mathf.Sin(_anim * 5f) * 0.25f;
            _edgeArrow.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, a);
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
            // Markers share the world camera's cone — EffectiveFovV is
            // derived from FovH + aspect, so vertical coverage matches too.
            WorldProjection.Settings proj = _proj;
            if (_world3d != null) proj.FovV = _world3d.EffectiveFovV;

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
                    snap.HeadingTrueDegrees, snap.CameraPitchDegrees, proj, size);
                if (!r.Valid)
                    continue;
                if (target.HasValue && v.Object.Id == target.Value.Object.Id)
                {
                    _focusR = r;
                    _focusValid = true;
                    _focusDist = v.DistanceMeters;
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
            }

            // Emit up to pool capacity, decluttering overlaps.
            int emit = 0;
            for (int i = 0; i < candCount && emit < _data.Length; i++)
            {
                HuntObjectView v = views[_cands[i].View];
                WorldProjection.Result r = _cands[i].R;
                Vector2 at = r.OnScreen ? r.Screen : r.Edge;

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

                _data[emit].Id = v.Object.Id;
                _data[emit].Name = revealed ? CachedName(v.Object) : Terminology.T(StorylineRegistry.Current, "unknownSignal");
                _data[emit].Chip = revealed
                    ? v.Object.Tier
                    : OMKTheme.StateLabel(v.State);
                _data[emit].ChipBg = focused ? OMKTheme.Accent : OMKTheme.AccentDim;
                _data[emit].Accent = OMKTheme.StateColor(v.State);
                _data[emit].Rarity = RarityColor(v.Object.RewardPoints);
                _data[emit].DistMeters = v.DistanceMeters;
                _data[emit].BearingDeg = (float)v.BearingDegrees;
                _data[emit].Pos = r.Screen;
                _data[emit].EdgePos = r.Edge;
                _data[emit].OnScreen = r.OnScreen;
                _data[emit].EdgeDir = r.EdgeDirX;
                _data[emit].Scale = r.Scale;
                _data[emit].Alpha = r.Alpha;
                _data[emit].Focused = focused;
                emit++;

                // 3D creature — same direction the marker claims, placed
                // per its profile (Grounded on the estimated floor,
                // Floating on the horizon). On-screen only; edge/behind
                // targets keep their UI marker alone.
                if (_ar3DEnabled)
                {
                    CharacterProfile cp = CharacterCatalog.For(v.Object);
                    float dd = (float)SpatialIntelligence.DisplayDistanceMeters(
                        v.DistanceMeters, _ar3DMin, _ar3DMax);
                    float ws = (float)SpatialIntelligence.WorldScale(dd, 10f);
                    float elev3d = (float)SpatialIntelligence.ProfileElevationDeg(
                        cp.Placement, v.DistanceMeters,
                        _groundDrop, _airborneElev) - snap.CameraPitchDegrees;
                    _world3d.Set(emit - 1, r.OnScreen, v.Object.Id, cp,
                        r.RelBearingDeg, elev3d, dd, ws, RarityColor(v.Object.RewardPoints),
                        v.State);
                    // Late-resolving async load → bind when it lands.
                    if (_world3d.NeedsModel(v.Object.Id)
                        && _charLib.TryGet(cp.CharacterId, out GameObject pf, out AnimationClip[] clips))
                        _world3d.AssignModel(v.Object.Id, cp, pf, clips);
                }
            }

            for (int i = emit; i < _data.Length; i++)
                _world3d.Set(i, false, null, default, 0f, 0f, 0f, 0f, default, default);

            _markers.Apply(_data, emit, dt);
        }

        /// <summary>
        /// Animated guidance arrow around the reticle: points from the
        /// reticle toward the focused target's projected position (rim
        /// position when off-screen/behind). Turns green when the target is
        /// inside the alignment cone — the "point the phone here" cue.
        /// Driven by the actual projected bearing/elevation, not a guess.
        /// </summary>
        void UpdateGuidance(float dt)
        {
            bool show = _guidanceEnabled && _showArrows && _worldActive && _focusValid;
            _guideArrowRect.gameObject.SetActive(show);
            _alignChip.gameObject.SetActive(
                show && _focusR.OnScreen && Mathf.Abs(_focusR.RelBearingDeg) <= _alignYawDeg);
            if (!show)
                return;

            _guideT += dt;
            Vector2 dst = _focusR.OnScreen ? _focusR.Screen : _focusR.Edge;
            // Direction reticle (0, 90) → target. The arrow sprite is a
            // chevron whose apex points DOWN at z=0 (OMKTheme.Arrow):
            // apex direction after rotation z is (sin z, −cos z), so
            // aligning to atan2 angle `ang` needs z = ang + 90 — using
            // 90 − ang mirrors the arrow vertically and points the player
            // AWAY from targets above/below the reticle.
            Vector2 dir = dst - new Vector2(0f, 90f);
            if (dir.sqrMagnitude < 1f)
                dir = Vector2.up;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float rad = 175f + Mathf.Sin(_guideT * 3f) * 10f;
            _guideArrowRect.anchoredPosition = new Vector2(0f, 90f)
                + dir.normalized * rad;
            // Smooth-rotate toward the target direction (no snapping).
            float wantZ = ang + 90f;
            _guideZ = Mathf.LerpAngle(_guideZ, wantZ, 1f - Mathf.Exp(-10f * dt));
            _guideArrowRect.localEulerAngles = new Vector3(0f, 0f, _guideZ);

            bool aligned = _focusR.OnScreen && Mathf.Abs(_focusR.RelBearingDeg) <= _alignYawDeg;
            // Inside ~1.5x discovery radius: heartbeat pulse + scale-up.
            float disc = _hunt?.Settings != null ? _hunt.Settings.discoveryRadiusMeters : 15f;
            bool near = _focusDist <= disc * 1.5;
            float pulseRate = near ? 8f : 4f;
            _guideArrowRect.localScale = Vector3.one * (near ? 1.2f + Mathf.Sin(_guideT * pulseRate) * 0.12f : 1f);
            Color c = aligned || near ? OMKTheme.Ok : (_focusR.Behind ? OMKTheme.AccentDim : OMKTheme.Accent);
            float a = aligned ? 1f : 0.60f + Mathf.Sin(_guideT * pulseRate) * 0.20f;
            _guideArrow.color = new Color(c.r, c.g, c.b, a);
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

        // ── Progress ring + readout under the reticle ────────────────

        ReadoutParts BuildProgressAndReadout(RectTransform screen)
        {
            Image progress = OMKTheme.ProgressRing(screen, "ClaimRing", 0f, 90f, 300f, OMKTheme.AccentBright);

            var distance = OMKTheme.TextAt(screen, "Distance", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-160f, -120f), new Vector2(160f, -70f),
                OMKTheme.Heading, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 1f);
            var hint = OMKTheme.TextAt(screen, "Hint", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-240f, -164f), new Vector2(240f, -126f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 3f);
            return new ReadoutParts { Progress = progress, Distance = distance, Hint = hint };
        }

        // ── Collect button ──────────────────────────────────────────

        CollectParts BuildCollect(RectTransform screen)
        {
            var button = OMKTheme.Button(screen, "Collect", Terminology.T(StorylineRegistry.Current, "collect"),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.Margin + 40f, 60f), new Vector2(-OMKTheme.Margin - 40f, 156f),
                true, out TMP_Text label);
            button.onClick.AddListener(() =>
            {
                OMKSound.Play(OMKSound.Sfx.Click, 0.7f);
                if (_targetId != null)
                    _hunt?.TryInteract(_targetId);
            });
            return new CollectParts { Button = button, Label = label, Bg = button.targetGraphic as Image };
        }

        void UpdateCollect(HuntObjectView? target, SpatialSnapshot snap)
        {
            // Progress ring + button state + readouts.
            float claim = target.HasValue && target.Value.State == DiscoveryState.ClaimPending
                ? target.Value.ClaimProgress01 : 0f;
            _progress.fillAmount = claim;
            _progress.gameObject.SetActive(claim > 0f);
            _wisp?.SetExcitement(claim);

            bool hasFix = snap.HasPositionFix;
            HuntSettings s = _hunt?.Settings;
            float gate = s != null ? s.requiredAccuracyMeters : 20f;
            bool accuracyOk = hasFix && snap.HorizontalAccuracyMeters <= gate;

            if (!hasFix)
            {
                _distance.text = "";
                _hint.text = "NO GPS FIX";
                SetCollect(false, "WAITING FOR GPS");
                return;
            }

            if (!target.HasValue)
            {
                _distance.text = "";
                _hint.text = Terminology.T(StorylineRegistry.Current, "noSignals") + " IN RANGE";
                SetCollect(false, "SCANNING");
                return;
            }

            HuntObjectView v = target.Value;
            _distance.text = v.DistanceMeters.ToString("F0") + " m" + (snap.IsVirtualFix ? " · SIM" : "");

            switch (v.State)
            {
                case DiscoveryState.Discoverable:
                    _hint.text = "TARGET REVEALED";
                    if (!accuracyOk)
                        SetCollect(false, "WEAK GPS");
                    else
                        SetCollect(true, Terminology.T(StorylineRegistry.Current, "collect"));
                    break;
                case DiscoveryState.ClaimPending:
                    _hint.text = "CLAIMING…";
                    SetCollect(false, "CLAIMING " + (claim * 100f).ToString("F0") + "%");
                    OMKSound.ClaimTick();
                    break;
                case DiscoveryState.Nearby:
                    _hint.text = snap.IsVirtualFix ? "WALK — TRAINING MODE" : "MOVE CLOSER";
                    SetCollect(false, "OUT OF RANGE");
                    break;
                default:
                    _hint.text = "SCANNING…";
                    SetCollect(false, "SCANNING");
                    break;
            }
        }

        void SetCollect(bool interactable, string label)
        {
            _collect.interactable = interactable;
            _collectLabel.text = label;
            _collectBg.color = interactable ? OMKTheme.Accent : OMKTheme.PanelSoft;
            _collectLabel.color = interactable ? new Color(0.10f, 0.07f, 0.04f, 1f) : OMKTheme.TextDisabled;
        }

    }
}
