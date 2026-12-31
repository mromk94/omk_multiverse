using System;
using System.Text;
using OMK.Core;
using OMK.GPS;
using OMK.Spatial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Developer-only spatial diagnostics for the AR hunt screen — one
    /// panel that renders the whole chain GPS → navigation → projection →
    /// 3D anchor → model for the focused treasure, so a "creature is in
    /// the wrong place" report can be attributed to a specific stage.
    ///
    /// Gate: the overlay is inert unless <see cref="DevAllowed"/> (Unity
    /// Editor or a development build) AND <see cref="Enabled"/> (toggled
    /// from DeviceDiagnosticsScreen). Exact coordinates therefore never
    /// appear in production UI or logs.
    ///
    /// Visual mode adds alignment gizmos: a canvas line joining the 2D
    /// marker to the projected 3D character position, plus thin
    /// direction rays / origin / anchor / bounds shapes on the OMK3D
    /// layer (visible inside the render texture itself).
    ///
    /// Simulation mode injects a synthetic treasure ("DIAG-TARGET") into
    /// the REAL projection/3D pipeline — distance, bearing, heading and
    /// pitch overrides exercise the same math production treasures use,
    /// without touching hunt data. A jump button relocates it instantly.
    /// </summary>
    public sealed class SpatialDiagnosticOverlay
    {
        public static bool Enabled;
        public static bool VisualMode = true;
        public static bool DevAllowed => Application.isEditor || Debug.isDebugBuild;
        public static bool Active => DevAllowed && Enabled;

        const float RefreshSeconds = 0.5f; // 2 Hz panel + log update

        // ── Frame data pushed by CameraHuntScreen each Tick ─────────
        public struct Frame
        {
            // GPS
            public string GpsStatus;
            public bool HasPlayer, Virtual;
            public GeoCoordinate Player;
            public float Accuracy, FixAge;
            public GpsService.FixRecord? LastAccepted, LastRejected;
            // Navigation (focused target)
            public bool HasTarget;
            public GeoCoordinate Target;
            public double Distance, Bearing;
            public float Heading, RelYaw, CamPitch;
            public float Elev3d, MarkerPitch;
            public string ProxState;
            // 3D rendering
            public bool HasProxy;
            public Vector3 ProxyPos, ModelPos, BoundsCenter, BoundsSize;
            public float CamToProxy, Scale;
            public bool ModelActive, RendererVisible;
            public string Clip, Mood;
            // Projection
            public bool MarkerOnScreen, CharOnScreen;
            public Vector2 MarkerView, CharView;
        }

        // ── Simulation state (consumed by CameraHuntScreen) ─────────
        public bool SimOn;
        public double SimDist = 25, SimBearing = 30;
        public float? SimHeading, SimPitch;
        public float SimAcc = 8f;
        /// <summary>Invoked whenever sim fields change — CameraHuntScreen.SetDiagSim.</summary>
        public Action<bool, double, double, float?, float?> OnSimChanged;
        /// <summary>Invoked by the PLAYER± buttons — nudges the simulated GPS fix (editor sim only).</summary>
        public Action<double> OnPlayerNudge;

        Frame _f;
        bool _hasFrame;
        float _refresh;

        GameObject _panel;
        TMP_Text _body;
        readonly StringBuilder _sb = new StringBuilder(1200);

        // Visual-mode widgets (canvas space)
        RectTransform _line;
        Image _lineImg, _dotM, _dotC;
        // Visual-mode gizmos on the OMK3D layer
        Transform _worldRoot;
        Transform _fwdRay, _tgtRay, _originDot, _anchorDot, _modelDot, _boundsBox;
        Material _matFwd, _matTgt, _matDot, _matAnchor, _matBounds;

        /// <summary>Builds the (hidden) panel + visual widgets under the
        /// screen root. Called once from CameraHuntScreen's ctor.</summary>
        public void Build(RectTransform parent, Transform world3dRoot)
        {
            _worldRoot = world3dRoot;
            if (!DevAllowed) return;

            RectTransform rt = OMKTheme.Rect(parent, "SpatialDiag",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(OMKTheme.Margin, 168f), new Vector2(OMKTheme.Margin + 390f, 704f));
            _panel = rt.gameObject;
            var bg = _panel.AddComponent<Image>();
            bg.sprite = OMKTheme.Box;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0f, 0f, 0f, 0.72f);
            bg.raycastTarget = true;

            OMKTheme.TextAt(rt, "Cap", "AR DIAG",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(10f, -26f), new Vector2(-10f, -4f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 3f);

            _body = OMKTheme.TextAt(rt, "Body", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(10f, 66f), new Vector2(-10f, -30f),
                OMKTheme.Caption - 8, TextAlignmentOptions.TopLeft,
                OMKTheme.TextPrimary, FontStyles.Normal, 0f);
            _body.richText = false;

            // Sim buttons — two rows along the panel bottom.
            float y0 = 8f, y1 = 38f;
            Btn("SIM", 8f, y0, () => { SimOn = !SimOn; PushSim(); });
            Btn("D-5", 62f, y0, () => { SimDist = Math.Max(1, SimDist - 5); PushSim(); });
            Btn("D+5", 116f, y0, () => { SimDist += 5; PushSim(); });
            Btn("B-15", 170f, y0, () => { SimBearing -= 15; PushSim(); });
            Btn("B+15", 228f, y0, () => { SimBearing += 15; PushSim(); });
            Btn("J+40", 286f, y0, () => { SimDist += 40; PushSim(); });
            Btn("AIM", 340f, y0, () => { SimHeading = Wrap((float)SimBearing); PushSim(); });

            Btn("H-30", 8f, y1, () => { SimHeading = Wrap(HeadingBase() - 30f); PushSim(); });
            Btn("H+30", 66f, y1, () => { SimHeading = Wrap(HeadingBase() + 30f); PushSim(); });
            Btn("H AU", 124f, y1, () => { SimHeading = null; PushSim(); });
            Btn("P-10", 178f, y1, () => { SimPitch = PitchBase() - 10f; PushSim(); });
            Btn("P+10", 234f, y1, () => { SimPitch = PitchBase() + 10f; PushSim(); });
            Btn("P AU", 290f, y1, () => { SimPitch = null; PushSim(); });
            Btn("VIS", 344f, y1, () => { VisualMode = !VisualMode; });
            return;

            void Btn(string label, float x, float y, UnityEngine.Events.UnityAction cb)
            {
                var br = OMKTheme.Rect(rt, "B_" + label,
                    new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(x, y), new Vector2(x + 48f, y + 22f));
                var bi = br.gameObject.AddComponent<Image>();
                bi.sprite = OMKTheme.Box;
                bi.type = Image.Type.Sliced;
                bi.color = OMKTheme.PanelSoft;
                bi.raycastTarget = true;
                var bb = br.gameObject.AddComponent<Button>();
                bb.targetGraphic = bi;
                bb.onClick.AddListener(cb);
                var bt = OMKTheme.Text(br, "L", label, OMKTheme.Caption - 8,
                    TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 0f);
                OMKTheme.StretchFill(bt.rectTransform);
            }
        }

        static float Wrap(float d)
        {
            d %= 360f;
            if (d < 0f) d += 360f;
            return d;
        }

        float HeadingBase() => SimHeading ?? (_f.Heading);
        float PitchBase() => SimPitch ?? _f.CamPitch;
        void PushSim() => OnSimChanged?.Invoke(SimOn, SimDist, SimBearing, SimHeading, SimPitch);

        /// <summary>Stores the freshest frame; cheap — value copy only.</summary>
        public void Push(in Frame f)
        {
            _f = f;
            _hasFrame = true;
        }

        /// <summary>Refreshes panel text + log line at ~2Hz and updates
        /// the visual widgets every call. Driven by CameraHuntScreen.Tick.</summary>
        public void Tick(float dt, World3DLayer world3d)
        {
            if (_panel == null) return;
            bool on = Active && _hasFrame;
            if (_panel.activeSelf != on) _panel.SetActive(on);
            if (!on)
            {
                SetVisual(false, world3d);
                return;
            }

            UpdateVisual(world3d);

            _refresh -= dt;
            if (_refresh > 0f) return;
            _refresh = RefreshSeconds;
            RenderText();
            OMKLog.Debug("AR-DIAG", _sb.ToString());
        }

        // ── Panel text ──────────────────────────────────────────────

        void RenderText()
        {
            Frame f = _f;
            StringBuilder s = _sb;
            s.Length = 0;

            s.Append("GPS ").Append(f.GpsStatus);
            if (f.Virtual) s.Append(" [VIRTUAL]");
            s.Append("  ±").Append(f.Accuracy.ToString("F0")).Append("m")
             .Append("  fix ").Append(f.FixAge.ToString("F1")).Append("s\n");
            if (f.HasPlayer)
                s.Append("  P ").Append(f.Player.Latitude.ToString("F5"))
                 .Append(',').Append(f.Player.Longitude.ToString("F5")).Append('\n');
            else s.Append("  P — no fix\n");
            if (f.HasTarget)
                s.Append("  T ").Append(f.Target.Latitude.ToString("F5"))
                 .Append(',').Append(f.Target.Longitude.ToString("F5")).Append('\n');
            if (f.LastAccepted.HasValue)
            {
                var a = f.LastAccepted.Value;
                s.Append("  A[").Append(a.Reason).Append("] j")
                 .Append(a.JumpMeters.ToString("F1")).Append("m dt")
                 .Append(a.DtSeconds.ToString("F1")).Append("s ±")
                 .Append(a.AccuracyMeters.ToString("F0")).Append("m\n");
            }
            if (f.LastRejected.HasValue)
            {
                var r = f.LastRejected.Value;
                s.Append("  R[").Append(r.Reason).Append("] j")
                 .Append(r.JumpMeters.ToString("F1")).Append("m dt")
                 .Append(r.DtSeconds.ToString("F1")).Append("s ±")
                 .Append(r.AccuracyMeters.ToString("F0")).Append("m\n");
            }

            if (f.HasTarget)
            {
                s.Append("NAV d").Append(f.Distance.ToString("F1")).Append("m")
                 .Append(" brg").Append(f.Bearing.ToString("F0"))
                 .Append(" hdg").Append(f.Heading.ToString("F0"))
                 .Append(" rel").Append(f.RelYaw.ToString("F0")).Append('\n');
                s.Append("  elev").Append(f.Elev3d.ToString("F1"))
                 .Append(" mkPitch").Append(f.MarkerPitch.ToString("F1"))
                 .Append(' ').Append(f.ProxState).Append('\n');
            }
            else s.Append("NAV — no target\n");

            if (f.HasProxy)
            {
                s.Append("3D p(").Append(V(f.ProxyPos)).Append(") d")
                 .Append(f.CamToProxy.ToString("F1")).Append(" s")
                 .Append(f.Scale.ToString("F2")).Append('\n');
                s.Append("  m(").Append(V(f.ModelPos)).Append(") bc(")
                 .Append(V(f.BoundsCenter)).Append(") bs(")
                 .Append(V(f.BoundsSize)).Append(")\n");
                s.Append("  vis ").Append(f.RendererVisible ? "Y" : "N")
                 .Append(" act ").Append(f.ModelActive ? "Y" : "N")
                 .Append("  ").Append(f.Mood)
                 .Append("  ").Append(string.IsNullOrEmpty(f.Clip) ? "-" : f.Clip).Append('\n');
            }
            else s.Append("3D — no proxy\n");

            s.Append("PRJ mk(").Append(V(f.MarkerView)).Append(")")
             .Append(f.MarkerOnScreen ? " on" : " OFF")
             .Append("  ch(").Append(V(f.CharView)).Append(")")
             .Append(f.CharOnScreen ? " on" : " OFF");
            if (f.HasProxy)
            {
                float dyPx = f.CharView.y - f.MarkerView.y;
                float dyDeg = f.MarkerPitch - f.Elev3d;
                s.Append("  dy ").Append(dyPx.ToString("F0")).Append("px / ")
                 .Append(dyDeg.ToString("F1")).Append("deg");
            }
            s.Append('\n');

            if (SimOn)
                s.Append("SIM d").Append(SimDist.ToString("F0")).Append("m")
                 .Append(" brg").Append(SimBearing.ToString("F0"))
                 .Append(" hdg").Append(SimHeading.HasValue ? SimHeading.Value.ToString("F0") : "auto")
                 .Append(" pit").Append(SimPitch.HasValue ? SimPitch.Value.ToString("F0") : "auto")
                 .Append(" ±").Append(SimAcc.ToString("F0")).Append("m");

            _body.text = s.ToString();
        }

        static string V(Vector3 v) =>
            v.x.ToString("F1") + "," + v.y.ToString("F1") + "," + v.z.ToString("F1");
        static string V(Vector2 v) =>
            v.x.ToString("F0") + "," + v.y.ToString("F0");

        // ── Visual debug mode ───────────────────────────────────────

        void SetVisual(bool on, World3DLayer world3d)
        {
            if (_line != null && _line.gameObject.activeSelf) _line.gameObject.SetActive(false);
            if (_dotM != null && _dotM.gameObject.activeSelf) _dotM.gameObject.SetActive(false);
            if (_dotC != null && _dotC.gameObject.activeSelf) _dotC.gameObject.SetActive(false);
            SetGizmos(false);
        }

        void UpdateVisual(World3DLayer world3d)
        {
            Frame f = _f;
            bool show = VisualMode && f.HasTarget;
            if (_line == null && show) EnsureCanvasWidgets();
            if (_line != null)
            {
                bool lineOn = show && f.MarkerOnScreen;
                _line.gameObject.SetActive(lineOn);
                _dotM.gameObject.SetActive(lineOn);
                bool charOn = lineOn && f.CharOnScreen;
                _dotC.gameObject.SetActive(charOn);
                if (lineOn)
                {
                    _dotM.rectTransform.anchoredPosition = f.MarkerView;
                    if (charOn)
                    {
                        _dotC.rectTransform.anchoredPosition = f.CharView;
                        // Marker→character alignment line — a stretched,
                        // rotated hairline between the two view points.
                        Vector2 a = f.MarkerView, b = f.CharView;
                        Vector2 d = b - a;
                        float len = d.magnitude;
                        _line.anchoredPosition = (a + b) * 0.5f;
                        _line.sizeDelta = new Vector2(Mathf.Max(2f, len), 2f);
                        _line.localEulerAngles = new Vector3(0f, 0f,
                            Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                        float sev = Mathf.Clamp01(Mathf.Abs(d.y) / 80f);
                        _lineImg.color = Color.Lerp(
                            new Color(0.2f, 0.9f, 0.4f, 0.9f),
                            new Color(1f, 0.3f, 0.2f, 0.9f), sev);
                    }
                    else
                    {
                        _line.sizeDelta = new Vector2(2f, 2f);
                    }
                }
            }

            // 3D gizmos — only while a proxy exists.
            bool giz = show && f.HasProxy && world3d != null;
            if (giz && _fwdRay == null) EnsureGizmos();
            if (_fwdRay == null) return;
            _fwdRay.gameObject.SetActive(giz);
            _tgtRay.gameObject.SetActive(giz);
            _originDot.gameObject.SetActive(giz);
            _anchorDot.gameObject.SetActive(giz);
            _modelDot.gameObject.SetActive(giz);
            _boundsBox.gameObject.SetActive(giz);
            if (!giz) return;

            Vector3 o = world3d.CamWorldPos;
            Vector3 fwd = world3d.CamForward;
            // Camera forward — short blue ray 1.6 m out.
            _fwdRay.position = o + fwd * 0.85f;
            _fwdRay.rotation = Quaternion.LookRotation(fwd);
            _fwdRay.localScale = new Vector3(0.015f, 0.015f, 1.7f);
            // Target direction — accent ray from origin to the anchor.
            Vector3 toAnchor = f.ProxyPos - o;
            float tLen = toAnchor.magnitude;
            if (tLen > 0.001f)
            {
                _tgtRay.position = o + toAnchor * 0.5f;
                _tgtRay.rotation = Quaternion.LookRotation(toAnchor.normalized);
                _tgtRay.localScale = new Vector3(0.02f, 0.02f, tLen);
            }
            _originDot.position = o;
            _anchorDot.position = f.ProxyPos;
            _modelDot.position = f.ModelPos;
            _boundsBox.position = f.BoundsCenter;
            _boundsBox.localScale = f.BoundsSize;

#if UNITY_EDITOR
            Debug.DrawLine(o, f.ProxyPos, new Color(1f, 0.6f, 0.2f));
            Debug.DrawLine(o, f.ModelPos, new Color(0.3f, 0.8f, 1f));
            Debug.DrawRay(o, fwd * 2f, Color.cyan);
#endif
        }

        void SetGizmos(bool on)
        {
            if (_fwdRay == null) return;
            _fwdRay.gameObject.SetActive(on);
            _tgtRay.gameObject.SetActive(on);
            _originDot.gameObject.SetActive(on);
            _anchorDot.gameObject.SetActive(on);
            _modelDot.gameObject.SetActive(on);
            _boundsBox.gameObject.SetActive(on);
        }

        void EnsureCanvasWidgets()
        {
            Transform parent = _panel.transform.parent;
            _dotM = OMKTheme.Circle(parent, "DiagDotM", 0f, 0f, 14f,
                new Color(0.2f, 0.9f, 0.4f, 0.95f));
            _dotC = OMKTheme.Circle(parent, "DiagDotC", 0f, 0f, 14f,
                new Color(1f, 0.4f, 0.2f, 0.95f));
            var lr = OMKTheme.Rect(parent, "DiagLine",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-1f, -1f), new Vector2(1f, 1f));
            _line = lr;
            _lineImg = lr.gameObject.AddComponent<Image>();
            _lineImg.raycastTarget = false;
        }

        void EnsureGizmos()
        {
            if (_worldRoot == null) return;
            _matFwd = GizmoMat(new Color(0.3f, 0.7f, 1f, 1f));
            _matTgt = GizmoMat(OMKTheme.Accent);
            _matDot = GizmoMat(new Color(0.3f, 0.7f, 1f, 1f));
            _matAnchor = GizmoMat(new Color(0.2f, 0.9f, 0.4f, 1f));
            _matBounds = GizmoMat(new Color(1f, 1f, 1f, 0.15f));
            _fwdRay = Gizmo("Fwd", _matFwd);
            _tgtRay = Gizmo("Tgt", _matTgt);
            _originDot = Gizmo("Origin", _matDot);
            _originDot.localScale = Vector3.one * 0.06f;
            _anchorDot = Gizmo("Anchor", _matAnchor);
            _anchorDot.localScale = Vector3.one * 0.09f;
            _modelDot = Gizmo("Model", _matDot);
            _modelDot.localScale = Vector3.one * 0.07f;
            _boundsBox = Gizmo("Bounds", _matBounds);

            Transform Gizmo(string n, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Diag" + n;
                UnityEngine.Object.Destroy(go.GetComponent<Collider>());
                go.layer = 6; // OMK3D — renders inside the RT only
                go.transform.SetParent(_worldRoot, false);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return go.transform;
            }
        }

        static Material GizmoMat(Color c) => new Material(Shader.Find("Sprites/Default"))
        {
            color = c,
            hideFlags = HideFlags.HideAndDontSave
        };
    }
}
