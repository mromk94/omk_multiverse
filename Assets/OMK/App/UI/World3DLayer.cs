using System.Collections.Generic;
using OMK.Hunt;
using OMK.Spatial;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Controlled 3D layer composited over the live camera feed — the
    /// spatial foundation for treasure characters.
    ///
    /// Architecture: one extra Unity Camera renders a handful of proxy
    /// sockets (own layer, "OMK3D" = layer 6) into a small transparent
    /// RenderTexture (ARGB32, ~half screen res). The RT is shown through
    /// a RawImage slotted into the screen hierarchy ABOVE the feed
    /// RawImage and BELOW the HUD — ScreenSpaceOverlay always draws over
    /// world cameras, so the RT bridge is the lightweight way to keep
    /// the existing WebCamTexture UI pipeline untouched.
    ///
    /// Each socket is a RelicCharacter host: when a model prefab has
    /// loaded (async, per profile) the real creature shows; until then
    /// the procedural crystal is the always-working fallback — per the
    /// "keep a procedural marker fallback" rule.
    ///
    /// ALIGNMENT: objects are placed by the SAME angular math as the 2D
    /// markers — relYaw/relPitch from WorldProjection are turned into a
    /// direction in front of the layer camera, so a 3D relic lands on
    /// exactly the pixels its marker claims, regardless of how the
    /// device reports webcam rotation/mirroring. Placement is
    /// camera-relative and ESTIMATED (SpatialCapability.Basic) — a
    /// virtual floor plane, not real anchoring.
    /// </summary>
    public sealed class World3DLayer : MonoBehaviour
    {
        const int WorldLayer = 6; // "OMK3D" in TagManager
        const int MaxObjects = 8;

        RawImage _view;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        float _fovV = 70f;
        float _renderScale = 0.5f;
        float _time;
        Vector2 _viewSize;

        // ── Nav breadcrumb trail ──────────────────────────────────
        // Spline guidance: chevrons ride a Catmull-Rom curve through
        // control nodes toward the focused target — the line bends
        // around corners (SetNavCorners waypoints), sits on a virtual
        // floor (elevation curve below view center) and reaches out to
        // the REAL target distance instead of fixed rings. Control
        // nodes smooth at different rates — near nodes react fast, far
        // nodes lag — so the path curls toward a new bearing like
        // rubber rather than rotating as one rigid fan.
        const int TrailCount = 4;
        const int PathSamples = 14;    // spline resample for the ribbon
        const int MaxPathNodes = 8;    // start + up to 6 corners + end
        const int MaxCorners = 6;
        // No-corner node layout: yaw fraction near→far — near nodes
        // hold the player's heading, far ones reach the target bearing.
        static readonly float[] PathYawFrac = { 0f, 0.35f, 0.6f, 0.8f, 1f };
        // Elevation curve (deg below view center) — deep near the
        // player, flattening with distance: a virtual floor slope.
        static readonly float[] PathElev = { -40f, -32f, -25f, -18f, -12f };
        // Slim near, opening out with distance — perspective rhythm.
        static readonly float[] TrailScale = { 0.30f, 0.36f, 0.45f, 0.55f };
        const float TrailNear = 0.85f;
        const float TrailMinEnd = 2.4f, TrailMaxEnd = 7.5f;
        Transform[] _trail;
        Renderer[] _trailR;
        Transform _rail;
        LineRenderer _railLr;
        Material _trailMat;
        Material _railMat;
        MaterialPropertyBlock _trailMpb;
        bool _trailOn;
        float _trailPhase;
        float _trailEndDist = 3.2f;
        int _nodeCount;
        bool _pathInit;
        readonly float[] _nodeYaw = new float[MaxPathNodes];
        readonly float[] _nodeDist = new float[MaxPathNodes];
        readonly float[] _nodeElev = new float[MaxPathNodes];
        readonly Vector3[] _ctrl = new Vector3[MaxPathNodes];
        readonly Vector3[] _path = new Vector3[PathSamples];
        readonly Vector3[] _corners = new Vector3[MaxCorners];
        int _cornerCount;

        sealed class Proxy
        {
            public Transform T;
            public MeshRenderer Crystal;
            public RelicCharacter Char;
            public Vector3 BasePos;
            public string OwnerId = "";
            public CharacterProfile Profile;
            public bool HasModel;
            public bool On;
        }
        readonly List<Proxy> _pool = new List<Proxy>(MaxObjects);
        Mesh _crystal;
        Material _mat;
        MaterialPropertyBlock _mpb;

        /// <summary>
        /// Creates the full-stretch RawImage view under
        /// <paramref name="parent"/> (call SetSiblingIndex after this to
        /// slot it above the feed). Returns the view so the screen can
        /// toggle it.
        /// </summary>
        public RawImage AttachView(RectTransform parent)
        {
            var go = new GameObject("World3D", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _view = go.AddComponent<RawImage>();
            _view.raycastTarget = false;
            _view.enabled = false;
            return _view;
        }

        /// <summary>The vertical FOV the render camera ended up with —
        /// derived from the marker projection's HORIZONTAL FOV and the
        /// view aspect. Marker projection should adopt this so both
        /// layers cover the identical cone (a creature at the screen rim
        /// is exactly where its marker claims).</summary>
        public float EffectiveFovV => _fovV;

        /// <summary>
        /// (Re)creates the render camera + RT for the given view size and
        /// render scale. <paramref name="fovH"/> is the marker
        /// projection's horizontal FOV — the vertical camera FOV is
        /// derived from the view aspect so both layers see the same cone.
        /// Portrait views are far taller than wide: feeding the marker's
        /// vertical FOV directly gave the world camera only ~35°
        /// horizontal, and creatures sat offscreen while their markers
        /// claimed they were in view.
        /// </summary>
        public void Configure(Vector2 viewSize, float renderScale, float fovH)
        {
            _viewSize = viewSize;
            _renderScale = Mathf.Clamp(renderScale, 0.25f, 1f);
            float aspect = viewSize.x / Mathf.Max(1f, viewSize.y);
            float hHalfRad = Mathf.Clamp(fovH, 20f, 140f) * 0.5f * Mathf.Deg2Rad;
            _fovV = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(hHalfRad) / aspect) * Mathf.Rad2Deg, 30f, 120f);
            int w = Mathf.Max(64, Mathf.RoundToInt(viewSize.x * _renderScale));
            int h = Mathf.Max(64, Mathf.RoundToInt(viewSize.y * _renderScale));
            EnsureCamera(w, h);
        }

        void EnsureCamera(int w, int h)
        {
            if (_cam == null)
            {
                var go = new GameObject("OMK World3D Camera");
                go.transform.SetParent(transform, false);
                _cam = go.AddComponent<UnityEngine.Camera>();
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _cam.cullingMask = 1 << WorldLayer;
                _cam.nearClipPlane = 0.3f;
                _cam.farClipPlane = 120f;
                _cam.allowHDR = false;
                _cam.allowMSAA = false;
                _cam.enabled = false; // driven by targetTexture
                // Key light — glTFast lit materials render black without
                // one; scoped to the OMK3D layer so nothing else lights.
                var key = new GameObject("KeyLight");
                key.transform.SetParent(go.transform, false);
                key.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
                var lt = key.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = 1.35f;
                lt.shadows = LightShadows.None;
                lt.cullingMask = 1 << WorldLayer;
                // Fill from the camera's side — without it every face
                // turned toward the player renders silhouette-black.
                var fill = new GameObject("FillLight");
                fill.transform.SetParent(go.transform, false);
                fill.transform.rotation = Quaternion.Euler(-10f, 195f, 0f);
                var fl = fill.AddComponent<Light>();
                fl.type = LightType.Directional;
                fl.intensity = 0.9f;
                fl.shadows = LightShadows.None;
                fl.cullingMask = 1 << WorldLayer;
            }
            _cam.fieldOfView = _fovV;

            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) _rt.Release();
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _rt.Create();
                _cam.targetTexture = _rt;
                if (_view != null)
                {
                    _view.texture = _rt;
                    _view.enabled = true;
                }
            }
        }

        /// <summary>
        /// Places pool slot <paramref name="slot"/> at the direction the
        /// marker projection already computed. <paramref name="camDir"/>
        /// is the camera-LOCAL normalized direction from
        /// WorldProjection (+z forward, +x right, +y up) — the layer
        /// camera sits at the origin looking +z, so dir × distance lands
        /// the creature on exactly the pixels the marker projects to.
        /// <paramref name="ownerId"/> is the HuntObject id — when a slot
        /// changes hands its character is reset to the crystal fallback.
        /// </summary>
        public void Set(int slot, bool on, string ownerId, CharacterProfile profile,
            Vector3 camDir, float displayDistMeters,
            float worldScale, Color color, DiscoveryState state)
        {
            if (!on && slot >= _pool.Count) return; // never built — nothing to hide
            Proxy p = Get(slot);
            if (p == null) return;
            if (!on)
            {
                if (p.On) { p.On = false; p.T.gameObject.SetActive(false); }
                return;
            }

            // Slot changed hands → rebuild the presentation.
            if (p.OwnerId != ownerId)
            {
                p.OwnerId = ownerId;
                p.Profile = profile;
                p.Char.Bind(profile, null, null); // crystal until model loads
                p.Char.MarkNewDiscovery();        // fresh treasure → re-arm reveal
                p.T.rotation = Quaternion.identity; // drop stale crystal-spin yaw
                p.HasModel = false;
                if (p.Crystal != null)
                {
                    p.Crystal.enabled = true;
                    _mpb.SetColor("_Color", profile.CrystalTint);
                    p.Crystal.SetPropertyBlock(_mpb);
                }
            }

            p.BasePos = camDir.sqrMagnitude > 1e-6f
                ? camDir.normalized * displayDistMeters
                : Vector3.forward * displayDistMeters;
            if (!p.On) { p.On = true; p.T.gameObject.SetActive(true); }
            p.T.localScale = Vector3.one * worldScale;
            p.Char.SetState(state);
        }

        /// <summary>True while the slot owning this object still shows a crystal.</summary>
        public bool NeedsModel(string ownerId)
        {
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i].On && _pool[i].OwnerId == ownerId)
                    return !_pool[i].HasModel;
            return false;
        }

        /// <summary>
        /// Binds a loaded model prefab + clips to the slot owning
        /// <paramref name="ownerId"/> (if it's still alive and still
        /// owned by that object — async loads can resolve late).
        /// </summary>
        public void AssignModel(string ownerId, CharacterProfile profile,
            GameObject prefab, AnimationClip[] clips)
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                if (!p.On || p.OwnerId != ownerId) continue;
                // Drop the last crystal-spin yaw before the model binds —
                // the character-facing rotation starts from identity.
                p.T.rotation = Quaternion.identity;
                p.Char.Bind(profile, prefab, clips);
                p.HasModel = prefab != null;
                if (p.Crystal != null) p.Crystal.enabled = prefab == null;
            }
        }

        // ── Diagnostics (SpatialDiagnosticOverlay) ──────────────

        /// <summary>Per-slot snapshot for the dev overlay. Cheap to fill —
        /// bounds come from the bind-time cache, visibility from the
        /// last render (isVisible), no allocations.</summary>
        public struct ProxyDiag
        {
            public int Slot;
            public string OwnerId;
            public bool On, HasModel, ModelActive, RendererVisible;
            public Vector3 ProxyPos, ModelPos, BoundsCenter, BoundsSize;
            public float Scale, CamToProxy;
            public string Clip, Mood;
        }

        /// <summary>Fills <paramref name="dst"/> (reused buffer) with one
        /// entry per live slot.</summary>
        public void DescribeProxies(List<ProxyDiag> dst)
        {
            dst.Clear();
            Vector3 camPos = _cam != null ? _cam.transform.position : Vector3.zero;
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                if (!p.On) continue;
                RelicCharacter c = p.Char;
                Bounds b = c.DiagBounds;
                dst.Add(new ProxyDiag
                {
                    Slot = i,
                    OwnerId = p.OwnerId,
                    On = p.On,
                    HasModel = p.HasModel,
                    ModelActive = c.DiagModelActive,
                    RendererVisible = c.DiagRendererVisible(),
                    ProxyPos = p.T.position,
                    ModelPos = c.DiagModelPos,
                    BoundsCenter = b.center,
                    BoundsSize = b.size,
                    Scale = p.T.localScale.x,
                    CamToProxy = Vector3.Distance(camPos, p.T.position),
                    Clip = c.DiagClip,
                    Mood = c.DiagMood
                });
            }
        }

        /// <summary>Projects a world point through the layer camera into
        /// view-rect canvas coordinates (center origin, +y up — the same
        /// space the 2D marker system reports). Returns a flag for
        /// behind-camera so the caller can flag off-screen.</summary>
        public bool WorldToView(Vector3 worldPos, out Vector2 viewPos)
        {
            viewPos = Vector2.zero;
            if (_cam == null || _rt == null) return false;
            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return false;
            viewPos = new Vector2(
                (sp.x / _rt.width - 0.5f) * _viewSize.x,
                (sp.y / _rt.height - 0.5f) * _viewSize.y);
            return true;
        }

        /// <summary>World-space position of the render camera (origin).</summary>
        public Vector3 CamWorldPos => _cam != null ? _cam.transform.position : Vector3.zero;
        /// <summary>World-space forward of the render camera.</summary>
        public Vector3 CamForward => _cam != null ? _cam.transform.forward : Vector3.forward;

        /// <summary>
        /// Optional route bends the guidance path must curve through
        /// before the final target leg — camera-local points
        /// (x = right, y = height offset, z = forward, meters). Feed up
        /// to 6 from route/GPS data; null or empty restores the direct
        /// bearing path. A corner's y lifts or drops the line at that
        /// bend — stairs, curbs, raised paths.
        /// </summary>
        public void SetNavCorners(IReadOnlyList<Vector3> corners)
        {
            _cornerCount = 0;
            if (corners == null) return;
            _cornerCount = Mathf.Min(corners.Count, MaxCorners);
            for (int i = 0; i < _cornerCount; i++)
                _corners[i] = corners[i];
        }

        /// <summary>
        /// Drives the spline chevron trail: <paramref name="relYawDeg"/> is
        /// the focused target's yaw offset (WorldProjection convention) and
        /// <paramref name="targetDistMeters"/> its real distance — the path
        /// actually reaches out that far (clamped to the readable range).
        /// Control nodes are yaw-clamped inside ±<paramref name="yawClampDeg"/>
        /// so off-screen targets pin the arrows at the rim, and each chevron
        /// points along the local path tangent — it literally leans into the
        /// bend at corners. A brightness wave runs near→far along the line.
        /// No allocations per frame.
        /// </summary>
        public void SetNavTrail(bool on, float relYawDeg, float targetDistMeters,
            float cameraPitchDeg, float yawClampDeg, Color color, float dt)
        {
            if (on && _trail == null) EnsureTrail();
            if (_trail == null) return;
            if (!on)
            {
                if (_trailOn)
                {
                    _trailOn = false;
                    _pathInit = false;
                    for (int i = 0; i < TrailCount; i++)
                        _trail[i].gameObject.SetActive(false);
                    _rail.gameObject.SetActive(false);
                }
                return;
            }
            _trailOn = true;
            _trailPhase += dt * 1.8f;

            float yawEnd = Mathf.Clamp(relYawDeg, -yawClampDeg, yawClampDeg);
            float yawPoint = Mathf.Clamp(relYawDeg, -80f, 80f);
            _trailEndDist = Mathf.Lerp(_trailEndDist,
                Mathf.Clamp(targetDistMeters, TrailMinEnd, TrailMaxEnd),
                1f - Mathf.Exp(-4f * dt));

            // ── Control nodes ──────────────────────────────────────
            int n = _cornerCount > 0
                ? Mathf.Min(2 + _cornerCount, MaxPathNodes)
                : PathYawFrac.Length;
            if (_nodeCount != n) { _nodeCount = n; _pathInit = false; }
            for (int i = 0; i < n; i++)
            {
                float frac = n > 1 ? (float)i / (n - 1) : 0f;
                float yawT, distT, elevT;
                if (_cornerCount > 0 && i > 0 && i < n - 1)
                {
                    // Corner node — direction, reach and LIFT all come
                    // from the waypoint, so the line bends to it in 3D.
                    Vector3 c = _corners[i - 1];
                    float hd = Mathf.Sqrt(c.x * c.x + c.z * c.z);
                    yawT = Mathf.Clamp(Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg,
                        -yawClampDeg, yawClampDeg);
                    distT = Mathf.Clamp(hd, TrailNear,
                        Mathf.Max(TrailNear + 0.2f, _trailEndDist - 0.4f));
                    elevT = Mathf.Lerp(-32f, -14f, frac)
                        + Mathf.Atan2(c.y, Mathf.Max(0.01f, hd)) * Mathf.Rad2Deg
                        - cameraPitchDeg;
                }
                else if (i == n - 1)
                {
                    yawT = yawEnd; distT = _trailEndDist;
                    elevT = -12f - cameraPitchDeg;
                }
                else if (_cornerCount > 0)
                {
                    yawT = 0f; distT = TrailNear; elevT = -40f - cameraPitchDeg;
                }
                else
                {
                    yawT = yawEnd * PathYawFrac[i];
                    distT = Mathf.Lerp(TrailNear, _trailEndDist, frac);
                    elevT = PathElev[i] - cameraPitchDeg;
                }
                // Per-node smoothing — near fast, far lagging: the path
                // flexes into a new bearing instead of snapping to it.
                float a = 1f - Mathf.Exp(-Mathf.Lerp(16f, 6f, frac) * dt);
                if (!_pathInit)
                {
                    _nodeYaw[i] = yawT; _nodeDist[i] = distT; _nodeElev[i] = elevT;
                }
                else
                {
                    _nodeYaw[i] = Mathf.LerpAngle(_nodeYaw[i], yawT, a);
                    _nodeDist[i] = Mathf.Lerp(_nodeDist[i], distT, a);
                    _nodeElev[i] = Mathf.Lerp(_nodeElev[i], elevT, a);
                }
                _ctrl[i] = Quaternion.Euler(-_nodeElev[i], _nodeYaw[i], 0f)
                    * Vector3.forward * _nodeDist[i];
            }
            _pathInit = true;

            // ── Catmull-Rom resample into the shared path buffer ────
            for (int s = 0; s < PathSamples; s++)
            {
                float u = (float)s / (PathSamples - 1) * (n - 1);
                int seg = Mathf.Min((int)u, n - 2);
                float lt = u - seg;
                float lt2 = lt * lt, lt3 = lt2 * lt;
                Vector3 p0 = _ctrl[Mathf.Max(seg - 1, 0)];
                Vector3 p1 = _ctrl[seg];
                Vector3 p2 = _ctrl[seg + 1];
                Vector3 p3 = _ctrl[Mathf.Min(seg + 2, n - 1)];
                _path[s] = 0.5f * ((2f * p1) + (-p0 + p2) * lt
                    + (2f * p0 - 5f * p1 + 4f * p2 - p3) * lt2
                    + (-p0 + 3f * p1 - 3f * p2 + p3) * lt3);
            }

            // ── Chevrons ride the curve, pointing along the tangent ─
            for (int i = 0; i < TrailCount; i++)
            {
                float t = (i + 1f) / (TrailCount + 1f);
                int si = Mathf.Min((int)(t * (PathSamples - 1)), PathSamples - 2);
                Vector3 tan = _path[si + 1] - _path[si];
                float yaw = tan.sqrMagnitude > 0.0001f
                    ? Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg : yawPoint;
                Transform tt = _trail[i];
                tt.position = Vector3.Lerp(_path[si], _path[si + 1],
                    t * (PathSamples - 1) - si);
                // Flat on the floor; the sprite's apex (texture-bottom)
                // maps to −Z after the 90° tilt, so the extra 180° turns
                // the point along the path rather than away from it.
                tt.rotation = Quaternion.Euler(90f, yaw + 180f, 0f);
                // The brightness pulse travels near → far ("this way"),
                // each chevron flaring briefly in sequence.
                float wave = Mathf.Repeat(_trailPhase - i * 0.25f, 1f);
                float glow = Mathf.Pow(1f - wave, 3f);
                tt.localScale = Vector3.one * (TrailScale[i] + glow * 0.09f);
                _trailMpb.SetColor("_Color", new Color(
                    color.r, color.g, color.b, 0.38f + glow * 0.58f));
                _trailR[i].SetPropertyBlock(_trailMpb);
                if (!tt.gameObject.activeSelf)
                    tt.gameObject.SetActive(true);
            }

            // Guide ribbon — LineRenderer bent along the same spline,
            // tapered so it dissolves into the distance.
            _railLr.SetPositions(_path);
            _railLr.startColor = new Color(color.r, color.g, color.b, 0.55f);
            _railLr.endColor = new Color(color.r, color.g, color.b, 0.10f);
            if (!_rail.gameObject.activeSelf)
                _rail.gameObject.SetActive(true);
        }

        void EnsureTrail()
        {
            _trail = new Transform[TrailCount];
            _trailR = new Renderer[TrailCount];
            _trailMpb = new MaterialPropertyBlock();
            // Sprites/Default: unlit, alpha-blended, Cull Off — the chevron
            // stays readable lying flat and viewed at a grazing angle.
            _trailMat = new Material(Shader.Find("Sprites/Default"))
            {
                mainTexture = OMKTheme.NavChevron.texture,
                hideFlags = HideFlags.HideAndDontSave
            };
            _railMat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"))
            {
                mainTexture = OMKTheme.TrailStrip.texture,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int i = 0; i < TrailCount; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "NavChevron" + i;
                Destroy(go.GetComponent<Collider>());
                go.layer = WorldLayer;
                go.transform.SetParent(transform, false);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _trailMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _trail[i] = go.transform;
                _trailR[i] = mr;
            }
            var rail = new GameObject("NavRail");
            rail.layer = WorldLayer;
            rail.transform.SetParent(transform, false);
            var lr = rail.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 4;
            // Wide bright near the player, needle-thin at the far end.
            lr.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.10f), new Keyframe(0.55f, 0.16f),
                new Keyframe(1f, 0.03f));
            lr.sharedMaterial = _railMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = PathSamples;
            rail.SetActive(false);
            _rail = rail.transform;
            _railLr = lr;
        }

        /// <summary>
        /// A treasure was collected — find its slot and run the
        /// celebration; the proxy stays alive until the character says
        /// it's done, then it vanishes.
        /// </summary>
        public void NotifyCollected(string ownerId)
        {
            if (ownerId == null) return;
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i].On && _pool[i].OwnerId == ownerId)
                    _pool[i].Char.SetState(DiscoveryState.Collected);
        }

        /// <summary>Hides every proxy and the nav trail; the camera stops drawing.</summary>
        public void Clear()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                p.OwnerId = "";
                if (p.On) { p.On = false; p.T.gameObject.SetActive(false); }
            }
            if (_trail != null)
            {
                _trailOn = false;
                for (int i = 0; i < TrailCount; i++)
                    _trail[i].gameObject.SetActive(false);
                _rail.gameObject.SetActive(false);
            }
            if (_cam != null) _cam.enabled = false;
            if (_view != null) _view.enabled = false;
        }

        Proxy Get(int slot)
        {
            if (slot < 0 || slot >= MaxObjects) return null;
            while (_pool.Count <= slot)
                _pool.Add(BuildProxy(_pool.Count));
            return _pool[slot];
        }

        Proxy BuildProxy(int index)
        {
            if (_crystal == null) _crystal = BuildCrystal();
            if (_mat == null)
            {
                _mat = new Material(Shader.Find("Unlit/Color"));
                _mpb = new MaterialPropertyBlock();
            }
            var go = new GameObject("Relic" + index);
            go.layer = WorldLayer;
            go.transform.SetParent(transform, false);
            var holder = new GameObject("Crystal");
            holder.layer = WorldLayer;
            holder.transform.SetParent(go.transform, false);
            holder.AddComponent<MeshFilter>().sharedMesh = _crystal;
            var mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var chr = go.AddComponent<RelicCharacter>();
            go.SetActive(false);
            return new Proxy { T = go.transform, Crystal = mr, Char = chr };
        }

        /// <summary>
        /// Octahedron "relic shard" — 6 verts, 8 tris, one draw call per
        /// fallback (shared mesh/material; colors via property blocks).
        /// </summary>
        static Mesh BuildCrystal()
        {
            var m = new Mesh { name = "RelicCrystal" };
            Vector3 top = new Vector3(0f, 1.15f, 0f);
            Vector3 bot = new Vector3(0f, -1.15f, 0f);
            Vector3 px = new Vector3(0.55f, 0f, 0f);
            Vector3 nx = new Vector3(-0.55f, 0f, 0f);
            Vector3 pz = new Vector3(0f, 0f, 0.55f);
            Vector3 nz = new Vector3(0f, 0f, -0.55f);
            m.vertices = new[] { top, bot, px, nx, pz, nz };
            m.triangles = new[]
            {
                0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, // top half
                1, 4, 2, 1, 3, 4, 1, 5, 3, 1, 2, 5  // bottom half
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        void Update()
        {
            _time += Time.deltaTime;
            int live = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                if (!p.On) continue;
                // Collect anim finished → retire the slot.
                if (p.Char.Done)
                {
                    p.On = false;
                    p.OwnerId = "";
                    p.T.gameObject.SetActive(false);
                    continue;
                }
                live++;
                // Motion: crystals spin always; characters get a hover
                // bob only when their profile floats — grounded creatures
                // must never float unintentionally.
                float phase = i * 1.7f;
                Vector3 pos = p.BasePos;
                if (!p.HasModel)
                {
                    p.T.rotation = Quaternion.Euler(0f, _time * 38f + phase * 60f, 0f);
                    pos.y += Mathf.Sin(_time * 1.6f + phase) * 0.35f * p.T.localScale.x;
                }
                else if (p.Profile.Placement == PlacementProfile.Floating
                    || p.Profile.Placement == PlacementProfile.Airborne)
                {
                    pos.y += Mathf.Sin(_time * 1.4f + phase) * 0.25f * p.T.localScale.x;
                }
                p.T.position = pos;
            }
            // Camera only renders while there's something to see; the
            // view hides too so no stale frame lingers on the feed.
            bool want = live > 0 || _trailOn;
            if (_cam != null && _cam.enabled != want)
                _cam.enabled = want;
            if (_view != null && _view.enabled != want)
                _view.enabled = want;
        }

        void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_mat != null) Destroy(_mat);
            if (_crystal != null) Destroy(_crystal);
            if (_trailMat != null) Destroy(_trailMat);
            if (_railMat != null) Destroy(_railMat);
        }
    }
}
